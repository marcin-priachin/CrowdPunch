using System;
using System.Runtime.InteropServices;

namespace CrowdPunch.Configuration
{
    // Windows stores SDR white per display target. The window's monitor identifies the source.
    internal static class WindowsSdrWhite
    {
        internal static int ToNits(uint level) => (int)Math.Round(level * 80d / 1000d);

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private const uint ActivePaths = 2;
        private const uint GetSourceName = 1;
        private const uint GetTargetName = 2;
        private const uint GetSdrWhiteLevel = 11;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MonitorInfo
        {
            public int Size;
            public int Left, Top, Right, Bottom, WorkLeft, WorkTop, WorkRight, WorkBottom, Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AdapterId { public uint Low; public int High; }

        // DISPLAYCONFIG_PATH_INFO and DISPLAYCONFIG_MODE_INFO. Only the path IDs are needed.
        [StructLayout(LayoutKind.Sequential, Size = 72)]
        private struct DisplayPath
        {
            public AdapterId Source;
            public uint SourceId, ModeIndex, Status;
            public AdapterId Target;
            public uint TargetId;
        }

        [StructLayout(LayoutKind.Sequential, Size = 64)]
        private struct DisplayMode { public uint Type; }

        [StructLayout(LayoutKind.Sequential)]
        private struct Header
        {
            public uint Type, Size;
            public AdapterId Adapter;
            public uint Id;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SourceName
        {
            public Header Header;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WhiteLevel { public Header Header; public uint Level; }

        // DISPLAYCONFIG_TARGET_DEVICE_NAME. The path distinguishes identical models
        // and doesn't depend on the current DISPLAY number or desktop coordinates.
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct TargetName
        {
            public Header Header;
            public uint Flags, Technology;
            public ushort Manufacturer, Product;
            public uint Connector;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string FriendlyName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DevicePath;
        }

        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32.dll")]
        private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
        [DllImport("user32.dll")]
        private static extern int QueryDisplayConfig(uint flags, ref uint pathCount, [Out] DisplayPath[] paths,
            ref uint modeCount, [Out] DisplayMode[] modes, IntPtr topology);
        [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref SourceName source);
        [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref TargetName target);
        [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref WhiteLevel level);

        internal static IntPtr GameMonitor()
        {
            var window = GetActiveWindow();
            if (window == IntPtr.Zero)
            {
                window = GetForegroundWindow();
                if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out uint process) == 0
                    || process != GetCurrentProcessId()) return IntPtr.Zero;
            }
            return MonitorFromWindow(window, 2);
        }

        internal static int ReadNits(IntPtr monitor, out string devicePath)
        {
            devicePath = null;
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info)
                || GetDisplayConfigBufferSizes(ActivePaths, out uint count, out uint modes) != 0
                || count == 0 || modes == 0) return 0;
            var paths = new DisplayPath[count];
            if (QueryDisplayConfig(ActivePaths, ref count, paths, ref modes, new DisplayMode[modes], IntPtr.Zero) != 0)
                return 0;

            for (int i = 0; i < count; ++i)
            {
                var path = paths[i];
                var source = new SourceName { Header = new Header {
                    Type = GetSourceName, Size = (uint)Marshal.SizeOf<SourceName>(), Adapter = path.Source, Id = path.SourceId
                }};
                if (DisplayConfigGetDeviceInfo(ref source) != 0
                    || !string.Equals(source.Device, info.Device, StringComparison.OrdinalIgnoreCase)) continue;
                var target = new TargetName { Header = new Header {
                    Type = GetTargetName, Size = (uint)Marshal.SizeOf<TargetName>(), Adapter = path.Target, Id = path.TargetId
                }};
                if (DisplayConfigGetDeviceInfo(ref target) == 0) devicePath = target.DevicePath;
                var white = new WhiteLevel { Header = new Header {
                    Type = GetSdrWhiteLevel, Size = (uint)Marshal.SizeOf<WhiteLevel>(), Adapter = path.Target, Id = path.TargetId
                }};
                return DisplayConfigGetDeviceInfo(ref white) == 0 && white.Level > 0 ? ToNits(white.Level) : 0;
            }
            return 0;
        }
#else
        internal static IntPtr GameMonitor() => IntPtr.Zero;
        internal static int ReadNits(IntPtr monitor, out string devicePath)
        {
            devicePath = null;
            return 0;
        }
#endif
    }
}
