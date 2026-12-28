using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using VioletToolBox.Linux.Device;

namespace VioletToolBox.Linux;

public partial class MainWindow : Window
{
    private static readonly string[] Pages =
    {
        "主页", "设备连接", "投屏", "基本刷入", "可视刷写",
        "欧加线刷", "EDL刷写", "降级助手", "模块专区", "断点续传",
        "文件传输", "脱机修补", "应用管理", "Payload", "备份助手", "ROM专区",
    };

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
            2 => new StubPage("投屏", "基于 scrcpy 的二次投屏。需安装 scrcpy：sudo pacman -S scrcpy。移植版将提供虚拟按键与参数调节。"),
            3 => new FlashPage(this),
            4 => new StubPage("可视刷写", "ADB/Fastboot 分区表可视化读写擦。逻辑层（EdlVersionInfo/LpMetadata）已移植，UI 待完善。"),
            5 => new StubPage("欧加线刷", "OPLUS 全量包/售后包线刷。依赖 oujiaflash 逻辑层（待抽离）。"),
            6 => new StubPage("EDL刷写", "9008 Sahara/Firehose。需 Linux 版 qdl/bkerler edl 替代 Windows 的 QSaharaServer/fh_loader。"),
            7 => new StubPage("降级助手", "OPPO/一加 OTA 降级。逻辑层 DowngradeTool 已移植。"),
            8 => new StubPage("模块专区", "批量安装 Root 模块、自动识别 Root 管理器。"),
            9 => new StubPage("断点续传", "aria2c 多线程断点续传。需 aria2c：sudo pacman -S aria2。"),
            10 => new TransferPage(this),
            11 => new StubPage("脱机修补", "不依赖 Root 修补 boot/init_boot。AVB 签名器（NativeAvbRebuilder）已完整移植。"),
            12 => new StubPage("应用管理", "读取/冻结/提取 APK。"),
            13 => new PayloadPage(this),
            14 => new StubPage("备份助手", "在线备份图片/视频/通讯录。"),
            15 => new StubPage("ROM专区", "下载各品牌 OTA/线刷包。RomDownload 逻辑层待抽离。"),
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

    private sealed class FlashPage : Grid
    {
        public FlashPage(MainWindow owner)
        {
            ColumnDefinitions = new ColumnDefinitions("*");
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*");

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

            var out_ = new TextBox { IsReadOnly = true, FontFamily = new FontFamily("monospace"), FontSize = 12, MinHeight = 80 };
            Children.Add(out_);
        }
    }

    private sealed class TransferPage : StackPanel
    {
        public TransferPage(MainWindow owner)
        {
            Spacing = 8;
            var local = new TextBox { Watermark = "本地文件路径" };
            var remote = new TextBox { Watermark = "设备端路径 /sdcard/xxx" };
            Children.Add(new TextBlock { Text = "adb push（电脑 → 手机）" });
            Children.Add(local); Children.Add(remote);
            var push = new Button { Content = "推送" };
            push.Click += async (_, _) =>
            {
                if (local.Text.Length == 0 || remote.Text.Length == 0) { owner.Log("请填写本地与设备路径"); return; }
                owner.Log($"adb push {local.Text} {remote.Text} ...");
                var (ok, o, e) = await DeviceService.PushAsync(local.Text, remote.Text);
                owner.Log(ok ? $"推送成功:\n{o}" : $"推送失败:\n{o}\n{e}");
            };
            Children.Add(push);
        }
    }

    private sealed class PayloadPage : StackPanel
    {
        public PayloadPage(MainWindow owner)
        {
            Spacing = 8;
            Children.Add(new TextBlock { Text = "Payload 解包（payload-dumper 逻辑层已移植）" });
            var zip = new TextBox { Watermark = "OTA 全量包 zip 路径" };
            Children.Add(zip);
            var btn = new Button { Content = "解析 manifest" };
            btn.Click += (_, _) => owner.Log("Payload 解析接口待接入 Core.Payload（PayloadProcessing 已编译通过）");
            Children.Add(btn);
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
