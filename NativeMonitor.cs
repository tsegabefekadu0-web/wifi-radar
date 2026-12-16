using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

partial class Radar
{
    [DllImport("wlanapi.dll")]
    static extern int WlanEnumInterfaces(IntPtr h, IntPtr reserved, out IntPtr list);
    [DllImport("wlanapi.dll")]
    static extern int WlanQueryInterface(IntPtr h, ref Guid id, int opcode,
        IntPtr reserved, out int size, out IntPtr data, IntPtr type);
    [DllImport("wlanapi.dll")]
    static extern int WlanGetNetworkBssList(IntPtr h, ref Guid id, IntPtr ssid,
        int bssType, int secure, IntPtr reserved, out IntPtr data);
    [DllImport("wlanapi.dll")]
    static extern void WlanFreeMemory(IntPtr data);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct NativeInterface
    {
        public Guid Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Description;
        public int State;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct NativeName
    {
        public int Length;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] Bytes;

        public string Display()
        {
            if (Length <= 0 || Length > 32) return "Hidden network";
            string text = Encoding.UTF8.GetString(Bytes, 0, Length);
            foreach (char c in text)
                if (char.IsControl(c) || c == '\uFFFD' ||
                    char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format)
                    return "SSID " + BitConverter.ToString(Bytes, 0, Length);
            return text;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct NativeConnection
    {
        public int State, Mode;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Profile;
        public NativeName Name;
        public int Type;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)] public byte[] Mac;
        public int Phy, PhyIndex, Quality, Rx, Tx;
        public int Security, OneX, Auth, Cipher;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct NativeBss
    {
        public NativeName Name;
        public int PhyId;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)] public byte[] Mac;
        public int Type, Phy, Rssi, Quality;
        public byte InRegDomain;
        public ushort BeaconPeriod;
        public ulong Timestamp, HostTimestamp;
        public ushort Capabilities;
        public int FrequencyKHz, RateCount;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 126)] public ushort[] Rates;
        public int IeOffset, IeSize;
    }

    static string MacText(byte[] mac)
    {
        return BitConverter.ToString(mac).Replace('-', ':').ToLowerInvariant();
    }

    static void SetFrequency(Signal s, int khz)
    {
        int mhz = khz / 1000;
        if (mhz >= 2412 && mhz <= 2484) {
            s.band = "2.4 GHz";
            s.ch = mhz == 2484 ? "14" : ((mhz - 2407) / 5).ToString();
        } else if (mhz >= 5005 && mhz <= 5895) {
            s.band = "5 GHz";
            s.ch = ((mhz - 5000) / 5).ToString();
        } else if (mhz == 5935 || (mhz >= 5955 && mhz <= 7115)) {
            s.band = "6 GHz";
            s.ch = mhz == 5935 ? "2" : ((mhz - 5950) / 5).ToString();
        }
    }

    static List<Signal> ReadBss(IntPtr h, Guid id, Signal active)
    {
        IntPtr data;
        const int anyBss = 3;
        if (WlanGetNetworkBssList(h, ref id, IntPtr.Zero, anyBss, 0, IntPtr.Zero, out data) != 0)
            return null;
        try {
            int size = Marshal.ReadInt32(data), count = Marshal.ReadInt32(data, 4);
            int stride = Marshal.SizeOf(typeof(NativeBss));
            if (size < 8 || count < 0 || count > (size - 8) / stride) return null;
            var results = new List<Signal>();
            for (int i = 0; i < count; i++) {
                var item = (NativeBss)Marshal.PtrToStructure(IntPtr.Add(data, 8 + i * stride), typeof(NativeBss));
                string mac = MacText(item.Mac);
                if (active != null) {
                    if (mac != active.id) continue;
                    SetFrequency(active, item.FrequencyKHz);
                    break;
                }
                if (item.Quality < 0 || item.Quality > 100) continue;
                var signal = new Signal { name = item.Name.Display(), id = mac, level = item.Quality, Seen = item.HostTimestamp };
                SetFrequency(signal, item.FrequencyKHz);
                results.Add(signal);
            }
            return results;
        } finally { WlanFreeMemory(data); }
    }

    static List<Signal> NativeNearby(Guid adapter)
    {
        uint version;
        IntPtr h;
        if (WlanOpenHandle(2, IntPtr.Zero, out version, out h) != 0) return null;
        try { return ReadBss(h, adapter, null); }
        finally { WlanCloseHandle(h, IntPtr.Zero); }
    }

    static bool TryNative(out Guid adapter, out Signal reading, out bool disconnected)
    {
        adapter = Guid.Empty;
        reading = new Signal();
        disconnected = false;
        uint version;
        IntPtr h, interfaces = IntPtr.Zero, data = IntPtr.Zero;
        if (WlanOpenHandle(2, IntPtr.Zero, out version, out h) != 0) return false;
        try {
            if (WlanEnumInterfaces(h, IntPtr.Zero, out interfaces) != 0) return false;
            int count = Marshal.ReadInt32(interfaces);
            int stride = Marshal.SizeOf(typeof(NativeInterface));
            const int connectedState = 1, disconnectedState = 4, currentConnection = 7;
            bool changing = false;
            for (int i = 0; i < count; i++) {
                var entry = (NativeInterface)Marshal.PtrToStructure(IntPtr.Add(interfaces, 8 + i * stride), typeof(NativeInterface));
                if (entry.State != connectedState && entry.State != disconnectedState) changing = true;
                if (entry.State == disconnectedState && adapter == Guid.Empty) adapter = entry.Id;
                if (entry.State != connectedState) continue;
                adapter = entry.Id;
                int size;
                if (WlanQueryInterface(h, ref adapter, currentConnection, IntPtr.Zero, out size,
                        out data, IntPtr.Zero) != 0 || size < Marshal.SizeOf(typeof(NativeConnection))) return false;
                var info = (NativeConnection)Marshal.PtrToStructure(data, typeof(NativeConnection));
                if (info.State != connectedState || info.Quality < 0 || info.Quality > 100) return false;
                reading = new Signal { name = info.Name.Display(), id = MacText(info.Mac), level = info.Quality };
                ReadBss(h, adapter, reading);
                return reading.ch.Length > 0;
            }
            disconnected = adapter != Guid.Empty && !changing;
            return disconnected;
        } finally {
            if (data != IntPtr.Zero) WlanFreeMemory(data);
            if (interfaces != IntPtr.Zero) WlanFreeMemory(interfaces);
            WlanCloseHandle(h, IntPtr.Zero);
        }
    }
}
