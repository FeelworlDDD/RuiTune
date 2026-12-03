using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace RuiTune.App.Services;

public enum IssueSeverity { Red, Orange, Green }

public sealed class DiagnosticIssue
{
    public IssueSeverity Severity { get; init; }
    public string Message { get; init; } = "";
    public string BadgeText { get; init; } = "";
    public bool ShowMsiExpoGuide { get; init; }
}

public sealed class HardwareSnapshot
{
    public string CpuName { get; set; } = "检测中...";
    public int CpuCores { get; set; }
    public int CpuThreads { get; set; }
    public bool IsAmdCpu { get; set; }
    public bool IsX3D { get; set; }
    public bool IsDualCcdX3D { get; set; }

    public string MotherboardName { get; set; } = "未知主板";
    public string BiosVersion { get; set; } = "未知版本";
    public string BiosDate { get; set; } = "";

    public string GpuName { get; set; } = "未知显卡";
    public string GpuDriverVersion { get; set; } = "未知";
    public bool IsNvidiaGpu { get; set; }

    public int RamTotalGb { get; set; }
    public int RamStickCount { get; set; }
    public int RamConfiguredMts { get; set; }
    public int RamMaxRatedMts { get; set; }
    public bool IsDualChannel => RamStickCount >= 2;

    public string MonitorModel { get; set; } = "主显示器";
    public int CurrentRefreshHz { get; set; } = 60;
    public int MaxRefreshHz { get; set; } = 60;
    public List<int> SupportedRefreshRates { get; set; } = new() { 60 };
    public bool MonitorOnDiscreteGpu { get; set; } = true;

    public string ChipsetDriverVersion { get; set; } = "未检测到";
    public string X3DDriverVersion { get; set; } = "未安装";
    public string GameBarVersion { get; set; } = "未检测到";
    public string BoardSoftwareDetected { get; set; } = "无";

    public string WindowsVersionText { get; set; } = "Windows 11";
    public int WindowsBuild { get; set; }

    public bool IsUltimatePowerPlan { get; set; }
    public bool IsGameModeOn { get; set; }
    public bool IsHagsOn { get; set; }
    public bool IsGameDvrOn { get; set; }
    public bool IsMouseAccelOn { get; set; }
    public bool IsVbsOn { get; set; }

    public int HealthScore { get; set; } = 100;
    public List<DiagnosticIssue> Issues { get; set; } = new();
}

public static class HardwareScanner
{
    public static HardwareSnapshot Scan()
    {
        var snap = new HardwareSnapshot();
        ScanCpu(snap);
        ScanBoardAndBios(snap);
        ScanMemory(snap);
        ScanGpu(snap);
        ScanMonitor(snap);
        ScanInstalledDriversAndApps(snap);
        ScanWindowsVersion(snap);
        ScanWindowsSettings(snap);
        EvaluateHealth(snap);
        return snap;
    }

