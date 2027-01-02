#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;
using UnityEngine;

namespace ValleyCamcorder
{
    // A fault on a mapped asset or code page can block any Unity thread for
    // several seconds when an external disk has spun down. Only during play,
    // touch one sector off-thread before the USB enclosure's idle timeout.
    internal static class ValleyAssetDrive
    {
        static bool reported;
        static string archivePath;
        static volatile int warmed,resident;
        static volatile bool warmCompleted;
        static volatile int lastReadMs;
        static double period=15,started;
        static bool active;
        static int intervalFrame;
        static double next;
        static Task<bool> pending;

        [StructLayout(LayoutKind.Sequential)]
        struct PageRange
        {
            internal IntPtr address;
            internal UIntPtr length;
        }

        // Win64 MEMORY_BASIC_INFORMATION. Restrict work to readable, immutable
        // pages in the player's own already-loaded Unity and Mono images.
        [StructLayout(LayoutKind.Sequential)]
        struct Region {
            internal IntPtr start,allocation;
            internal uint initialProtection;
            internal ushort partition;
            internal UIntPtr bytes;
            internal uint state,protection,kind;
        }

        [DllImport("kernel32.dll")]
        static extern UIntPtr VirtualQuery(IntPtr address,out Region region,UIntPtr size);

        // PrefetchVirtualMemory fills the standby cache, not our working set.
        // Fault one byte per readable, committed image page on this loading
        // thread. Skip all mutable/private/guard regions. No page is locked,
        // changed or copied, and Windows remains free to reclaim the memory.
        static int AdmitReadOnlyPages(IntPtr image,int length)
        {
            if(IntPtr.Size!=8||length<=0)return 0;
            int visited=0;
            int step=Environment.SystemPageSize;
            var size=(UIntPtr)Marshal.SizeOf<Region>();
            long here=image.ToInt64(),end=here+length;
            while(here<end){
                if(VirtualQuery(new IntPtr(here),out var r,size)==UIntPtr.Zero||r.allocation!=image)break;
                long next=Math.Min(end,r.start.ToInt64()+(long)r.bytes.ToUInt64());
                if(next<=here)break;
                const uint Commit=0x1000,Image=0x1000000,ReadOnly=0x02,ExecuteRead=0x20;
                if(r.state==Commit&&r.kind==Image&&(r.protection==ReadOnly||r.protection==ExecuteRead)){
                    for(long at=here;at<next;at+=step){
                        _=Marshal.ReadByte(new IntPtr(at));
                        visited++;
                    }
                }
                here=next;
            }
            return visited*(step/1024);
        }

        [DllImport("kernel32.dll")]
        static extern bool PrefetchVirtualMemory(IntPtr process, UIntPtr count, ref PageRange range, uint flags);

#if ENABLE_MONO
        static Task<(int count,int skipped,long elapsed)> compiled;
        static bool notified;
        // Unity Mono JITs the body on first MethodHandle.GetFunctionPointer.
        // Ask only for concrete managed game methods. No function is invoked,
        // no pointer retained, and no Unity objects are touched on this worker.
        static (int,int,long) WarmActions()
        {
            const System.Reflection.BindingFlags flags=
                System.Reflection.BindingFlags.DeclaredOnly|System.Reflection.BindingFlags.Static|
                System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|
                System.Reflection.BindingFlags.NonPublic;
            var timer=System.Diagnostics.Stopwatch.StartNew();
            int count=0,skipped=0;
            foreach(var type in new[]{typeof(ValleyPlayer),typeof(ValleyHands),typeof(ValleyHands.Chain),
                typeof(ValleyEquipment),typeof(ValleyNajin),typeof(ValleyYunmi),typeof(ValleyEagle),
                typeof(ValleyStrategicView),typeof(ValleyHouseArmor),typeof(ValleyCharacterDemo),
                typeof(ValleyExposure),typeof(ValleyMapInteractions),typeof(ValleyWater),
                typeof(ValleyBicycle),typeof(ValleyAudio),typeof(ValleyTape),
                typeof(ValleyRiderRagdoll),typeof(ValleyRiderImpact),typeof(ValleyToyCar),
                typeof(IndexFit),typeof(ValleyUniformArms)})
            {
                foreach(var method in type.GetMethods(flags))
                {
                    if(method.IsAbstract||method.ContainsGenericParameters||method.IsSpecialName||
                       method.Name.Contains("Review")||method.Name.Contains("Smoke")||
                       method.Name.StartsWith("<",StringComparison.Ordinal)||
                       (method.Attributes&System.Reflection.MethodAttributes.PinvokeImpl)!=0||
                       (method.GetMethodImplementationFlags()&System.Reflection.MethodImplAttributes.CodeTypeMask)
                         !=System.Reflection.MethodImplAttributes.IL)continue;
                    try{_=method.MethodHandle.GetFunctionPointer();count++;}
                    catch(Exception){skipped++;} // Optional on runtimes with restrictions.
                }
            }
            return (count,skipped,timer.ElapsedMilliseconds);
        }
#endif

