using System.Management;
using System.Text.RegularExpressions;
using LibreHardwareMonitor.Hardware;

namespace ThermoSync;

public enum DiskVerdict { Good, Warning, Critical, Unknown }

/// <summary>Cartão de saúde de um disco físico (já com os textos prontos para a tela e para o relatório).</summary>
public sealed class DiskHealthCard
{
    public int Index { get; init; }
    public string Title { get; init; } = "";
    public string Meta { get; init; } = "";
    public string Serial { get; init; } = "";
    public DiskVerdict Verdict { get; init; } = DiskVerdict.Unknown;
    /// <summary>Texto do selo; quando vazio, usa o padrão de saúde de disco. (Também usado por Energia e Rede.)</summary>
    public string? Label { get; init; }
    public string VerdictText => Label ?? Verdict switch
    {
        DiskVerdict.Good => "SAUDÁVEL",
        DiskVerdict.Warning => "ATENÇÃO",
        DiskVerdict.Critical => "CRÍTICO",
        _ => "SEM DADOS"
    };
    /// <summary>Atenção, crítico e "sem dados" ganham destaque (selo preenchido); saudável fica só com contorno.</summary>
    public bool IsAlert => Verdict != DiskVerdict.Good;
    public string Reasons { get; init; } = "";
    public double? ProjectedLifeYears { get; init; }
    public double? DailyWriteGb { get; init; }
    public List<KeyValuePair<string, string>> Metrics { get; init; } = new();
}

/// <summary>
/// Lê a saúde dos discos pelo próprio Windows (API de armazenamento + S.M.A.R.T. do WMI) e, quando faltar dado,
/// completa com os sensores do LibreHardwareMonitor. Nada é escrito no disco.
/// </summary>
public static class DiskHealth
{
    private const string StorageScope = @"\\.\root\Microsoft\Windows\Storage";

    private sealed class Raw
    {
        public int Index;
        public string Model = "", Serial = "", Firmware = "", Bus = "", Media = "";
        public long Size;
        public int Health = 5;           // 0 saudável, 1 atenção, 2 não saudável, 5 desconhecido
        public string Pnp = "";
        public bool? PredictFail;
        public double? Temp, TempMax, Wear;
        public long? PowerOnHours, ReadErr, WriteErr, ReadErrUncorrected, WriteErrUncorrected, StartStop;
        public double? WrittenGb, ReadGb;
        public string Letters = "";
        public List<string> LetterList = new();
        public SmartData? Smart;
        public long? Rpm, LogicalSector, PhysicalSector, LoadUnload;
        public double? ReadLatMax, WriteLatMax, FlushLatMax;
        public string Manufactured = "", PartitionStyle = "";
        public bool IsBoot, IsSystem;
    }

