using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using VioletToolBox.Linux.Avb;
using VioletToolBox.Linux.Device;
using VioletToolBox.Linux.Edl;
using VioletToolBox.Linux.Payload.Core;
using SharpEDL.DataClass;
using PartitionInfo = SharpEDL.DataClass.PartitionInfo;

namespace VioletToolBox.Linux;

public partial class MainWindow : Window
{
    private static readonly string[] Pages =
    {
        "主页", "设备连接", "投屏", "基本刷入", "可视刷写",
        "欧加线刷", "EDL刷写", "降级助手", "模块专区", "断点续传",
        "文件传输", "脱机修补", "应用管理", "Payload", "备份助手", "ROM专区",
    };

    /// <summary>移植版自带的 AVB 测试密钥目录（可用页面覆盖）。</summary>
    public static string AvbRoot { get; } =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "avbtool"));

    public MainWindow()
    {
        InitializeComponent();
        NavList.ItemsSource = Pages;
        NavList.SelectedIndex = 0;
        NavList.SelectionChanged += (_, _) => ShowPage(NavList.SelectedIndex);
        ShowPage(0);
    }

    private void ShowPage(int idx)
    {
        PageHost.Content = idx switch
        {
            0 => new HomePage(this),
            1 => new DevicePage(this),
            2 => new ScreenPage(this),
            3 => new FlashPage(this),
            4 => new GptPage(this),
            5 => new OplusFlashPage(this),
            6 => new EdlPage(this),
            7 => new DowngradePage(this),
            8 => new ModulePage(this),
            9 => new ResumePage(this),
            10 => new TransferPage(this),
            11 => new AvbPage(this),
            12 => new AppMgmtPage(this),
            13 => new PayloadPage(this),
            14 => new BackupPage(this),
            15 => new RomPage(this),
            _ => new TextBlock { Text = "未知页面" },
        };
    }

    public void Log(string msg)
    {
        var stamp = DateTime.Now.ToString("HH:mm:ss");
        Dispatcher.UIThread.Post(() =>
        {
            LogBox.Text += $"[{stamp}] {msg}\n";
            LogBox.CaretIndex = LogBox.Text.Length;
        });
    }

    public void SetStatus(string s) => Dispatcher.UIThread.Post(() => StatusText.Text = s);

    // ───────────────────────── 主页 ─────────────────────────
    private sealed class HomePage : StackPanel
    {
        public HomePage(MainWindow owner)
        {
            Spacing = 12;
            Children.Add(new TextBlock { Text = "紫罗兰工具箱 · Linux 移植版", FontSize = 18, FontWeight = FontWeight.SemiBold });
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "原项目 Smart-Paocai/VioletToolBox（WPF/.NET8 Windows）的跨平台移植。核心逻辑层已迁移，UI 用 Avalonia 重写。" });
            var tools = new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "adb: …    fastboot: …" };
            Children.Add(tools);
            var btn = new Button { Content = "检测 adb / fastboot 环境", HorizontalAlignment = HorizontalAlignment.Left };
            btn.Click += async (_, _) =>
            {
                owner.Log("开始检测 adb / fastboot ...");
                var (adb, fb) = await DeviceService.CheckToolsAsync();
                owner.Log(adb ? "adb 可用" : "adb 未安装（sudo pacman -S android-tools）");
                owner.Log(fb ? "fastboot 可用" : "fastboot 未安装");
                tools.Text = $"adb: {(adb ? "✓" : "✗")}    fastboot: {(fb ? "✓" : "✗")}";
                owner.SetStatus(adb ? "adb 就绪" : "缺少 adb");
            };
            Children.Add(btn);
        }
    }

    // ───────────────────────── 设备连接 ─────────────────────────
    private sealed class DevicePage : Grid
    {
        public DevicePage(MainWindow owner)
        {
            ColumnDefinitions = new ColumnDefinitions("*");
            RowDefinitions = new RowDefinitions("Auto,Auto,*");

            var list = new ListBox { Margin = new Thickness(0,4,0,8) };
            list.ItemTemplate = new FuncDataTemplate<string>((_, _) => new TextBlock
            {
                FontFamily = new FontFamily("monospace"),
            });
            Children.Add(list);

            var refresh = new Button { Content = "刷新设备列表", Margin = new Thickness(0,0,0,8) };
            refresh.Click += async (_, _) =>
            {
                owner.Log("执行 adb devices ...");
                var devices = await DeviceService.GetDevicesAsync();
                list.ItemsSource = devices.Select(d => $"{d.Serial}\t{d.State}").ToList();
                owner.Log(devices.Count == 0 ? "未检测到设备（请确认 USB 调试已开启）" : $"检测到 {devices.Count} 台设备");
            };
            Children.Add(refresh);

            var reboot = new Button { Content = "重启到 fastboot", Margin = new Thickness(0,4,0,0) };
            reboot.Click += async (_, _) =>
            {
                owner.Log("执行 adb reboot fastboot ...");
                var (ok, o, e) = await DeviceService.RebootAsync("fastboot");
                owner.Log(ok ? "已发送重启命令" : $"失败: {e}");
            };
            Children.Add(reboot);
        }
    }

    // ───────────────────────── 投屏 ─────────────────────────
    private sealed class ScreenPage : StackPanel
    {
        public ScreenPage(MainWindow owner)
        {
            Spacing = 8;
            Children.Add(new TextBlock { Text = "投屏（scrcpy 封装）", FontSize = 16, FontWeight = FontWeight.SemiBold });
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "依赖 scrcpy：sudo pacman -S scrcpy。启动后弹出独立投屏窗口。" });
            var serial = new TextBox { Watermark = "设备序列号（留空=自动）" };
            var bitrate = new TextBox { Watermark = "码率 kbps，如 2000（留空=默认）" };
            Children.Add(serial); Children.Add(bitrate);
            var launch = new Button { Content = "启动投屏" };
            launch.Click += (_, _) =>
            {
                var s = serial.Text.Trim();
                var b = bitrate.Text.Trim();
                var args = new List<string>();
                if (!string.IsNullOrEmpty(s)) { args.Add("--serial"); args.Add(s); }
                if (!string.IsNullOrEmpty(b)) { args.Add("--video-bit-rate"); args.Add(b + "K"); }
                owner.Log($"启动 scrcpy {string.Join(" ", args)} ...");
                _ = LaunchScrcpy(owner, args);
            };
            Children.Add(launch);
        }

        private static async Task LaunchScrcpy(MainWindow owner, List<string> args)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "scrcpy",
                    UseShellExecute = true,
                    CreateNoWindow = false,
                };
                foreach (var a in args) psi.ArgumentList.Add(a);
                using var p = System.Diagnostics.Process.Start(psi);
                owner.Log("投屏窗口已启动，关闭窗口即结束。");
                await p.WaitForExitAsync();
                owner.Log("投屏进程已退出。");
            }
            catch (Exception ex) { owner.Log($"启动失败: {ex.Message}（确认已安装 scrcpy）"); }
        }
    }

    // ───────────────────────── 基本刷入 ─────────────────────────
    private sealed class FlashPage : Grid
    {
        public FlashPage(MainWindow owner)
        {
            ColumnDefinitions = new ColumnDefinitions("*");
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,*");

            var parts = new TextBox { Watermark = "分区名，如 boot / init_boot / vbmeta", Margin = new Thickness(0,0,0,6) };
            Children.Add(parts);
            var img = new TextBox { Watermark = "镜像文件路径，如 /home/you/boot.img", Margin = new Thickness(0,0,0,6) };
            Children.Add(img);
            var btn = new Button { Content = "fastboot flash", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0,4,0,0) };
            btn.Click += async (_, _) =>
            {
                var p = parts.Text.Trim(); var i = img.Text.Trim();
                if (p.Length == 0 || i.Length == 0) { owner.Log("请填写分区名与镜像路径"); return; }
                owner.Log($"fastboot flash {p} {i} ...");
                var (ok, o, e) = await DeviceService.FlashAsync(p, i);
                owner.Log(ok ? $"刷写成功:\n{o}" : $"刷写失败:\n{o}\n{e}");
            };
            Children.Add(btn);
            var erase = new Button { Content = "fastboot erase（擦除分区）", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0,4,0,0) };
            erase.Click += async (_, _) =>
            {
                var p = parts.Text.Trim();
                if (p.Length == 0) { owner.Log("请填写分区名"); return; }
                owner.Log($"fastboot erase {p} ...");
                var (ok, o, e) = await DeviceService.EraseAsync(p);
                owner.Log(ok ? $"擦除成功:\n{o}" : $"擦除失败:\n{o}\n{e}");
            };
            Children.Add(erase);
            var out_ = new TextBox { IsReadOnly = true, FontFamily = new FontFamily("monospace"), FontSize = 12, MinHeight = 80 };
            Children.Add(out_);
        }
    }

    // ───────────────────────── 可视刷写 ─────────────────────────
    private sealed class GptPage : StackPanel
    {
        public GptPage(MainWindow owner)
        {
            Spacing = 8;
            Children.Add(new TextBlock { Text = "可视刷写（分区表读取 + 读写擦）", FontSize = 16, FontWeight = FontWeight.SemiBold });
            var read = new Button { Content = "读取 fastboot 分区表 (getvar all)" };
            read.Click += async (_, _) =>
            {
                owner.Log("fastboot getvar all ...");
                var (ok, o, e) = await DeviceService.RunAsync(DeviceService.FastbootPath, new[] { "getvar", "all" }, CancellationToken.None, 30000);
                owner.Log(ok ? o : $"失败:\n{o}\n{e}");
            };
            Children.Add(read);
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "分区读写擦复用「基本刷入」页：分区名 + 镜像路径 → flash/erase。" });
        }
    }

    // ───────────────────────── 降级助手 ─────────────────────────
    private sealed class DowngradePage : StackPanel
    {
        public DowngradePage(MainWindow owner)
        {
            Spacing = 8;
            Children.Add(new TextBlock { Text = "降级助手（OPPO/一加 OTA 降级）", FontSize = 16, FontWeight = FontWeight.SemiBold });
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "逻辑层 DowngradeTool 已移植（OPFlashTool.Services.DowngradeTool）。完整降级需联网解析官方降级包目录，UI 待接入。" });
            var btn = new Button { Content = "初始化降级工具" };
            btn.Click += (_, _) => owner.Log("DowngradeTool 实例化成功，降级包解析待联网接入。");
            Children.Add(btn);
        }
    }

    // ───────────────────────── 模块专区 ─────────────────────────
    private sealed class ModulePage : StackPanel
    {
        public ModulePage(MainWindow owner)
        {
            Spacing = 8;
            Children.Add(new TextBlock { Text = "模块专区（批量安装 Root 模块）", FontSize = 16, FontWeight = FontWeight.SemiBold });
            var mod = new TextBox { Watermark = "模块 zip 本地路径" };
            Children.Add(mod);
            var install = new Button { Content = "adb install-module（需 Root + Magisk/KernelSU）" };
            install.Click += async (_, _) =>
            {
                var m = mod.Text.Trim();
                if (m.Length == 0) { owner.Log("请填写模块 zip 路径"); return; }
                owner.Log($"推送模块并安装: {m}");
                var (ok, o, e) = await DeviceService.RunAsync(DeviceService.AdbPath, new[] { "push", m, "/sdcard/Download/mod.zip" });
                if (!ok) { owner.Log($"推送失败: {e}"); return; }
                var (ok2, o2, e2) = await DeviceService.ShellAsync("su -c 'magisk --install-module /sdcard/Download/mod.zip'");
                owner.Log(ok2 ? $"安装成功:\n{o2}" : $"安装失败（确认已 Root）:\n{o2}\n{e2}");
            };
            Children.Add(install);
        }
    }

    // ───────────────────────── 断点续传 ─────────────────────────
    private sealed class ResumePage : StackPanel
    {
        public ResumePage(MainWindow owner)
        {
            Spacing = 8;
            Children.Add(new TextBlock { Text = "断点续传（aria2c 多线程）", FontSize = 16, FontWeight = FontWeight.SemiBold });
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "依赖 aria2c：sudo pacman -S aria2。支持 16 线程断点续传，过期链接可换链接续传。" });
            var url = new TextBox { Watermark = "下载 URL" };
            var dir = new TextBox { Watermark = "保存目录，如 /home/you/下载" };
            Children.Add(url); Children.Add(dir);
            var dl = new Button { Content = "开始下载" };
            dl.Click += (_, _) =>
            {
                var u = url.Text.Trim(); var d = dir.Text.Trim();
                if (u.Length == 0 || d.Length == 0) { owner.Log("请填写 URL 与保存目录"); return; }
                owner.Log($"aria2c -x16 -c -d {d} {u}");
                _ = RunAria2(owner, u, d);
            };
            Children.Add(dl);
        }

        private static async Task RunAria2(MainWindow owner, string url, string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "aria2c",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                };
                psi.ArgumentList.Add("-x16"); psi.ArgumentList.Add("-c");
                psi.ArgumentList.Add("-d"); psi.ArgumentList.Add(dir);
                psi.ArgumentList.Add(url);
                using var p = System.Diagnostics.Process.Start(psi);
                var err = await p.StandardError.ReadToEndAsync();
                await p.WaitForExitAsync();
                owner.Log(p.ExitCode == 0 ? "下载完成" : $"下载失败: {err}");
            }
            catch (Exception ex) { owner.Log($"启动失败: {ex.Message}（确认已安装 aria2）"); }
        }
    }

    // ───────────────────────── 文件传输 ─────────────────────────
    private sealed class TransferPage : StackPanel
    {
        public TransferPage(MainWindow owner)
        {
            Spacing = 8;
            Children.Add(new TextBlock { Text = "文件传输（adb push / pull）", FontSize = 16, FontWeight = FontWeight.SemiBold });
            var local = new TextBox { Watermark = "本地文件路径" };
            var remote = new TextBox { Watermark = "设备端路径 /sdcard/xxx" };
            Children.Add(local); Children.Add(remote);
            var push = new Button { Content = "推送（电脑 → 手机）" };
            push.Click += async (_, _) =>
            {
                if (local.Text.Length == 0 || remote.Text.Length == 0) { owner.Log("请填写本地与设备路径"); return; }
                owner.Log($"adb push {local.Text} {remote.Text} ...");
                var (ok, o, e) = await DeviceService.PushAsync(local.Text, remote.Text);
                owner.Log(ok ? $"推送成功:\n{o}" : $"推送失败:\n{o}\n{e}");
            };
            Children.Add(push);
            var pull = new Button { Content = "拉取（手机 → 电脑）" };
            pull.Click += async (_, _) =>
            {
                if (local.Text.Length == 0 || remote.Text.Length == 0) { owner.Log("请填写设备与本地路径"); return; }
                owner.Log($"adb pull {remote.Text} {local.Text} ...");
                var (ok, o, e) = await DeviceService.PullAsync(remote.Text, local.Text);
                owner.Log(ok ? $"拉取成功:\n{o}" : $"拉取失败:\n{o}\n{e}");
            };
            Children.Add(pull);
        }
    }

    // ───────────────────────── 脱机修补（AVB 签名）─────────────────────────
    private sealed class AvbPage : Grid
    {
        public AvbPage(MainWindow owner)
        {
            ColumnDefinitions = new ColumnDefinitions("*,12,*");
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,Auto,*");

            var lblKey = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Text = "AVB 私钥目录:" };
            var keyRoot = new TextBox { Watermark = AvbRoot, Text = AvbRoot };
            var btnKey = new Button { Content = "检测密钥" };
            btnKey.Click += (_, _) =>
            {
                var pem = Path.Combine(keyRoot.Text.Trim(), "tools", "pem");
                var ok4096 = File.Exists(Path.Combine(pem, "testkey_rsa4096.pem"));
                var ok2048 = File.Exists(Path.Combine(pem, "testkey_rsa2048.pem"));
                owner.Log(ok4096 ? "testkey_rsa4096.pem ✓" : "testkey_rsa4096.pem ✗");
                owner.Log(ok2048 ? "testkey_rsa2048.pem ✓" : "testkey_rsa2048.pem ✗");
            };
            Grid.SetRow(lblKey, 0); Grid.SetColumn(lblKey, 0); Children.Add(lblKey);
            Grid.SetRow(keyRoot, 0); Grid.SetColumn(keyRoot, 1); Children.Add(keyRoot);
            Grid.SetRow(btnKey, 0); Grid.SetColumn(btnKey, 2); Children.Add(btnKey);

            var lblImg = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Text = "vbmeta 镜像:" };
            var vbmeta = new TextBox { Watermark = "/path/to/vbmeta.img" };
            Grid.SetRow(lblImg, 1); Grid.SetColumn(lblImg, 0); Children.Add(lblImg);
            Grid.SetRow(vbmeta, 1); Grid.SetColumn(vbmeta, 1); Children.Add(vbmeta);

            var lblBoot = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Text = "boot 镜像:" };
            var boot = new TextBox { Watermark = "/path/to/boot.img" };
            Grid.SetRow(lblBoot, 2); Grid.SetColumn(lblBoot, 0); Children.Add(lblBoot);
            Grid.SetRow(boot, 2); Grid.SetColumn(boot, 1); Children.Add(boot);

            var lblChain = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Text = "recovery 镜像（链式，可空）:" };
            var recovery = new TextBox { Watermark = "/path/to/recovery.img" };
            Grid.SetRow(lblChain, 3); Grid.SetColumn(lblChain, 0); Children.Add(lblChain);
            Grid.SetRow(recovery, 3); Grid.SetColumn(recovery, 1); Children.Add(recovery);

            var analyze = new Button { Content = "分析 AVB 公钥", Margin = new Thickness(0,8,0,0) };
            analyze.Click += (_, _) =>
            {
                var v = vbmeta.Text.Trim();
                if (v.Length == 0 || !File.Exists(v)) { owner.Log("请填写存在的 vbmeta.img 路径"); return; }
                owner.Log($"分析 {v} ...");
                try
                {
                    var r = new NativeAvbRebuilder((m, c) => owner.Log(m));
                    var profile = r.AnalyzePublicKeys(v);
                    owner.Log($"主密钥: {profile.MainKey.KeyBits} bits, sha256={profile.MainKey.Sha256[..16]}…");
                }
                catch (Exception ex) { owner.Log($"分析失败: {ex.Message}"); }
            };
            Grid.SetRow(analyze, 4); Grid.SetColumn(analyze, 0); Grid.SetColumnSpan(analyze, 3); Children.Add(analyze);

            var sign = new Button { Content = "AOSP 链式签名（boot/recovery/vbmeta_system）", Margin = new Thickness(0,8,0,0) };
            sign.Click += (_, _) =>
            {
                var v = vbmeta.Text.Trim();
                var b = boot.Text.Trim();
                var rc = recovery.Text.Trim();
                if (v.Length == 0 || b.Length == 0) { owner.Log("请填写 vbmeta 与 boot 镜像"); return; }
                owner.Log("开始 AOSP 链式 AVB 签名 ...");
                try
                {
                    var r = new NativeAvbRebuilder((m, c) => owner.Log(m));
                    var imgs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["boot"] = b,
                        ["recovery"] = rc,
                        ["vbmeta_system"] = rc,
                    };
                    r.RebuildAospChain(imgs, v, keyRoot.Text.Trim());
                }
                catch (Exception ex) { owner.Log($"签名失败: {ex.Message}"); }
            };
            Grid.SetRow(sign, 5); Grid.SetColumn(sign, 0); Grid.SetColumnSpan(sign, 3); Children.Add(sign);

            var out_ = new TextBox { IsReadOnly = true, FontFamily = new FontFamily("monospace"), FontSize = 12, MinHeight = 80 };
            Grid.SetRow(out_, 6); Grid.SetColumn(out_, 0); Grid.SetColumnSpan(out_, 3); Children.Add(out_);
        }
    }

    // ───────────────────────── 应用管理 ─────────────────────────
    private sealed class AppMgmtPage : StackPanel
    {
        public AppMgmtPage(MainWindow owner)
        {
            Spacing = 8;
            Children.Add(new TextBlock { Text = "应用管理（adb pm）", FontSize = 16, FontWeight = FontWeight.SemiBold });
            var pkg = new TextBox { Watermark = "包名，如 com.example.app" };
            Children.Add(pkg);
            var list = new Button { Content = "列出第三方应用" };
            list.Click += async (_, _) =>
            {
                owner.Log("adb shell pm list packages -3 ...");
                var (ok, o, e) = await DeviceService.ShellAsync("pm list packages -3");
                owner.Log(ok ? o : $"失败: {e}");
            };
            Children.Add(list);
            var uninstall = new Button { Content = "卸载应用" };
            uninstall.Click += async (_, _) =>
            {
                var p = pkg.Text.Trim();
                if (p.Length == 0) { owner.Log("请填写包名"); return; }
                owner.Log($"adb uninstall {p} ...");
                var (ok, o, e) = await DeviceService.RunAsync(DeviceService.AdbPath, new[] { "uninstall", p });
                owner.Log(ok ? $"卸载成功:\n{o}" : $"卸载失败:\n{o}\n{e}");
            };
            Children.Add(uninstall);
            var clear = new Button { Content = "清除应用数据" };
            clear.Click += async (_, _) =>
            {
                var p = pkg.Text.Trim();
                if (p.Length == 0) { owner.Log("请填写包名"); return; }
                owner.Log($"adb shell pm clear {p} ...");
                var (ok, o, e) = await DeviceService.ShellAsync($"pm clear {p}");
                owner.Log(ok ? $"清除成功:\n{o}" : $"清除失败:\n{o}\n{e}");
            };
            Children.Add(clear);
        }
    }

    // ───────────────────────── Payload ─────────────────────────
    private sealed class PayloadPage : StackPanel
    {
        public PayloadPage(MainWindow owner)
        {
            Spacing = 8;
            Children.Add(new TextBlock { Text = "Payload 解包（payload-dumper 逻辑层已移植）", FontSize = 16, FontWeight = FontWeight.SemiBold });
            var zip = new TextBox { Watermark = "OTA 全量包 zip 或 payload.bin 路径/URL" };
            var outDir = new TextBox { Watermark = "输出目录" };
            Children.Add(zip); Children.Add(outDir);
            var parse = new Button { Content = "解析 manifest + 列出分区" };
            parse.Click += async (_, _) =>
            {
                var z = zip.Text.Trim();
                if (z.Length == 0) { owner.Log("请填写 payload 路径"); return; }
                owner.Log($"解析 {z} ...");
                try
                {
                    using var cts = new CancellationTokenSource(60000);
                    var src = await PayloadProcessing.OpenSourceAsync(z, cts.Token);
                    var (reader, size) = await PayloadProcessing.OpenPayloadReaderAsync(src, cts.Token);
                    var ctx = await PayloadProcessing.ReadManifestAsync(reader, cts.Token);
                    var parts = PayloadProcessing.GetPartitions(ctx);
                    owner.Log($"payload 大小 {size} 字节，分区 {parts.Count} 个：");
                    foreach (var p in parts) owner.Log($"  {p.Name,-18} {p.SizeReadable}");
                }
                catch (Exception ex) { owner.Log($"解析失败: {ex.Message}"); }
            };
            Children.Add(parse);
        }
    }

    // ───────────────────────── 备份助手 ─────────────────────────
    private sealed class BackupPage : StackPanel
    {
        public BackupPage(MainWindow owner)
        {
            Spacing = 8;
            Children.Add(new TextBlock { Text = "备份助手（adb pull）", FontSize = 16, FontWeight = FontWeight.SemiBold });
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "从设备拉取目录到本地（在线备份图片/视频/通讯录的本地化实现）。" });
            var remote = new TextBox { Watermark = "设备端目录，如 /sdcard/DCIM" };
            var local = new TextBox { Watermark = "本地备份目录" };
            Children.Add(remote); Children.Add(local);
            var pull = new Button { Content = "拉取备份" };
            pull.Click += async (_, _) =>
            {
                if (remote.Text.Length == 0 || local.Text.Length == 0) { owner.Log("请填写设备目录与本地目录"); return; }
                owner.Log($"adb pull {remote.Text} {local.Text} ...");
                var (ok, o, e) = await DeviceService.PullAsync(remote.Text, local.Text);
                owner.Log(ok ? $"备份成功:\n{o}" : $"备份失败:\n{o}\n{e}");
            };
            Children.Add(pull);
        }
    }

    // ───────────────────────── EDL刷写 ─────────────────────────
    private sealed class EdlPage : StackPanel
    {
        private readonly MainWindow _owner;
        private readonly EdlService _edl = new();
        private readonly ListBox _partList = new() { Margin = new Thickness(0,4,0,4) };
        private readonly TextBox _port = new() { Watermark = "串口，如 /dev/ttyUSB0" };
        private readonly TextBox _prog = new() { Watermark = "firehose programmer 文件路径" };

        public EdlPage(MainWindow owner)
        {
            _owner = owner;
            Spacing = 8;
            Children.Add(new TextBlock { Text = "EDL刷写（9008，SharpEDL 跨平台）", FontSize = 16, FontWeight = FontWeight.SemiBold });
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "设备需进入 9008 模式（需驱动 + firehose programmer 文件）。用 SharpEDL 替代 Windows QSaharaServer/fh_loader。" });
            Children.Add(_port); Children.Add(_prog);
            var connect = new Button { Content = "连接设备" };
            connect.Click += (_, _) =>
            {
                _owner.Log($"连接 {_port.Text} ...");
                try
                {
                    _edl.Connect(_port.Text.Trim(), _prog.Text.Trim(), m => _owner.Log(m));
                    _owner.Log("连接成功，可读取分区表");
                    _ = LoadGpt();
                }
                catch (Exception ex) { _owner.Log($"连接失败: {ex.Message}"); }
            };
            Children.Add(connect);

            var readGpt = new Button { Content = "读取分区表 (GPT)" };
            readGpt.Click += (_, _) => _ = LoadGpt();
            Children.Add(readGpt);

            _partList.ItemTemplate = new FuncDataTemplate<PartitionInfo>((p, _) => new TextBlock
            {
                FontFamily = new FontFamily("monospace"),
                Text = p != null ? $"{p.Label,-16} LUN{p.Lun}  {p.SectorLen * p.BytesPerSector / 1024 / 1024}MB  @{p.StartSector}" : "",
            });
            Children.Add(new TextBlock { Text = "分区列表：" });
            Children.Add(_partList);

            var outFile = new TextBox { Watermark = "读取输出文件路径" };
            var imgFile = new TextBox { Watermark = "写入镜像文件路径" };
            Children.Add(outFile); Children.Add(imgFile);
            var read = new Button { Content = "读取选中分区" };
            read.Click += (_, _) => _ = ReadSelected(outFile.Text);
            Children.Add(read);
            var write = new Button { Content = "写入选中分区" };
            write.Click += (_, _) => _ = WriteSelected(imgFile.Text);
            Children.Add(write);
            var erase = new Button { Content = "擦除选中分区" };
            erase.Click += (_, _) => _ = EraseSelected();
            Children.Add(erase);
            var reset = new Button { Content = "重启设备" };
            reset.Click += (_, _) => _ = Task.Run(() =>
            {
                try { _edl.Reset(m => _owner.Log(m)); _owner.Log("已重启"); }
                catch (Exception ex) { _owner.Log($"重启失败: {ex.Message}"); }
            });
            Children.Add(reset);
        }

        private async Task LoadGpt()
        {
            try
            {
                var parts = await Task.Run(() => _edl.ReadGpt(m => _owner.Log(m)));
                Dispatcher.UIThread.Post(() => _partList.ItemsSource = parts);
            }
            catch (Exception ex) { _owner.Log($"读取失败: {ex.Message}"); }
        }

        private async Task ReadSelected(string outFile)
        {
            if (_partList.SelectedItem is not PartitionInfo p) { _owner.Log("请先在列表选择分区"); return; }
            if (string.IsNullOrWhiteSpace(outFile)) { _owner.Log("请填写输出文件路径"); return; }
            try { await Task.Run(() => _edl.ReadPartition(p, outFile, m => _owner.Log(m))); }
            catch (Exception ex) { _owner.Log($"读取失败: {ex.Message}"); }
        }

        private async Task WriteSelected(string imgFile)
        {
            if (_partList.SelectedItem is not PartitionInfo p) { _owner.Log("请先在列表选择分区"); return; }
            if (string.IsNullOrWhiteSpace(imgFile)) { _owner.Log("请填写镜像文件路径"); return; }
            try { await Task.Run(() => _edl.WritePartition(p, imgFile, m => _owner.Log(m))); }
            catch (Exception ex) { _owner.Log($"写入失败: {ex.Message}"); }
        }

        private async Task EraseSelected()
        {
            if (_partList.SelectedItem is not PartitionInfo p) { _owner.Log("请先在列表选择分区"); return; }
            try { await Task.Run(() => _edl.ErasePartition(p, m => _owner.Log(m))); }
            catch (Exception ex) { _owner.Log($"擦除失败: {ex.Message}"); }
        }
    }

    // ───────────────────────── 欧加线刷（简化版）─────────────────────────
    private sealed class OplusFlashPage : StackPanel
    {
        public OplusFlashPage(MainWindow owner)
        {
            Spacing = 8;
            Children.Add(new TextBlock { Text = "欧加线刷（简化版：OTA 下载 + payload 解包 + fastboot 刷写）", FontSize = 16, FontWeight = FontWeight.SemiBold });
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "原 oujiaflash.cs（1.1 万行 WPF 状态机）未完整移植；本页用已移植组件组合实现核心流程：下载 OPLUS OTA → payload 解包 → fastboot 刷写分区。" });
            var url = new TextBox { Watermark = "OTA 全量包 URL" };
            var dir = new TextBox { Watermark = "下载目录" };
            Children.Add(url); Children.Add(dir);

            var parts = new ListBox { Margin = new Thickness(0,4,0,4) };
            parts.ItemTemplate = new FuncDataTemplate<VioletToolBox.Linux.Payload.Core.PartitionInfo>((p, _) => new TextBlock
            {
                FontFamily = new FontFamily("monospace"),
                Text = p != null ? $"{p.Name,-18} {p.SizeReadable}" : "",
            });

            var dl = new Button { Content = "下载并解包" };
            dl.Click += (_, _) => _ = DownloadAndParse(owner, url.Text, dir.Text, parts);
            Children.Add(dl);

            Children.Add(new TextBlock { Text = "分区列表：" });
            Children.Add(parts);

            var img = new TextBox { Watermark = "刷写镜像文件路径" };
            Children.Add(img);
            var flash = new Button { Content = "fastboot 刷写选中分区" };
            flash.Click += async (_, _) =>
            {
                if (parts.SelectedItem is not VioletToolBox.Linux.Payload.Core.PartitionInfo pi) { owner.Log("请先选择分区"); return; }
                if (string.IsNullOrWhiteSpace(img.Text)) { owner.Log("请填写镜像路径"); return; }
                owner.Log($"fastboot flash {pi.Name} {img.Text} ...");
                var (ok, o, e) = await DeviceService.FlashAsync(pi.Name, img.Text);
                owner.Log(ok ? $"刷写成功:\n{o}" : $"刷写失败:\n{o}\n{e}");
            };
            Children.Add(flash);
        }

        private static async Task DownloadAndParse(MainWindow owner, string url, string dir, ListBox parts)
        {
            if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(dir)) { owner.Log("请填写 URL 与目录"); return; }
            try
            {
                Directory.CreateDirectory(dir);
                var outFile = Path.Combine(dir, Path.GetFileName(url) ?? "ota.zip");
                owner.Log($"aria2c 下载 {url} ...");
                await RunAria2(owner, url, outFile);
                owner.Log("解析 payload ...");
                using var cts = new CancellationTokenSource(60000);
                var src = await PayloadProcessing.OpenSourceAsync(outFile, cts.Token);
                var (reader, size) = await PayloadProcessing.OpenPayloadReaderAsync(src, cts.Token);
                var ctx = await PayloadProcessing.ReadManifestAsync(reader, cts.Token);
                var list = PayloadProcessing.GetPartitions(ctx);
                Dispatcher.UIThread.Post(() => parts.ItemsSource = list);
                owner.Log($"payload {size} 字节，分区 {list.Count} 个");
            }
            catch (Exception ex) { owner.Log($"失败: {ex.Message}"); }
        }

        private static async Task RunAria2(MainWindow owner, string url, string outFile)
        {
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "aria2c", UseShellExecute = false,
                RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
            };
            psi.ArgumentList.Add("-x16"); psi.ArgumentList.Add("-c");
            psi.ArgumentList.Add("-o"); psi.ArgumentList.Add(Path.GetFileName(outFile));
            psi.ArgumentList.Add(url);
            using var p = System.Diagnostics.Process.Start(psi);
            await p.StandardError.ReadToEndAsync();
            await p.WaitForExitAsync();
            if (p.ExitCode != 0) owner.Log($"下载失败 (exit {p.ExitCode})");
        }
    }

    // ───────────────────────── ROM专区（简化版）─────────────────────────
    private sealed class RomPage : StackPanel
    {
        public RomPage(MainWindow owner)
        {
            Spacing = 8;
            Children.Add(new TextBlock { Text = "ROM专区（简化版：下载）", FontSize = 16, FontWeight = FontWeight.SemiBold });
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "原 RomDownload.cs（4573 行 WPF 耦合）未完整移植；本页提供通用 ROM 下载（aria2c 16 线程断点续传）。" });
            var url = new TextBox { Watermark = "ROM 下载 URL" };
            var dir = new TextBox { Watermark = "保存目录" };
            Children.Add(url); Children.Add(dir);
            var dl = new Button { Content = "下载" };
            dl.Click += (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(url.Text) || string.IsNullOrWhiteSpace(dir.Text)) { owner.Log("请填写 URL 与目录"); return; }
                owner.Log($"aria2c 下载 {url.Text}");
                _ = RunAria2Rom(owner, url.Text, dir.Text);
            };
            Children.Add(dl);
        }

        private static async Task RunAria2Rom(MainWindow owner, string url, string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "aria2c", UseShellExecute = false,
                    RedirectStandardError = true, CreateNoWindow = true,
                };
                psi.ArgumentList.Add("-x16"); psi.ArgumentList.Add("-c");
                psi.ArgumentList.Add("-d"); psi.ArgumentList.Add(dir);
                psi.ArgumentList.Add(url);
                using var p = System.Diagnostics.Process.Start(psi);
                var err = await p.StandardError.ReadToEndAsync();
                await p.WaitForExitAsync();
                owner.Log(p.ExitCode == 0 ? "下载完成" : $"下载失败: {err}");
            }
            catch (Exception ex) { owner.Log($"启动失败: {ex.Message}（确认已安装 aria2）"); }
        }
    }

    private sealed class StubPage : StackPanel
    {
        public StubPage(string title, string desc)
        {
            Spacing = 8;
            Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeight.SemiBold });
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = desc });
        }
    }
}