        // Read ahead only for a large, packed Windows build on a USB volume.
        // The external disk can otherwise seek thousands of times between scene,
        // resources and shader data. Use the ordinary OS cache, a single bounded
        // buffer, no persistent copy. Any unsupported volume or read failure falls
        // through to Unity's own loader. Never repeat on return to the title.
        static Task archiveRead;
        static volatile int archivePercent;
        static volatile bool leaving;
        static int primedMb;
        static long primedMs;
        static bool told;
        // The packed Level 1 and shared scene finish near 158 MiB in this
        // build. Read a little beyond them, not every map and loadout.
        // This is only a hint; if the layout changes Unity reads the rest.
        const int SceneHeadMiB=176;
        const int PrimeBudgetMs=4000;
        static void ReadPackedData(string path,bool entireArchive)
        {
            try{
                if(!OnUsb(path))return;
                using var input=new FileStream(path,FileMode.Open,FileAccess.Read,
                    FileShare.ReadWrite|FileShare.Delete,4096,FileOptions.None);
                var length=input.Length;
                if(length<128L*1024*1024||length>2048L*1024*1024)return;
                var timer=System.Diagnostics.Stopwatch.StartNew();
                var page=new byte[1024*1024];
                long target=entireArchive?length:Math.Min(length,(long)SceneHeadMiB<<20);
                while(!leaving&&input.Position<target){
                    if(!entireArchive&&timer.ElapsedMilliseconds>=PrimeBudgetMs)break;
                    int wanted=(int)Math.Min(page.Length,target-input.Position);
                    if(input.Read(page,0,wanted)==0)break;
                    archivePercent=(int)(input.Position*100/target);
                }
                archivePercent=100;
                primedMb=(int)(input.Position>>20);
                primedMs=timer.ElapsedMilliseconds;
            }
            catch(Exception){ /* A hint, not a prerequisite for opening a level. */ }
        }
        internal static bool ReadingArchive {
            get{
                if(archiveRead==null)return false;
                if(!archiveRead.IsCompleted)return true;
                if(!told&&primedMb>0){
                    told=true;
                    Debug.Log($"ARCHIVE readMiB={primedMb} ms={primedMs}");
                }
                return false;
            }
        }
        internal static float Progress(float scene)
            =>archiveRead!=null&&(primedMb>0||!archiveRead.IsCompleted)?
                .004f*archivePercent+.6f*scene:scene;

        // Ask Windows to page in the already loaded engine (including PhysX)
        // and scripting runtime during loading. No pages are locked in RAM.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void WarmEngine()
        {
            if(SystemInfo.systemMemorySize>=12288&&Array.IndexOf(Environment.GetCommandLineArgs(),"--no-archive-prime")<0){
                var data=Path.Combine(Application.dataPath,"data.unity3d");
                Application.quitting+=()=>leaving=true;
                bool full=Array.IndexOf(Environment.GetCommandLineArgs(),"--full-archive-prime")>=0;
                archiveRead=Task.Run(()=>ReadPackedData(data,full));
            }
#if ENABLE_MONO
            if(SystemInfo.processorCount>=4&&Array.IndexOf(Environment.GetCommandLineArgs(),"--no-action-prime")<0)
                compiled=Task.Run(WarmActions);
#endif
            bool admit=SystemInfo.systemMemorySize>=8192&&
                Array.IndexOf(Environment.GetCommandLineArgs(),"--standby-cache")<0;
            Task.Run(() =>
            {
                try
                {
                    using var process = System.Diagnostics.Process.GetCurrentProcess();
                    foreach (System.Diagnostics.ProcessModule module in process.Modules)
                    {
                        if (!string.Equals(module.ModuleName, "UnityPlayer.dll", StringComparison.OrdinalIgnoreCase)
                            && !string.Equals(module.ModuleName, "mono-2.0-bdwgc.dll", StringComparison.OrdinalIgnoreCase)) continue;
                        var range = new PageRange { address = module.BaseAddress, length = (UIntPtr)module.ModuleMemorySize };
                        if(PrefetchVirtualMemory(new IntPtr(-1), (UIntPtr)1, ref range, 0))
                            warmed+=module.ModuleMemorySize/1024;
                        if(admit)resident+=AdmitReadOnlyPages(module.BaseAddress,module.ModuleMemorySize);
                    }
                }
                catch (Exception) { /* Advisory only. Windows still pages on demand. */ }
                finally { warmCompleted=true; }
            });
        }

