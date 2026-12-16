using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml;

internal static class WifiApi
{
    internal sealed class Network
    {
        public string Name, Profile, Key, Security;
        public int Level;
        public bool Connected, Open, Saved, CanJoin, AutoEligible;
        internal byte[] Ssid;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Available
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Profile;
        public int Length;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] Bytes;
        public int Type, BssidCount, Connectable, Reason, PhyCount;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public int[] Phys;
        public int More, Quality, Security, Auth, Cipher, Flags, Reserved;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Connection
    {
        public int Mode;
        public string Profile;
        public IntPtr Ssid, Bssids;
        public int Type, Flags;
    }

    const string Dll = "wlanapi.dll";
    const int Infrastructure = 1, ConnectedFlag = 1, HasProfile = 2;
    const int InterfaceState = 6, DisconnectedState = 4;
    const int ProfileMode = 0, OpenDiscovery = 3;
    static readonly IntPtr Zero = IntPtr.Zero;
    [DllImport(Dll)] static extern int WlanOpenHandle(int version, IntPtr reserved, out int negotiated, out IntPtr client);
    [DllImport(Dll)] static extern int WlanCloseHandle(IntPtr client, IntPtr reserved);
    [DllImport(Dll)] static extern void WlanFreeMemory(IntPtr data);
    [DllImport(Dll)] static extern int WlanGetAvailableNetworkList(IntPtr client, ref Guid adapter, int flags, IntPtr reserved, out IntPtr list);
    [DllImport(Dll, CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int WlanGetProfile(IntPtr client, ref Guid adapter, string profile, IntPtr reserved, out IntPtr xml, ref int flags, out int access);
    [DllImport(Dll)] static extern int WlanQueryInterface(IntPtr client, ref Guid adapter, int opcode, IntPtr reserved, out int size, out IntPtr data, IntPtr valueType);
    [DllImport(Dll)] static extern int WlanConnect(IntPtr client, ref Guid adapter, ref Connection request, IntPtr reserved);

    static void Check(int code)
    {
        if (code != 0) throw new Win32Exception(code);
    }

    static IntPtr Start()
    {
        int version;
        IntPtr client;
        Check(WlanOpenHandle(2, Zero, out version, out client));
        return client;
    }

    static bool AutomaticProfile(IntPtr client, Guid adapter, string name)
    {
        int flags = 0, access;
        IntPtr xml;
        if (WlanGetProfile(client, ref adapter, name, Zero, out xml, ref flags, out access) != 0) return false;
        try
        {
            using (var reader = XmlReader.Create(new StringReader(Marshal.PtrToStringUni(xml))))
            {
                while (reader.Read())
                    if (reader.NodeType == XmlNodeType.Element && reader.Depth == 1 && reader.LocalName == "connectionMode")
                        return reader.ReadElementContentAsString() == "auto";
            }
            return false;
        }
        catch (XmlException) { return false; }
        finally { WlanFreeMemory(xml); }
    }

    static string SecurityName(int auth, bool open)
    {
        if (open) return "Open";
        switch (auth)
        {
            case 3: return "WPA Enterprise";
            case 4: return "WPA Personal";
            case 6: return "WPA2 Enterprise";
            case 7: return "WPA2 Personal";
            case 8: case 11: return "WPA3 Enterprise";
            case 9: return "WPA3 Personal";
            case 10: return "Enhanced Open";
            default: return "Other security";
        }
    }

    public static List<Network> List(Guid adapter)
    {
        IntPtr client = Start(), data = Zero;
        try
        {
            Check(WlanGetAvailableNetworkList(client, ref adapter, 0, Zero, out data));
            var items = new List<Network>();
            int count = Marshal.ReadInt32(data), stride = Marshal.SizeOf(typeof(Available));
            for (int i = 0; i < count; ++i)
            {
                var a = (Available)Marshal.PtrToStructure(IntPtr.Add(data, 8 + i * stride), typeof(Available));
                if (a.Type != Infrastructure || a.Length <= 0 || a.Length > 32) continue;
                byte[] ssid = a.Bytes.Take(a.Length).ToArray();
                string name = Encoding.UTF8.GetString(ssid);
                if (name.Any(char.IsControl) || name.Any(c => char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format) ||
                    name.Contains("\uFFFD") || name.Trim() != name)
                    name = "SSID " + BitConverter.ToString(ssid);
                bool saved = (a.Flags & HasProfile) != 0 && !string.IsNullOrEmpty(a.Profile);
                bool open = a.Security == 0 && a.Auth == 1 && a.Cipher == 0;
                bool canJoin = a.Connectable != 0 && (open || saved && a.Security != 0);
                items.Add(new Network {
                    Name = name, Security = SecurityName(a.Auth, open), Ssid = ssid, Profile = a.Profile, Level = a.Quality,
                    Connected = (a.Flags & ConnectedFlag) != 0, Open = open, Saved = saved, CanJoin = canJoin,
                    Key = BitConverter.ToString(ssid) + "/" + a.Security + "/" + a.Auth + "/" + a.Cipher + "/" + a.Profile,
                    AutoEligible = canJoin && saved && a.Security != 0 && a.Auth != 10 && AutomaticProfile(client, adapter, a.Profile)
                });
            }
            return items.OrderByDescending(n => n.Level).ThenBy(n => n.Key, StringComparer.Ordinal).ToList();
        }
        finally
        {
            if (data != Zero) WlanFreeMemory(data);
            WlanCloseHandle(client, Zero);
        }
    }

    public static bool Disconnected(Guid adapter)
    {
        IntPtr client = Start(), data = Zero;
        try
        {
            int size;
            Check(WlanQueryInterface(client, ref adapter, InterfaceState, Zero, out size, out data, Zero));
            return size == sizeof(int) && Marshal.ReadInt32(data) == DisconnectedState;
        }
        finally
        {
            if (data != Zero) WlanFreeMemory(data);
            WlanCloseHandle(client, Zero);
        }
    }

    internal static bool Eligible(Network n)
    {
        return n != null && n.Saved && !n.Open && n.CanJoin && n.AutoEligible;
    }

    internal static Network Stronger(List<Network> rows, Network source)
    {
        if (!Eligible(source) || !source.Connected || source.Level > 45 ||
            rows.Count(n => n.Connected) != 1) return null;
        return rows.Where(n => Eligible(n) && !n.Connected && n.Name != source.Name &&
            n.Level >= 60 && n.Level >= source.Level + 20)
            .OrderByDescending(n => n.Level).ThenBy(n => n.Key, StringComparer.Ordinal).FirstOrDefault();
    }

    public static void Join(Guid adapter, Network selected, bool automatic, string roamFrom = null)
    {
        var rows = List(adapter);
        var fresh = rows.FirstOrDefault(n => n.Key == selected.Key);
        if (fresh == null || !fresh.CanJoin)
            throw new InvalidOperationException("This network is no longer available to join.");
        if (roamFrom != null)
        {
            var source = rows.FirstOrDefault(n => n.Connected && n.Key == roamFrom);
            if (!automatic || Stronger(rows, source) != fresh)
                throw new InvalidOperationException("Roaming conditions changed.");
        }
        else if (automatic && (!Eligible(fresh) || !Disconnected(adapter)))
            throw new InvalidOperationException("Automatic connection is no longer applicable.");
        if (fresh.Connected) return;
        IntPtr client = Start();
        var request = new Connection { Type = Infrastructure, Mode = fresh.Open ? OpenDiscovery : ProfileMode,
            Profile = fresh.Open ? null : fresh.Profile };
        try
        {
            request.Ssid = Marshal.AllocHGlobal(36);
            Marshal.WriteInt32(request.Ssid, fresh.Ssid.Length);
            Marshal.Copy(fresh.Ssid, 0, IntPtr.Add(request.Ssid, 4), fresh.Ssid.Length);
            Check(WlanConnect(client, ref adapter, ref request, Zero));
        }
        finally
        {
            if (request.Ssid != Zero) Marshal.FreeHGlobal(request.Ssid);
            WlanCloseHandle(client, Zero);
        }
    }
}
