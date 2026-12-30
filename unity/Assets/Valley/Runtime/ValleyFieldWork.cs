using System;
using System.Runtime.InteropServices;

namespace ValleyCamcorder
{
    // Optional Windows diagnostic for our own player only. These are
    // differences between adjacent samples, not durations of IO or faults.
    // Coarse thread ticks may be zero for a short frame. Never convert
    // cycle counts to seconds on machines with variable clock rates.
    internal struct FieldWork
    {
        internal long user,kernel,cycles,reads,readBytes,faults,workingKB,writes,writeBytes;
        internal bool measured;
        internal static FieldWork Read()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if(!unavailable)try{
                var thread=GetCurrentThread();
                var process=GetCurrentProcess();
                var data=new FieldWork();
                var memory=new Working{length=bytes};
                if(GetThreadTimes(thread,out _,out _,out data.kernel,out data.user)
                    &&QueryThreadCycleTime(thread,out data.cycles)
                    &&GetProcessIoCounters(process,out var io)
                    &&K32GetProcessMemoryInfo(process,ref memory,bytes)){
                    data.reads=io.reads;data.readBytes=io.bytesIn;
                    data.writes=io.writes;data.writeBytes=io.bytesOut;
                    data.faults=memory.faults;data.workingKB=(long)(memory.resident.ToUInt64()>>10);
                    data.measured=true;
                    return data;
                }
                unavailable=true;
            }catch(EntryPointNotFoundException){unavailable=true;}
             catch(DllNotFoundException){unavailable=true;}
#endif
            return default;
        }
        internal FieldWork Difference(FieldWork previous)
        {
            if(!previous.measured||!measured)return default;
            return new FieldWork{user=user-previous.user,kernel=kernel-previous.kernel,
                cycles=cycles-previous.cycles,reads=reads-previous.reads,readBytes=readBytes-previous.readBytes,
                writes=writes-previous.writes,writeBytes=writeBytes-previous.writeBytes,
                faults=unchecked((uint)(faults-previous.faults)),workingKB=workingKB,measured=true};
        }
        internal string Columns()=>!measured?",,,,,,,,,":
            FormattableString.Invariant($",{user*.0001:F4},{kernel*.0001:F4},{cycles},{reads},{readBytes},{faults},{workingKB},{writes},{writeBytes}");
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)]
        struct Counts{
            public long reads,writes,other,bytesIn,bytesOut,aux;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Working{
            public uint length,faults;
            public UIntPtr peak,resident,maxSystem,system,maxLocal,local,page,maxPage;
        }
        static readonly uint bytes=(uint)Marshal.SizeOf<Working>();
        static bool unavailable;
        const string api="kernel32.dll";
        [DllImport(api)] static extern IntPtr GetCurrentThread();
        [DllImport(api)] static extern IntPtr GetCurrentProcess();
        [DllImport(api)] static extern bool GetThreadTimes(IntPtr t,out long start,out long end,out long kernel,out long user);
        [DllImport(api)] static extern bool QueryThreadCycleTime(IntPtr t,out long cycles);
        [DllImport(api)] static extern bool GetProcessIoCounters(IntPtr p,out Counts io);
        [DllImport(api)] static extern bool K32GetProcessMemoryInfo(IntPtr p,ref Working memory,uint len);
#endif
    }
}