        internal static void Tick()
        {
            double now = Time.realtimeSinceStartupAsDouble;
#if ENABLE_MONO
            if(!notified&&compiled!=null&&compiled.IsCompleted){
                notified=true;
                if(compiled.IsCompletedSuccessfully){
                    var info=compiled.Result;
                    Debug.Log($"ACTION PRIME frame={Time.frameCount} methods={info.count} skipped={info.skipped} ms={info.elapsed}");
                }
            }
#endif
            if(!reported&&warmCompleted){
                reported=true;
                Debug.Log($"RESIDENT frame={Time.frameCount} prefetchKiB={warmed} accessedKiB={resident}");
            }
            if(active&&pending.IsCompleted){
                active=false;
                if(FieldTrace.Timing)FieldTrace.Record($"DRIVE frame={Time.frameCount} from={intervalFrame} ms={lastReadMs} latency={1000*(now-started):F1}");
            }
            if (now < next || (pending != null && !pending.IsCompleted)) return;
            if (pending != null && (!pending.IsCompletedSuccessfully || !pending.Result))
            {
                next = double.PositiveInfinity;
                return;
            }
            bool first = pending == null;
            if(first){
                var opts=Environment.GetCommandLineArgs();
                if(Array.IndexOf(opts,"--drive-fast")>=0)period=2;
                if(Array.IndexOf(opts,"--drive-mid")>=0)period=6;
                if(Array.IndexOf(opts,"--drive-off")>=0){next=double.PositiveInfinity;return;}
            }
            next=now+period;
            started=now;
            intervalFrame=Time.frameCount;
            active=true;
            var data=Application.dataPath;
            pending = Task.Run(() => {
                long start=System.Diagnostics.Stopwatch.GetTimestamp();
                if(first){
                    string packed=Path.Combine(data,"data.unity3d");
                    archivePath=File.Exists(packed)?packed:Path.Combine(data,"resources.assets");
                }
                bool ok=Touch(archivePath,first);
                lastReadMs=(int)((System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000/System.Diagnostics.Stopwatch.Frequency);
                return ok;
            });
        }

        const uint OpenExisting = 3, ReadAccess = 0x80000000, NoBuffering = 0x20000000;
        const uint QueryStorageProperty = 0x2d1400, Usb = 7;
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern SafeFileHandle CreateFileW(string path, uint access, uint share,
            IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll")]
        static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] query,
            uint inputSize, [Out] byte[] result, uint size, out uint count, IntPtr overlapped);
        [DllImport("kernel32.dll")]
        static extern bool ReadFile(SafeFileHandle file, IntPtr data, uint size,
            out uint count, IntPtr overlapped);

        static bool OnUsb(string path)
        {
            string root = Path.GetPathRoot(path);
            if (root.Length != 3 || root[1] != ':') return false;
            // Query metadata only, with no volume read/write access.
            using var volume = CreateFileW(@"\\.\" + root.Substring(0, 2), 0, 3,
                IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
            var descriptor = new byte[1024];
            return !volume.IsInvalid && DeviceIoControl(volume, QueryStorageProperty,
                new byte[12], 12, descriptor, (uint)descriptor.Length, out uint count, IntPtr.Zero)
                && count >= 32 && BitConverter.ToUInt32(descriptor, 28) == Usb;
        }

        static bool Touch(string path, bool first)
        {
            try
            {
                if (first && !OnUsb(path)) return false;
                using var file = CreateFileW(path, ReadAccess, 7, IntPtr.Zero,
                    OpenExisting, NoBuffering, IntPtr.Zero);
                if (file.IsInvalid) return false;
                IntPtr buffer = Marshal.AllocHGlobal(8192);
                try
                {
                    var page = new IntPtr((buffer.ToInt64() + 4095) & ~4095L);
                    return ReadFile(file, page, 4096, out uint n, IntPtr.Zero) && n == 4096;
                }
                finally { Marshal.FreeHGlobal(buffer); }
            }
            catch (Exception) { return false; } // Optional, disable on unsupported systems.
        }
    }
}
#endif