    public static List<DiskHealthCard> Read(IEnumerable<SensorRow>? sensors = null)
    {
        var raws = new Dictionary<int, Raw>();

        // 1) Base: Win32_DiskDrive (existe em qualquer Windows)
        try
        {
            using var s = new ManagementObjectSearcher("SELECT Index, Model, SerialNumber, FirmwareRevision, InterfaceType, Size, PNPDeviceID, MediaType FROM Win32_DiskDrive");
            foreach (ManagementObject d in s.Get())
            {
                int idx = Convert.ToInt32(d["Index"] ?? 0);
                string pnp = d["PNPDeviceID"]?.ToString() ?? "";
                raws[idx] = new Raw
                {
                    Index = idx,
                    Model = d["Model"]?.ToString()?.Trim() ?? $"Disco {idx}",
                    Serial = d["SerialNumber"]?.ToString()?.Trim() ?? "",
                    Firmware = d["FirmwareRevision"]?.ToString()?.Trim() ?? "",
                    Bus = pnp.StartsWith("USBSTOR", StringComparison.OrdinalIgnoreCase) ? "USB" : (d["InterfaceType"]?.ToString() ?? ""),
                    Size = Convert.ToInt64(d["Size"] ?? 0L),
                    Pnp = pnp,
                };
            }
        }
        catch (Exception ex) { return new List<DiskHealthCard> { ErrorCard(ex.Message) }; }

        // 2) API de armazenamento: tipo de mídia, saúde geral e contadores de confiabilidade (temperatura, desgaste, horas...)
        try
        {
            var scope = new ManagementScope(StorageScope);
            scope.Connect();
            var idByDeviceId = new Dictionary<string, int>();
            using (var s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM MSFT_PhysicalDisk")))
                foreach (ManagementObject d in s.Get())
                {
                    string devId = d["DeviceId"]?.ToString() ?? "";
                    if (!int.TryParse(devId, out int idx) || !raws.TryGetValue(idx, out var r)) continue;
                    idByDeviceId[devId] = idx;
                    r.Health = Convert.ToInt32(d["HealthStatus"] ?? 5);
                    r.Media = Convert.ToInt32(d["MediaType"] ?? 0) switch { 3 => "HDD", 4 => "SSD", 5 => "SCM", _ => "" };
                    int bus = Convert.ToInt32(d["BusType"] ?? 0);
                    r.Bus = bus switch { 17 => "NVMe", 11 => "SATA", 7 => "USB", 10 => "SAS", 8 => "RAID", _ => r.Bus };
                    var rpm = Num(d["SpindleSpeed"]);
                    r.Rpm = rpm is > 0 and < 30000 ? (long)rpm : null;
                    r.LogicalSector = (long?)Num(d["LogicalSectorSize"]);
                    r.PhysicalSector = (long?)Num(d["PhysicalSectorSize"]);
                }

            try
            {
                using var sd = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT Number, PartitionStyle, IsBoot, IsSystem FROM MSFT_Disk"));
                foreach (ManagementObject d in sd.Get())
                {
                    if (!raws.TryGetValue(Convert.ToInt32(d["Number"] ?? -1), out var r)) continue;
                    r.PartitionStyle = Convert.ToInt32(d["PartitionStyle"] ?? 0) switch { 1 => "MBR", 2 => "GPT", _ => "" };
                    r.IsBoot = d["IsBoot"] is bool b1 && b1;
                    r.IsSystem = d["IsSystem"] is bool b2 && b2;
                }
            }
            catch { }

            using (var s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM MSFT_StorageReliabilityCounter")))
                foreach (ManagementObject c in s.Get())
                {
                    string devId = c["DeviceId"]?.ToString() ?? "";
                    if (!idByDeviceId.TryGetValue(devId, out int idx)) continue;
                    var r = raws[idx];
                    r.Temp = Num(c["Temperature"]);
                    r.TempMax = Num(c["TemperatureMax"]);
                    r.Wear = Num(c["Wear"]);
                    r.PowerOnHours = (long?)Num(c["PowerOnHours"]);
                    r.ReadErr = (long?)Num(c["ReadErrorsTotal"]);
                    r.WriteErr = (long?)Num(c["WriteErrorsTotal"]);
                    r.ReadErrUncorrected = (long?)Num(c["ReadErrorsUncorrected"]);
                    r.WriteErrUncorrected = (long?)Num(c["WriteErrorsUncorrected"]);
                    r.StartStop = (long?)Num(c["StartStopCycleCount"]);
                    r.LoadUnload = (long?)Num(c["LoadUnloadCycleCount"]);
                    r.ReadLatMax = Num(c["ReadLatencyMax"]);
                    r.WriteLatMax = Num(c["WriteLatencyMax"]);
                    r.FlushLatMax = Num(c["FlushLatencyMax"]);
                    r.Manufactured = c["ManufactureDate"]?.ToString()?.Trim() ?? "";
                }
        }
        catch { /* sem a API de armazenamento (ou sem permissão): segue só com o resto */ }

        // 2b) S.M.A.R.T. completo: log de saúde NVMe pelo driver e atributos ATA pelo WMI
        foreach (var r in raws.Values.Where(r => r.Bus == "NVMe"))
            try { r.Smart = DiskSmart.ReadNvme(r.Index); } catch { }
        try
        {
            var ata = DiskSmart.ReadAtaAll();
            foreach (var r in raws.Values.Where(r => r.Smart == null && r.Pnp.Length > 0))
                r.Smart = ata.FirstOrDefault(kv => kv.Key.StartsWith(r.Pnp, StringComparison.OrdinalIgnoreCase)).Value;
        }
        catch { }
        foreach (var r in raws.Values)
        {
            if (r.Smart is not { } sm) continue;
            r.PowerOnHours ??= sm.PowerOnHours;
            r.Temp ??= sm.Temperature;
            r.StartStop ??= sm.StartStop;
            r.LoadUnload ??= sm.LoadCycles;
            if (sm.PercentUsed is double pu) r.Wear ??= Math.Min(100, pu);
            else if (sm.LifeLeft is double ll) r.Wear ??= 100 - ll;
            r.WrittenGb ??= sm.WrittenGb;
            r.ReadGb ??= sm.ReadGb;
        }

        // 3) S.M.A.R.T. "falha prevista" (o disco avisa que vai falhar)
        try
        {
            using var s = new ManagementObjectSearcher(@"root\wmi", "SELECT InstanceName, PredictFailure FROM MSStorageDriver_FailurePredictStatus");
            foreach (ManagementObject p in s.Get())
            {
                string inst = p["InstanceName"]?.ToString() ?? "";
                bool fail = p["PredictFailure"] is bool b && b;
                foreach (var r in raws.Values)
                    if (r.Pnp.Length > 0 && inst.StartsWith(r.Pnp, StringComparison.OrdinalIgnoreCase))
                        r.PredictFail = (r.PredictFail ?? false) || fail;
            }
        }
        catch { }

        // 4) Letras das unidades de cada disco
        try { FillLetters(raws); } catch { }

        // 5) Completa com os sensores do LibreHardwareMonitor
        if (sensors != null)
        {
            var list = sensors.Where(x => x.HardwareType == HardwareType.Storage).ToList();
            foreach (var r in raws.Values)
            {
                var mine = list.Where(x => x.Hardware.Contains(r.Model, StringComparison.OrdinalIgnoreCase) ||
                                           r.Model.Contains(x.Hardware, StringComparison.OrdinalIgnoreCase)).ToList();
                if (mine.Count == 0) continue;
                if (r.Temp == null)
                    r.Temp = mine.FirstOrDefault(x => x.Type == SensorType.Temperature && x.RawValue is > 0)?.RawValue;
                if (r.Wear == null)
                {
                    var used = mine.FirstOrDefault(x => x.Name.Contains("Percentage Used", StringComparison.OrdinalIgnoreCase))?.RawValue;
                    var left = mine.FirstOrDefault(x => x.Name.Contains("Remaining Life", StringComparison.OrdinalIgnoreCase))?.RawValue;
                    if (used != null) r.Wear = used;
                    else if (left != null) r.Wear = 100 - left;
                }
                r.WrittenGb ??= mine.FirstOrDefault(x => x.Name.Contains("Data Written", StringComparison.OrdinalIgnoreCase) ||
                                                       x.Name.Contains("Host Writes", StringComparison.OrdinalIgnoreCase))?.RawValue;
                r.ReadGb ??= mine.FirstOrDefault(x => x.Name.Contains("Data Read", StringComparison.OrdinalIgnoreCase) ||
                                                    x.Name.Contains("Host Reads", StringComparison.OrdinalIgnoreCase))?.RawValue;
            }
        }

        return raws.Values.OrderBy(r => r.Index).Select(ToCard).ToList();
    }

    private static double? Num(object? v)
    {
        if (v == null) return null;
        try
        {
            double d = Convert.ToDouble(v);
            // 0xFFFF.. / valores gigantes = "não suportado" em vários drivers
            return d < 0 || d > 1e12 ? null : d;
        }
        catch { return null; }
    }

    private static DiskHealthCard ErrorCard(string msg) => new()
    {
        Title = "Não foi possível ler os discos",
        Verdict = DiskVerdict.Unknown,
        Reasons = msg,
    };

    private static void FillLetters(Dictionary<int, Raw> raws)
    {
        var diskOfPart = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using (var s = new ManagementObjectSearcher("SELECT Antecedent, Dependent FROM Win32_DiskDriveToDiskPartition"))
            foreach (ManagementObject a in s.Get())
                if (RefId(a["Antecedent"]) is string disk && RefId(a["Dependent"]) is string part) diskOfPart[part] = disk;

        var letters = new Dictionary<int, List<string>>();
        using (var s = new ManagementObjectSearcher("SELECT Antecedent, Dependent FROM Win32_LogicalDiskToPartition"))
            foreach (ManagementObject a in s.Get())
                if (RefId(a["Antecedent"]) is string part && RefId(a["Dependent"]) is string letter &&
                    diskOfPart.TryGetValue(part, out var disk))
                {
                    var m = Regex.Match(disk, @"PHYSICALDRIVE(\d+)", RegexOptions.IgnoreCase);
                    if (!m.Success) continue;
                    int idx = int.Parse(m.Groups[1].Value);
                    if (!letters.TryGetValue(idx, out var l)) letters[idx] = l = new List<string>();
                    l.Add(letter);
                }
        foreach (var kv in letters)
            if (raws.TryGetValue(kv.Key, out var r))
            {
                r.LetterList = kv.Value.Distinct().OrderBy(x => x).ToList();
                r.Letters = string.Join(" ", r.LetterList);
            }
    }

    private static string? RefId(object? reference)
    {
        var m = Regex.Match(reference?.ToString() ?? "", "DeviceID=\"(.*)\"");
        return m.Success ? m.Groups[1].Value.Replace("\\\\", "\\") : null;
    }

    private static DiskHealthCard ToCard(Raw r)
    {
        bool isSsd = r.Media == "SSD" || r.Bus == "NVMe";
        bool isUsb = r.Bus == "USB";
        var crit = new List<string>();
        var warn = new List<string>();
        bool anyData = r.Health != 5 || r.PredictFail != null || r.Wear != null || r.Temp != null || r.PowerOnHours != null || r.Smart != null;

        if (r.PredictFail == true) crit.Add("O próprio disco avisa (S.M.A.R.T.) que deve falhar em breve. Faça backup agora.");
        if (r.Health == 2) crit.Add("O Windows classifica o disco como NÃO saudável.");
        else if (r.Health == 1) warn.Add("O Windows classifica a saúde do disco como \"atenção\".");

        if (r.Wear is double w)
        {
            if (w >= 95) crit.Add($"Desgaste de {w:0}%: o SSD está no fim da vida útil. Troque e faça backup.");
            else if (w >= 80) warn.Add($"Desgaste de {w:0}%: o SSD já gastou boa parte da vida útil. Planeje a troca.");
        }
        if (r.Temp is double t)
        {
            double okMax = isSsd ? 70 : 55, critMax = isSsd ? 85 : 65;
            if (t >= critMax) crit.Add($"Temperatura de {t:0} °C é muito alta para este disco.");
            else if (t >= okMax) warn.Add($"Temperatura de {t:0} °C está alta. Melhore a ventilação.");
        }
        if (r.ReadErrUncorrected > 0 || r.WriteErrUncorrected > 0)
            warn.Add($"Erros não corrigidos: {r.ReadErrUncorrected ?? 0} de leitura e {r.WriteErrUncorrected ?? 0} de escrita.");

        if (r.Smart is { } sm)
        {
            if (sm.CriticalWarning is int cw && cw != 0)
            {
                var bits = new List<string>();
                if ((cw & 0x01) != 0) bits.Add("área reserva abaixo do limite");
                if ((cw & 0x02) != 0) bits.Add("temperatura fora do limite");
                if ((cw & 0x04) != 0) bits.Add("confiabilidade degradada");
                if ((cw & 0x08) != 0) bits.Add("disco em modo somente leitura");
                if ((cw & 0x10) != 0) bits.Add("falha no backup de memória volátil");
                crit.Add("O SSD NVMe emitiu alerta crítico: " + (bits.Count > 0 ? string.Join(", ", bits) : $"código 0x{cw:X2}") + ".");
            }
            if (sm.AvailableSpare is double sp && sm.AvailableSpareThreshold is double thr && thr > 0 && sp <= thr && (sm.CriticalWarning & 1) == 0)
                crit.Add($"Área reserva em {sp:0}% (limite {thr:0}%): o SSD está sem blocos de troca.");
            if (sm.MediaErrors > 0)
                warn.Add($"{sm.MediaErrors:N0} erro(s) de integridade de dados registrados pelo SSD.");
            if (sm.Pending > 0) crit.Add($"{sm.Pending:N0} setor(es) pendente(s): o disco não conseguiu ler esses setores. Faça backup.");
            if (sm.Uncorrectable > 0) crit.Add($"{sm.Uncorrectable:N0} setor(es) incorrigível(is) encontrados.");
            if (sm.Reallocated > 0) warn.Add($"{sm.Reallocated:N0} setor(es) realocado(s): o disco já trocou setores ruins por reservas.");
            if (sm.CrcErrors > 0) warn.Add($"{sm.CrcErrors:N0} erro(s) de comunicação (CRC): costuma ser cabo SATA ruim ou mal encaixado.");
        }

        DiskVerdict v = crit.Count > 0 ? DiskVerdict.Critical
                      : warn.Count > 0 ? DiskVerdict.Warning
                      : anyData ? DiskVerdict.Good : DiskVerdict.Unknown;

        var reasons = crit.Concat(warn).ToList();
        if (reasons.Count == 0)
            reasons.Add(v == DiskVerdict.Good
                ? "Nenhum problema encontrado nas leituras disponíveis."
                : "Este disco não informa dados de saúde (comum em pendrives e alguns HDs externos).");

        string kind = r.Media.Length > 0 ? r.Media : (isSsd ? "SSD" : "");
        var meta = new[] { kind, r.Bus, FmtSize(r.Size), r.Letters.Length > 0 ? "Unidades: " + r.Letters : "" }
                   .Where(x => !string.IsNullOrEmpty(x));

        var metrics = new List<KeyValuePair<string, string>>();
        void M(string k, string? val) { if (val != null) metrics.Add(new(k, val)); }
        var sm2 = r.Smart;
        // --- uso e vida ---
        M("Tempo ligado", r.PowerOnHours is long h ? FmtHours(h) : null);
        M("Vezes que foi ligado", sm2?.PowerCycles is long pc ? $"{pc:N0}" : null);
        M("Desligamentos inesperados", sm2?.UnsafeShutdowns is long us ? $"{us:N0}" + (sm2.PowerCycles is long pc2 && pc2 > 0 ? $" ({100.0 * us / pc2:0.#}% das vezes)" : "") : null);
        M("Total gravado", r.WrittenGb is double wg && wg > 0 ? FmtGb(wg) : null);
        M("Total lido", r.ReadGb is double rg && rg > 0 ? FmtGb(rg) : null);
        M("Gravado na memória NAND", sm2?.NandWrittenGb is long ng && ng > 0 ? FmtGb(ng) : null);
        M("Comandos de leitura / escrita", sm2?.HostReadCmds is long hr && sm2.HostWriteCmds is long hw ? $"{FmtCount(hr)} / {FmtCount(hw)}" : null);
        M("Tempo ocupado do controlador", sm2?.BusyMinutes is long bm && bm > 0 ? FmtHours(bm / 60) : null);
        M("Ciclos liga/desliga do motor", r.StartStop is long ss ? $"{ss:N0}" : null);
        M("Ciclos de estacionamento da cabeça", r.LoadUnload is long lu && lu > 0 ? $"{lu:N0}" : null);
        // --- saúde ---
        if (r.Wear is double wr) { M("Desgaste", $"{wr:0}%"); M("Vida útil restante", $"{Math.Max(0, 100 - wr):0}%"); }
        M("Área reserva disponível", sm2?.AvailableSpare is double asp ? $"{asp:0}%" + (sm2.AvailableSpareThreshold is double ast && ast > 0 ? $" (alerta em {ast:0}%)" : "") : null);
        M("Erros de integridade de mídia", sm2?.MediaErrors is long me ? $"{me:N0}" : null);
        M("Entradas no log de erros", sm2?.ErrorLogEntries is long el ? $"{el:N0}" : null);
        M("Setores realocados", sm2?.Reallocated is long ra ? $"{ra:N0}" + (sm2.ReallocEvents is long rev && rev > 0 ? $" ({rev:N0} eventos)" : "") : null);
        M("Setores pendentes", sm2?.Pending is long pe ? $"{pe:N0}" : null);
        M("Setores incorrigíveis", sm2?.Uncorrectable is long un ? $"{un:N0}" : null);
        M("Erros de cabo/interface (CRC)", sm2?.CrcErrors is long crc ? $"{crc:N0}" : null);
        M("Tentativas de girar o motor", sm2?.SpinRetry is long sr && sr > 0 ? $"{sr:N0}" : null);
        M("Erros de leitura", r.ReadErr is long re ? $"{re:N0}" + (r.ReadErrUncorrected is long ru && ru > 0 ? $" ({ru:N0} não corrigidos)" : "") : null);
        M("Erros de escrita", r.WriteErr is long we ? $"{we:N0}" + (r.WriteErrUncorrected is long wu && wu > 0 ? $" ({wu:N0} não corrigidos)" : "") : null);
        // --- temperatura ---
        M("Temperatura", r.Temp is double tt ? $"{tt:0} °C" + (r.TempMax is double tm && tm > 0 ? $" (máx. registrado {tm:0})" : "") : null);
        M("Sensores de temperatura", sm2 is { ExtraTemps.Count: > 1 } ? string.Join(" · ", sm2.ExtraTemps.Select(x => $"{x:0} °C")) : null);
        M("Tempo acima da temp. de alerta", sm2?.WarnTempMinutes is long wt ? FmtMinutes(wt) : null);
        M("Tempo acima da temp. crítica", sm2?.CritTempMinutes is long ct ? FmtMinutes(ct) : null);
        M("Latência máx. leitura / escrita", r.ReadLatMax is double rl && r.WriteLatMax is double wl && (rl > 0 || wl > 0) ? $"{rl:N0} / {wl:N0} ms" : null);

        // SSD lifetime projection based on daily write rate and wear
        double? projectedLifeYears = null;
        double? dailyWriteGb = null;
        if (isSsd && r.WrittenGb is > 0 && r.PowerOnHours is > 24)
        {
            double days = r.PowerOnHours.Value / 24.0;
            dailyWriteGb = r.WrittenGb.Value / days;
            if (r.Wear is > 0 and < 100)
            {
                double remainingPct = 100.0 - r.Wear.Value;
                double pctPerDay = r.Wear.Value / days;
                if (pctPerDay > 0)
                {
                    double daysRemaining = remainingPct / pctPerDay;
                    projectedLifeYears = daysRemaining / 365.25;
                    M("Gravação diária média", $"{dailyWriteGb:0.#} GB/dia");
                    M("Vida útil estimada restante", projectedLifeYears > 10 ? "10+ anos" : $"{projectedLifeYears:0.#} anos ({daysRemaining:N0} dias)");
                }
            }
            else
            {
                M("Gravação diária média", $"{dailyWriteGb:0.#} GB/dia");
            }
        }
        M("Falha prevista (S.M.A.R.T.)", r.PredictFail is bool pf ? (pf ? "SIM" : "Não") : null);
        M("Saúde segundo o Windows", r.Health switch { 0 => "Saudável", 1 => "Atenção", 2 => "Não saudável", _ => null });
        // --- técnico ---
        M("Firmware", r.Firmware.Length > 0 ? r.Firmware : null);
        M("Número de série", r.Serial.Length > 0 ? r.Serial : null);
        M("Rotação", r.Rpm is long rpm ? $"{rpm:N0} RPM" : null);
        M("Setor lógico / físico", r.LogicalSector is long ls && r.PhysicalSector is long ps && ls > 0 ? $"{ls} / {ps} bytes" : null);
        M("Tabela de partições", r.PartitionStyle.Length > 0
            ? r.PartitionStyle + (r.IsSystem || r.IsBoot ? " · disco do Windows" : "") : null);
        M("Data de fabricação", r.Manufactured.Length > 0 ? r.Manufactured : null);
        foreach (var letter in r.LetterList)
        {
            try
            {
                var di = new System.IO.DriveInfo(letter);
                if (!di.IsReady) continue;
                double used = 1 - (double)di.TotalFreeSpace / Math.Max(1, di.TotalSize);
                M($"Unidade {letter} ({di.DriveFormat})",
                  $"{FmtSize(di.TotalFreeSpace)} livres de {FmtSize(di.TotalSize)} ({used:P0} usado)");
            }
            catch { }
        }
        M("Fonte do S.M.A.R.T.", sm2?.Source);

        return new DiskHealthCard
        {
            Index = r.Index,
            Title = r.Model,
            Meta = string.Join(" · ", meta),
            Serial = r.Serial,
            Verdict = isUsb && !anyData ? DiskVerdict.Unknown : v,
            Reasons = string.Join(" ", reasons),
            ProjectedLifeYears = projectedLifeYears,
            DailyWriteGb = dailyWriteGb,
            Metrics = metrics,
        };
    }

    private static string FmtHours(long h)
    {
        if (h < 48) return $"{h:N0} h";
        double days = h / 24.0;
        return days >= 365
            ? $"{h:N0} h ({days / 365.25:0.0} anos)"
            : $"{h:N0} h ({days:N0} dias)";
    }

    private static string FmtMinutes(long m) => m < 60 ? $"{m:N0} min" : $"{m / 60.0:N1} h";

    private static string FmtGb(double gb) => gb >= 1000 ? $"{gb / 1000:N2} TB" : $"{gb:N0} GB";

    private static string FmtCount(long n) => n switch
    {
        >= 1_000_000_000 => $"{n / 1e9:0.##} bi",
        >= 1_000_000 => $"{n / 1e6:0.#} mi",
        _ => $"{n:N0}"
    };

    private static string FmtSize(long b)
    {
        double v = b; string[] u = { "B", "KB", "MB", "GB", "TB" }; int i = 0;
        while (v >= 1000 && i < u.Length - 1) { v /= 1000; i++; }
        return b > 0 ? $"{v:0.#} {u[i]}" : "";
    }
}
