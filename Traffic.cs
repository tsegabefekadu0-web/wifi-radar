using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

internal sealed class Traffic
{
    // Fixed buffers in MIB_IF_ROW2. Keep the native layout without allocating strings per tick.
    [StructLayout(LayoutKind.Sequential, Size = 257 * 2)]
    struct InterfaceName { }

    [StructLayout(LayoutKind.Sequential, Size = 32)]
    struct PhysicalAddress { }

    [StructLayout(LayoutKind.Sequential)]
    struct InterfaceRow
    {
        public ulong Luid;
        public uint Index;
        public Guid Id;
        public InterfaceName Alias, Description;
        public uint AddressLength;
        public PhysicalAddress Current, Permanent;
        public uint Mtu, Type, TunnelType, MediaType, PhysicalMedium, Access, Direction;
        public byte Flags;
        public uint OperStatus, AdminStatus, MediaState;
        public Guid Network;
        public uint ConnectionType;
        public ulong TransmitSpeed, ReceiveSpeed;
        public ulong InOctets, InUnicast, InOther, InDiscards, InErrors, InUnknown;
        public ulong InUnicastBytes, InMulticastBytes, InBroadcastBytes;
        public ulong OutOctets, OutUnicast, OutOther, OutDiscards, OutErrors;
        public ulong OutUnicastBytes, OutMulticastBytes, OutBroadcastBytes, OutQueue;
    }

    [DllImport("iphlpapi.dll")]
    static extern uint ConvertInterfaceGuidToLuid(ref Guid id, out ulong luid);
    [DllImport("iphlpapi.dll")]
    static extern uint GetIfEntry2(ref InterfaceRow row);

    double down = -1, up = -1;
    public double Down { get { return Interlocked.CompareExchange(ref down, 0, 0); } }
    public double Up { get { return Interlocked.CompareExchange(ref up, 0, 0); } }

    Guid previousAdapter, previousNetwork;
    ulong received, sent;
    long timestamp;

    public void Sample(Guid wifiAdapter)
    {
        var row = new InterfaceRow();
        if (wifiAdapter == Guid.Empty ||
            ConvertInterfaceGuidToLuid(ref wifiAdapter, out row.Luid) != 0 ||
            GetIfEntry2(ref row) != 0 || row.Id != wifiAdapter ||
            row.OperStatus != 1 || row.MediaState == 2)
        {
            previousAdapter = Guid.Empty;
            Interlocked.Exchange(ref down, -1);
            Interlocked.Exchange(ref up, -1);
            return;
        }

        long now = Stopwatch.GetTimestamp();
        double seconds = (now - timestamp) / (double)Stopwatch.Frequency;
        bool continuous = previousAdapter == wifiAdapter && previousNetwork == row.Network &&
            seconds > 0 && seconds <= 4 && row.InOctets >= received && row.OutOctets >= sent;
        Interlocked.Exchange(ref down, continuous ? (row.InOctets - received) / seconds : -1);
        Interlocked.Exchange(ref up, continuous ? (row.OutOctets - sent) / seconds : -1);
        previousAdapter = wifiAdapter;
        previousNetwork = row.Network;
        timestamp = now;
        received = row.InOctets;
        sent = row.OutOctets;
    }
}