    private static void ScanCpu(HardwareSnapshot snap)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor");
            foreach (ManagementObject obj in searcher.Get())
            {
                snap.CpuName = (obj["Name"]?.ToString() ?? "未知处理器").Trim();
                snap.CpuCores = Convert.ToInt32(obj["NumberOfCores"] ?? 0);
                snap.CpuThreads = Convert.ToInt32(obj["NumberOfLogicalProcessors"] ?? 0);
                break;
            }
            snap.IsAmdCpu = snap.CpuName.Contains("AMD", StringComparison.OrdinalIgnoreCase) ||
                            snap.CpuName.Contains("Ryzen", StringComparison.OrdinalIgnoreCase);
            snap.IsX3D = snap.CpuName.Contains("X3D", StringComparison.OrdinalIgnoreCase);
            snap.IsDualCcdX3D = snap.IsX3D && (
                snap.CpuName.Contains("9950X3D", StringComparison.OrdinalIgnoreCase) ||
                snap.CpuName.Contains("9900X3D", StringComparison.OrdinalIgnoreCase) ||
                snap.CpuName.Contains("7950X3D", StringComparison.OrdinalIgnoreCase) ||
                snap.CpuName.Contains("7900X3D", StringComparison.OrdinalIgnoreCase) ||
                snap.CpuCores >= 12);
        }
        catch { }
    }

    private static void ScanBoardAndBios(HardwareSnapshot snap)
    {
        try
        {
            using var boardSearcher = new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard");
            foreach (ManagementObject obj in boardSearcher.Get())
            {
                var mfg = obj["Manufacturer"]?.ToString()?.Trim() ?? "";
                var prod = obj["Product"]?.ToString()?.Trim() ?? "";
                snap.MotherboardName = $"{mfg} {prod}".Trim();
                break;
            }
        }
        catch { }

        try
        {
            using var biosSearcher = new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS");
            foreach (ManagementObject obj in biosSearcher.Get())
            {
                snap.BiosVersion = obj["SMBIOSBIOSVersion"]?.ToString()?.Trim() ?? "未知版本";
                var rawDate = obj["ReleaseDate"]?.ToString() ?? "";
                if (rawDate.Length >= 8)
                {
                    snap.BiosDate = $"{rawDate[..4]}-{rawDate[4..6]}-{rawDate[6..8]}";
                }
                break;
            }
        }
        catch { }
    }

    private static void ScanMemory(HardwareSnapshot snap)
    {
        try
        {
            long totalBytes = 0;
            int sticks = 0;
            int configuredSpeed = 0;
            int ratedSpeed = 0;

            using var memSearcher = new ManagementObjectSearcher("SELECT Capacity, Speed, ConfiguredClockSpeed FROM Win32_PhysicalMemory");
            foreach (ManagementObject obj in memSearcher.Get())
            {
                sticks++;
                totalBytes += Convert.ToInt64(obj["Capacity"] ?? 0);
                int sp = Convert.ToInt32(obj["Speed"] ?? 0);
                int cfg = Convert.ToInt32(obj["ConfiguredClockSpeed"] ?? 0);
                if (sp > ratedSpeed) ratedSpeed = sp;
                if (cfg > configuredSpeed) configuredSpeed = cfg;
            }

            snap.RamStickCount = sticks;
            snap.RamTotalGb = (int)Math.Round(totalBytes / 1024.0 / 1024.0 / 1024.0);
            snap.RamMaxRatedMts = ratedSpeed > 0 ? ratedSpeed : configuredSpeed;
            snap.RamConfiguredMts = configuredSpeed > 0 ? configuredSpeed : ratedSpeed;
        }
        catch { }
    }

    private static void ScanGpu(HardwareSnapshot snap)
    {
        try
        {
            using var gpuSearcher = new ManagementObjectSearcher("SELECT Name, DriverVersion FROM Win32_VideoController");
            string bestName = "";
            string bestDriver = "";
            foreach (ManagementObject obj in gpuSearcher.Get())
            {
                var name = obj["Name"]?.ToString()?.Trim() ?? "";
                var drv = obj["DriverVersion"]?.ToString()?.Trim() ?? "";
                if (string.IsNullOrEmpty(name)) continue;

                bool isDiscrete = name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ||
                                  name.Contains("RTX", StringComparison.OrdinalIgnoreCase) ||
                                  name.Contains("GTX", StringComparison.OrdinalIgnoreCase) ||
                                  name.Contains("RX ", StringComparison.OrdinalIgnoreCase);
                if (string.IsNullOrEmpty(bestName) || isDiscrete)
                {
                    bestName = name;
                    bestDriver = drv;
                    if (isDiscrete) break;
                }
            }

            if (!string.IsNullOrEmpty(bestName))
            {
                snap.GpuName = bestName;
                snap.IsNvidiaGpu = bestName.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase);
                snap.GpuDriverVersion = FormatGpuDriverVersion(bestDriver, snap.IsNvidiaGpu);
            }
        }
        catch { }
    }

    private static string FormatGpuDriverVersion(string raw, bool isNvidia)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "未知";
        if (isNvidia)
        {
            // Windows WMI NVIDIA driver format: e.g. 32.0.15.6614 -> 566.14
            var digits = raw.Replace(".", "");
            if (digits.Length >= 5)
            {
                var last5 = digits[^5..];
                return $"{last5[..3]}.{last5[3..]}";
            }
        }
        return raw;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmDeviceName;
        public short dmSpecVersion;
        public short dmDriverVersion;
        public short dmSize;
        public short dmDriverExtra;
        public int dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public int dmDisplayOrientation;
        public int dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel;
        public int dmPelsWidth;
        public int dmPelsHeight;
        public int dmDisplayFlags;
        public int dmDisplayFrequency;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettingsW(string? lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

    private const int ENUM_CURRENT_SETTINGS = -1;

    private static void ScanMonitor(HardwareSnapshot snap)
    {
        try
        {
            using var monSearcher = new ManagementObjectSearcher("SELECT Name FROM Win32_DesktopMonitor");
            foreach (ManagementObject obj in monSearcher.Get())
            {
                var name = obj["Name"]?.ToString()?.Trim();
                if (!string.IsNullOrEmpty(name))
                {
                    snap.MonitorModel = name;
                    break;
                }
            }
        }
        catch { }

        try
        {
            var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
            if (EnumDisplaySettingsW(null, ENUM_CURRENT_SETTINGS, ref dm))
            {
                snap.CurrentRefreshHz = dm.dmDisplayFrequency;
                int curW = dm.dmPelsWidth;
                int curH = dm.dmPelsHeight;
                var rates = new HashSet<int>();
                var mode = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
                for (int i = 0; EnumDisplaySettingsW(null, i, ref mode); i++)
                {
                    if (mode.dmPelsWidth == curW && mode.dmPelsHeight == curH && mode.dmDisplayFrequency >= 50)
                    {
                        rates.Add(mode.dmDisplayFrequency);
                    }
                }
                if (rates.Count > 0)
                {
                    snap.SupportedRefreshRates = rates.OrderByDescending(x => x).ToList();
                    snap.MaxRefreshHz = snap.SupportedRefreshRates[0];
                }
            }
        }
        catch { }

        snap.MonitorOnDiscreteGpu = !snap.GpuName.Contains("Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase);
    }

    private static void ScanInstalledDriversAndApps(HardwareSnapshot snap)
    {
        var roots = new[]
        {
            (RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
            (RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall")
        };

        var foundBoardApps = new List<string>();
        foreach (var (hive, path) in roots)
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
                using var key = baseKey.OpenSubKey(path);
                if (key == null) continue;
                foreach (var subName in key.GetSubKeyNames())
                {
                    using var sub = key.OpenSubKey(subName);
                    var name = sub?.GetValue("DisplayName")?.ToString() ?? "";
                    var ver = sub?.GetValue("DisplayVersion")?.ToString() ?? "";
                    if (string.IsNullOrEmpty(name)) continue;

                    if (name.Contains("AMD Chipset Software", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(ver))
                        snap.ChipsetDriverVersion = ver;
                    else if (name.Contains("3D V-Cache", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(ver))
                        snap.X3DDriverVersion = ver;
                    else if (name.Contains("MSI Center", StringComparison.OrdinalIgnoreCase))
                        foundBoardApps.Add("MSI Center");
                    else if (name.Contains("Armoury Crate", StringComparison.OrdinalIgnoreCase))
                        foundBoardApps.Add("华硕 Armoury Crate");
                    else if (name.Contains("GIGABYTE Control Center", StringComparison.OrdinalIgnoreCase))
                        foundBoardApps.Add("技嘉 GCC");
                }
            }
            catch { }
        }

        if (foundBoardApps.Count > 0)
            snap.BoardSoftwareDetected = string.Join(" / ", foundBoardApps.Distinct());

        // Check Xbox Game Bar version via PowerShell Appx lookup
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell",
                Arguments = "-NoProfile -Command \"(Get-AppxPackage Microsoft.XboxGamingOverlay).Version\"",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var p = Process.Start(psi);
            var outText = p?.StandardOutput.ReadToEnd().Trim() ?? "";
            p?.WaitForExit(2000);
            if (!string.IsNullOrEmpty(outText))
                snap.GameBarVersion = outText;
        }
        catch { }
    }

    private static void ScanWindowsVersion(HardwareSnapshot snap)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            var displayVer = key?.GetValue("DisplayVersion")?.ToString() ?? "";
            var buildStr = key?.GetValue("CurrentBuildNumber")?.ToString() ?? "0";
            int.TryParse(buildStr, out int build);
            snap.WindowsBuild = build;
            var osLabel = build >= 22000 ? "Windows 11" : "Windows 10";
            snap.WindowsVersionText = string.IsNullOrEmpty(displayVer)
                ? $"{osLabel} ({build})"
                : $"{osLabel} {displayVer} ({build})";
        }
        catch { }
    }

    private static void ScanWindowsSettings(HardwareSnapshot snap)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powercfg",
                Arguments = "/getactivescheme",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var p = Process.Start(psi);
            var txt = p?.StandardOutput.ReadToEnd() ?? "";
            p?.WaitForExit(1500);
            snap.IsUltimatePowerPlan = txt.Contains("e9a42b02-d5df-448d-aa00-03f14749eb61", StringComparison.OrdinalIgnoreCase) ||
                                       txt.Contains("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", StringComparison.OrdinalIgnoreCase);
        }
        catch { }

        try
        {
            using var gm = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\GameBar");
            var val = gm?.GetValue("AutoGameModeEnabled");
            snap.IsGameModeOn = val == null || Convert.ToInt32(val) == 1;
        }
        catch { }

        try
        {
            using var gfx = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers");
            var val = gfx?.GetValue("HwSchMode");
            snap.IsHagsOn = val != null && Convert.ToInt32(val) == 2;
        }
        catch { }

        try
        {
            using var dvr = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore");
            var val = dvr?.GetValue("GameDVR_Enabled");
            snap.IsGameDvrOn = val != null && Convert.ToInt32(val) == 1;
        }
        catch { }

        try
        {
            using var mouse = Registry.CurrentUser.OpenSubKey(@"Control Panel\Mouse");
            snap.IsMouseAccelOn = mouse?.GetValue("MouseSpeed")?.ToString() == "1";
        }
        catch { }

        try
        {
            using var vbs = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity");
            var val = vbs?.GetValue("Enabled");
            snap.IsVbsOn = val != null && Convert.ToInt32(val) == 1;
        }
        catch { }
    }

    private static void EvaluateHealth(HardwareSnapshot snap)
    {
        int score = 100;
        var issues = new List<DiagnosticIssue>();

        if (!snap.MonitorOnDiscreteGpu)
        {
            score -= 25;
            issues.Add(new DiagnosticIssue
            {
                Severity = IssueSeverity.Red,
                Message = "显示器可能接在了主板核显接口上，请改插到独立显卡接口",
                BadgeText = "严重影响帧数"
            });
        }

        if (snap.RamMaxRatedMts > 0 && snap.RamConfiguredMts > 0 && snap.RamConfiguredMts < snap.RamMaxRatedMts)
        {
            score -= 15;
            issues.Add(new DiagnosticIssue
            {
                Severity = IssueSeverity.Red,
                Message = $"内存当前只跑在 {snap.RamConfiguredMts}（标称 {snap.RamMaxRatedMts}）→ 需在 BIOS 开启 EXPO",
                ShowMsiExpoGuide = true
            });
        }

        if (snap.MaxRefreshHz > snap.CurrentRefreshHz)
        {
            score -= 12;
            issues.Add(new DiagnosticIssue
            {
                Severity = IssueSeverity.Orange,
                Message = $"显示器当前刷新率 {snap.CurrentRefreshHz}Hz（最高支持 {snap.MaxRefreshHz}Hz）",
                BadgeText = "可一键开满"
            });
        }

        if (snap.IsDualCcdX3D)
        {
            if (snap.X3DDriverVersion == "未安装")
            {
                score -= 15;
                issues.Add(new DiagnosticIssue
                {
                    Severity = IssueSeverity.Red,
                    Message = "双芯片 X3D 未检测到 AMD 3D V-Cache 优化驱动，游戏可能调度错误",
                    BadgeText = "需安装驱动"
                });
            }
            else
            {
                issues.Add(new DiagnosticIssue
                {
                    Severity = IssueSeverity.Green,
                    Message = $"X3D 专用驱动（{snap.X3DDriverVersion}）与 Game Bar（{snap.GameBarVersion}）正常",
                    BadgeText = "正常"
                });
            }
        }

        if (snap.BoardSoftwareDetected != "无")
        {
            score -= 3;
            issues.Add(new DiagnosticIssue
            {
                Severity = IssueSeverity.Orange,
                Message = $"检测到 {snap.BoardSoftwareDetected}，可能和锐调抢着改设置",
                BadgeText = "建议注意"
            });
        }

        if (!snap.IsUltimatePowerPlan)
        {
            score -= 6;
            issues.Add(new DiagnosticIssue
            {
                Severity = IssueSeverity.Orange,
                Message = "电源计划不是“高性能 / 卓越性能”",
                BadgeText = "可一键优化"
            });
        }

        if (snap.IsGameDvrOn)
        {
            score -= 4;
            issues.Add(new DiagnosticIssue
            {
                Severity = IssueSeverity.Orange,
                Message = "后台录制（Game DVR）处于开启状态",
                BadgeText = "可一键优化"
            });
        }

        if (snap.IsVbsOn)
        {
            score -= 2;
            issues.Add(new DiagnosticIssue
            {
                Severity = IssueSeverity.Orange,
                Message = "内存完整性（VBS）已开启（仅专家模式可处理）",
                BadgeText = "专家可调"
            });
        }

        if (snap.ChipsetDriverVersion != "未检测到")
        {
            issues.Add(new DiagnosticIssue
            {
                Severity = IssueSeverity.Green,
                Message = $"AMD 芯片组驱动已安装（版本 {snap.ChipsetDriverVersion}）",
                BadgeText = "正常"
            });
        }

        snap.HealthScore = Math.Clamp(score, 0, 100);
        snap.Issues = issues;
    }
}
