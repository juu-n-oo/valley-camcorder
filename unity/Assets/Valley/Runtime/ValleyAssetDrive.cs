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
        static double next;
        static Task<bool> pending;

        [StructLayout(LayoutKind.Sequential)]
        struct PageRange
        {
            internal IntPtr address;
            internal UIntPtr length;
        }

        [DllImport("kernel32.dll")]
        static extern bool PrefetchVirtualMemory(IntPtr process, UIntPtr count, ref PageRange range, uint flags);

        // Ask Windows to page in the already loaded engine (including PhysX)
        // and scripting runtime during loading. No pages are locked in RAM.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void WarmEngine()
        {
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
                        PrefetchVirtualMemory(new IntPtr(-1), (UIntPtr)1, ref range, 0);
                    }
                }
                catch (Exception) { /* Advisory only. Windows still pages on demand. */ }
            });
        }

        internal static void Tick()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < next || (pending != null && !pending.IsCompleted)) return;
            if (pending != null && (!pending.IsCompletedSuccessfully || !pending.Result))
            {
                next = double.PositiveInfinity;
                return;
            }
            if (pending != null && !reported)
            {
                reported = true;
                Debug.Log("USB asset drive active during play");
            }
            next = now + 15;
            string path = Path.Combine(Application.dataPath, "resources.assets");
            bool first = pending == null;
            pending = Task.Run(() => Touch(path, first));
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
