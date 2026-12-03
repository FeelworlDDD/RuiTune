using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using RuiTune.App.Services;

namespace RuiTune.App;

public partial class MainWindow : Window
{
    private HardwareSnapshot? _snapshot;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        TryEnableMica();
        await RunScanAsync();
    }

    private void TryEnableMica()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            // DWMWA_SYSTEMBACKDROP_TYPE = 38, DWMSBT_MAINWINDOW (Mica) = 2
            int backdropType = 2;
            DwmSetWindowAttribute(hwnd, 38, ref backdropType, sizeof(int));
        }
        catch { }
    }

    private async Task RunScanAsync()
    {
        HomeSubtitle.Text = "正在真实扫描本机硬件、BIOS、驱动与 Windows 游戏设置...";
        _snapshot = await Task.Run(HardwareScanner.Scan);
        BindSnapshot(_snapshot);
    }

    private void BindSnapshot(HardwareSnapshot s)
    {
        MiniDeviceText.Text = $"{s.CpuName} · {s.GpuName}";
        HomeSubtitle.Text = s.IsDualCcdX3D
            ? "已识别到双芯片 X3D 平台，为你核对专属调度驱动、Game Bar 与 BIOS 状态"
            : "已完成本机硬件、BIOS、驱动与 Windows 游戏设置扫描";

        HwCpu.Text = $"{s.CpuName}（{s.CpuCores}核{s.CpuThreads}线程）";
        HwBoard.Text = string.IsNullOrEmpty(s.BiosDate)
            ? $"{s.MotherboardName} · BIOS {s.BiosVersion}"
            : $"{s.MotherboardName} · BIOS {s.BiosVersion} ({s.BiosDate})";
        HwGpu.Text = $"{s.GpuName} · 驱动 {s.GpuDriverVersion}";
        HwRam.Text = s.RamTotalGb > 0
            ? $"{s.RamTotalGb}GB（{s.RamStickCount} 根 · 当前 {s.RamConfiguredMts} / 标称 {s.RamMaxRatedMts}）"
            : "未读取到内存详情";
        HwMonitor.Text = $"{s.MonitorModel} · 当前 {s.CurrentRefreshHz}Hz / 最高 {s.MaxRefreshHz}Hz" +
                         (s.MonitorOnDiscreteGpu ? " · 已接独显 ✅" : " · 可能误接核显 ⚠️");
        HwDrivers.Text = $"芯片组 {s.ChipsetDriverVersion} · X3D {s.X3DDriverVersion} · Game Bar {s.GameBarVersion}";
        HwWindows.Text = s.WindowsVersionText;

        // 健康评分圆环
        HomeScoreNum.Text = s.HealthScore.ToString();
        DrawScoreArc(s.HealthScore);
        int warnCount = s.Issues.Count(i => i.Severity != IssueSeverity.Green);
        HomeScoreSummary.Text = warnCount > 0 ? $"还有 {warnCount} 项可以优化" : "状态极佳，各项关键设置均正常";

        // 问题清单
        IssueListPanel.Children.Clear();
        foreach (var issue in s.Issues)
        {
            IssueListPanel.Children.Add(BuildIssueRow(issue));
        }

        // Windows 优化页显示器刷新率下拉菜单
        MonitorTitleText.Text = $"显示器刷新率（{s.MonitorModel} · 最高 {s.MaxRefreshHz}Hz）";
        RefreshRateCombo.Items.Clear();
        foreach (var hz in s.SupportedRefreshRates)
        {
            string label = hz == s.MaxRefreshHz ? $"{hz} Hz（最高 · 推荐）" : $"{hz} Hz";
            var item = new ComboBoxItem { Content = label, Tag = hz };
            RefreshRateCombo.Items.Add(item);
            if (hz == s.CurrentRefreshHz)
            {
                RefreshRateCombo.SelectedItem = item;
            }
        }
    }

    private UIElement BuildIssueRow(DiagnosticIssue issue)
    {
        var row = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(242, 242, 247)),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 8)
        };

        var dock = new DockPanel();
        if (issue.ShowMsiExpoGuide)
        {
            var guideBtn = new Button
            {
                Content = "查看微星图文教程",
                Style = (Style)FindResource("SecondaryButton")
            };
            guideBtn.Click += (_, _) =>
            {
                MessageBox.Show(
                    "1. 重启电脑时连续按 Delete 键进入微星 BIOS。\n" +
                    "2. 找到 OC → A-XMP / EXPO，开启 Profile 1（恢复内存标称高频）。\n" +
                    "3. 按 F10 保存并重启即可生效。",
                    "微星主板开启 EXPO 引导",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            };
            DockPanel.SetDock(guideBtn, Dock.Right);
            dock.Children.Add(guideBtn);
        }
        else if (!string.IsNullOrEmpty(issue.BadgeText))
        {
            var badge = new Border
            {
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(10, 3, 10, 3),
                Background = issue.Severity switch
                {
                    IssueSeverity.Red => new SolidColorBrush(Color.FromArgb(36, 255, 59, 48)),
                    IssueSeverity.Orange => new SolidColorBrush(Color.FromArgb(36, 255, 159, 10)),
                    _ => new SolidColorBrush(Color.FromArgb(36, 52, 199, 89))
                },
                Child = new TextBlock
                {
                    Text = issue.BadgeText,
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = issue.Severity switch
                    {
                        IssueSeverity.Red => new SolidColorBrush(Color.FromRgb(255, 59, 48)),
                        IssueSeverity.Orange => new SolidColorBrush(Color.FromRgb(217, 119, 6)),
                        _ => new SolidColorBrush(Color.FromRgb(40, 167, 69))
                    }
                }
            };
            DockPanel.SetDock(badge, Dock.Right);
            dock.Children.Add(badge);
        }

        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new Ellipse
        {
            Width = 10,
            Height = 10,
            Margin = new Thickness(0, 0, 10, 0),
            Fill = issue.Severity switch
            {
                IssueSeverity.Red => new SolidColorBrush(Color.FromRgb(255, 59, 48)),
                IssueSeverity.Orange => new SolidColorBrush(Color.FromRgb(255, 159, 10)),
                _ => new SolidColorBrush(Color.FromRgb(52, 199, 89))
            }
        });
        left.Children.Add(new TextBlock
        {
            Text = issue.Message,
            FontSize = 13.5,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 29, 31)),
            VerticalAlignment = VerticalAlignment.Center
        });
        dock.Children.Add(left);

        row.Child = dock;
        return row;
    }

    private void DrawScoreArc(int score)
    {
        ScoreArcPath.Stroke = score >= 80
            ? new SolidColorBrush(Color.FromRgb(52, 199, 89))
            : new SolidColorBrush(Color.FromRgb(255, 159, 10));

        if (score <= 0)
        {
            ScoreArcPath.Data = Geometry.Empty;
            return;
        }

        double angle = Math.Min(359.9, score / 100.0 * 360.0);
        double rad = (angle - 90) * Math.PI / 180.0;
        double cx = 83, cy = 83, r = 75;
        var start = new Point(cx, cy - r);
        var end = new Point(cx + r * Math.Cos(rad), cy + r * Math.Sin(rad));
        bool largeArc = angle > 180.0;

        var fig = new PathFigure { StartPoint = start, IsClosed = false };
        fig.Segments.Add(new ArcSegment(end, new Size(r, r), 0, largeArc, SweepDirection.Clockwise, true));
        ScoreArcPath.Data = new PathGeometry(new[] { fig });
    }

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string tag) return;
        ShowPage(tag);
    }

    private void GotoOneClick_Click(object sender, RoutedEventArgs e) => ShowPage("oneclick");

    private void ShowPage(string pageKey)
    {
        var pages = new Dictionary<string, UIElement>
        {
            ["home"] = PageHome,
            ["oneclick"] = PageOneClick,
            ["stutter"] = PageStutter,
            ["windows"] = PageWindows,
            ["cpu"] = PageCpu,
            ["monitor"] = PageMonitor,
            ["backup"] = PageBackup,
            ["settings"] = PageSettings
        };

        foreach (var kv in pages)
            kv.Value.Visibility = kv.Key == pageKey ? Visibility.Visible : Visibility.Collapsed;

        var navButtons = new[] { NavHome, NavOneClick, NavStutter, NavWindows, NavCpu, NavMonitor, NavBackup, NavSettings };
        foreach (var b in navButtons)
        {
            bool active = (b.Tag as string) == pageKey;
            b.Background = active ? new SolidColorBrush(Color.FromRgb(0, 122, 255)) : Brushes.Transparent;
            b.Foreground = active ? Brushes.White : new SolidColorBrush(Color.FromRgb(29, 29, 31));
            b.FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium;
        }
    }

    private async void Rescan_Click(object sender, RoutedEventArgs e)
    {
        await RunScanAsync();
    }
}
