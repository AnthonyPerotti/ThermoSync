using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ThermoSync;

/// <summary>Contadores de vida do disco lidos direto do S.M.A.R.T. (NVMe ou ATA). Campos nulos = o disco não informa.</summary>
public sealed class SmartData
{
    public string Source = "";
    public long? PowerOnHours, PowerCycles, UnsafeShutdowns;
    public double? WrittenGb, ReadGb;
    public long? HostReadCmds, HostWriteCmds;
    public long? BusyMinutes;              // NVMe: tempo em que o controlador ficou ocupado
    public long? MediaErrors, ErrorLogEntries;
    public int? CriticalWarning;           // NVMe: bits de alerta crítico
    public double? AvailableSpare, AvailableSpareThreshold, PercentUsed, Temperature;
    public long? WarnTempMinutes, CritTempMinutes;
    public List<double> ExtraTemps = new();
    // ATA
    public long? Reallocated, ReallocEvents, Pending, Uncorrectable, CrcErrors, SpinRetry, StartStop, LoadCycles, NandWrittenGb;
    public double? LifeLeft;               // ATA: vida restante informada pelo SSD (valor normalizado)
}

/// <summary>Lê o log de saúde NVMe (IOCTL do Windows, sem driver extra) e os atributos S.M.A.R.T. de discos ATA/SATA (WMI).
/// Só leitura. Precisa de administrador, que o app já pede.</summary>
public static class DiskSmart
{
    private const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x2D1400;
    private const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000;
    private const uint FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2, OPEN_EXISTING = 3;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] inBuf, int inSize, byte[] outBuf, int outSize, out int returned, IntPtr ov);

    /// <summary>Log 02h (SMART / Health Information) do NVMe de \\.\PhysicalDriveN.</summary>
    public static SmartData? ReadNvme(int diskIndex)
    {
        using var h = CreateFileW($@"\\.\PhysicalDrive{diskIndex}", GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE,
                                  IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
        if (h.IsInvalid) return null;

        // STORAGE_PROPERTY_QUERY (8 bytes) + STORAGE_PROTOCOL_SPECIFIC_DATA (40 bytes) + 512 bytes do log
        const int hdr = 8, spd = 40, logLen = 512;
        var buf = new byte[hdr + spd + logLen];
        BitConverter.TryWriteBytes(buf.AsSpan(0), 50);        // StorageDeviceProtocolSpecificProperty
        BitConverter.TryWriteBytes(buf.AsSpan(4), 0);         // PropertyStandardQuery
        BitConverter.TryWriteBytes(buf.AsSpan(hdr + 0), 3);   // ProtocolTypeNvme
        BitConverter.TryWriteBytes(buf.AsSpan(hdr + 4), 2);   // NVMeDataTypeLogPage
        BitConverter.TryWriteBytes(buf.AsSpan(hdr + 8), 2);   // log 02h
        BitConverter.TryWriteBytes(buf.AsSpan(hdr + 12), 0);
        BitConverter.TryWriteBytes(buf.AsSpan(hdr + 16), spd);   // ProtocolDataOffset
        BitConverter.TryWriteBytes(buf.AsSpan(hdr + 20), logLen); // ProtocolDataLength
        if (!DeviceIoControl(h, IOCTL_STORAGE_QUERY_PROPERTY, buf, buf.Length, buf, buf.Length, out int got, IntPtr.Zero) || got < hdr + spd + 200)
            return null;

        // Saída: STORAGE_PROTOCOL_DATA_DESCRIPTOR (Version, Size, STORAGE_PROTOCOL_SPECIFIC_DATA) — os dados ficam no mesmo deslocamento
        int dataOff = hdr + BitConverter.ToInt32(buf, hdr + 16);
        if (dataOff < hdr || dataOff + logLen > buf.Length) return null;
        var d = buf.AsSpan(dataOff, logLen);

        static double U128(ReadOnlySpan<byte> s, int o) =>
            BitConverter.ToUInt64(s.Slice(o, 8)) + BitConverter.ToUInt64(s.Slice(o + 8, 8)) * 18446744073709551616.0;
        static long L(double v) => v > long.MaxValue ? long.MaxValue : (long)v;
        static double? Kelvin(int k) => k is > 200 and < 400 ? k - 273 : null;

        var r = new SmartData
        {
            Source = "NVMe (log de saúde)",
            CriticalWarning = d[0],
            Temperature = Kelvin(BitConverter.ToUInt16(d.Slice(1, 2))),
            AvailableSpare = d[3],
            AvailableSpareThreshold = d[4],
            PercentUsed = d[5],
            ReadGb = U128(d, 32) * 512_000 / 1e9,
            WrittenGb = U128(d, 48) * 512_000 / 1e9,
            HostReadCmds = L(U128(d, 64)),
            HostWriteCmds = L(U128(d, 80)),
            BusyMinutes = L(U128(d, 96)),
            PowerCycles = L(U128(d, 112)),
            PowerOnHours = L(U128(d, 128)),
            UnsafeShutdowns = L(U128(d, 144)),
            MediaErrors = L(U128(d, 160)),
            ErrorLogEntries = L(U128(d, 176)),
            WarnTempMinutes = BitConverter.ToUInt32(d.Slice(192, 4)),
            CritTempMinutes = BitConverter.ToUInt32(d.Slice(196, 4)),
        };
        for (int i = 0; i < 8; i++)
            if (Kelvin(BitConverter.ToUInt16(d.Slice(200 + i * 2, 2))) is double t) r.ExtraTemps.Add(t);
        // um log todo zerado = o driver não repassou o comando
        if (r.PowerOnHours == 0 && r.PowerCycles == 0 && r.Temperature == null) return null;
        return r;
    }

    /// <summary>Atributos S.M.A.R.T. ATA de todos os discos que o driver expõe, por InstanceName do WMI.</summary>
    public static Dictionary<string, SmartData> ReadAtaAll()
    {
        var res = new Dictionary<string, SmartData>(StringComparer.OrdinalIgnoreCase);
        using var s = new ManagementObjectSearcher(@"root\wmi", "SELECT InstanceName, VendorSpecific FROM MSStorageDriver_FailurePredictData");
        foreach (ManagementObject o in s.Get())
        {
            if (o["VendorSpecific"] is not byte[] v || v.Length < 362) continue;
            var r = new SmartData { Source = "ATA (S.M.A.R.T.)" };
            bool any = false;
            for (int i = 0; i < 30; i++)
            {
                int p = 2 + i * 12;
                int id = v[p];
                if (id == 0) continue;
                any = true;
                int cur = v[p + 3];
                long raw = v[p + 5] | (long)v[p + 6] << 8 | (long)v[p + 7] << 16 | (long)v[p + 8] << 24 | (long)v[p + 9] << 32 | (long)v[p + 10] << 40;
                long raw32 = raw & 0xFFFFFFFF;
                switch (id)
                {
                    case 4: r.StartStop = raw32; break;
                    case 5: r.Reallocated = raw & 0xFFFF; break;
                    case 9: r.PowerOnHours = raw32; break;
                    case 10: r.SpinRetry = raw32; break;
                    case 12: r.PowerCycles = raw32; break;
                    case 174: case 192: r.UnsafeShutdowns ??= raw32; break;
                    case 177: case 231: case 233: if (cur is > 0 and <= 100) r.LifeLeft ??= cur; break;
                    case 169: if (cur is > 0 and <= 100) r.LifeLeft ??= cur; break;
                    case 190: case 194: if ((raw & 0xFF) is > 0 and < 120) r.Temperature ??= raw & 0xFF; break;
                    case 193: r.LoadCycles = raw32; break;
                    case 196: r.ReallocEvents = raw & 0xFFFF; break;
                    case 197: r.Pending = raw & 0xFFFF; break;
                    case 198: r.Uncorrectable = raw & 0xFFFF; break;
                    case 199: r.CrcErrors = raw32; break;
                    case 241: r.WrittenGb = raw * 512 / 1e9; break;   // LBAs gravados (512 bytes, padrão da maioria)
                    case 242: r.ReadGb = raw * 512 / 1e9; break;
                    case 246: r.WrittenGb ??= raw * 512 / 1e9; break;  // Crucial/Micron: setores gravados pelo host
                    case 249: r.NandWrittenGb = raw; break;            // Intel: NAND gravada em GB
                }
            }
            if (any) res[o["InstanceName"]?.ToString() ?? ""] = r;
        }
        return res;
    }
}
