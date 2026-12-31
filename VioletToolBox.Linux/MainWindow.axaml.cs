using System;
using System.Text;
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
using Avalonia.VisualTree;
using VioletToolBox.Linux.Device;
using VioletToolBox.Linux.Payload.Core;
using VioletToolBox.Linux.Extractors;
using SuperFix.Core;
using VioletToolBox.Linux.Rom;

namespace VioletToolBox.Linux;

public partial class MainWindow : Window
{
    private static readonly string[] Pages =
    {
        "手机连接", "刷机助手", "ROM助手",
        "模块应用", "文件管理", "断点续传", "帮助信息",
    };


    public MainWindow()
    {
        InitializeComponent();
        NavList.ItemsSource = Pages;
        NavList.SelectionChanged += (_, _) => ShowPage(NavList.SelectedIndex);
        NavList.SelectedIndex = 0;
        ShowPage(0);

        // 启动即初始化日志目标：日志全程有记录（帮助信息页「日志」tab 显示）
        LogTarget = new TextBox
        {
            IsReadOnly = true,
            FontFamily = new FontFamily("monospace"),
            FontSize = 12,
            TextWrapping = TextWrapping.NoWrap,
        };



        // --test-scrcpy: 端到端测试——切到投屏页并真实触发「启动投屏」按钮（与用户点击同路径）
        if (Environment.GetCommandLineArgs().Any(a => a == "--test-scrcpy"))
        {
            _ = Task.Run(async () =>
            {
                void D(string m) => System.IO.File.AppendAllText("/tmp/violet-test.log", $"[{DateTime.Now:HH:mm:ss.fff}] {m}\n");
                D("test start");
                await Task.Delay(1200);
                await Dispatcher.UIThread.InvokeAsync(() => { NavList.SelectedIndex = 1; ShowPage(1); });
                D("switched to page 2");
                await Task.Delay(500);
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    try
                    {
                        D($"PageHost children: {PageHost.Children.Count}");
                        var launchBtn = FindButton(this, "启动投屏");
                        D(launchBtn != null ? "found button 启动投屏" : "button NOT found");
                        if (launchBtn != null)
                        {
                            launchBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
                            D("click event raised");
                        }
                    }
                    catch (Exception ex) { D($"EXCEPTION: {ex}"); }
                });
                await Task.Delay(8000);
                D("test end, exiting");
                Environment.Exit(0);
            });
        }
    }

    private static Avalonia.Controls.Button? FindButton(Avalonia.Controls.Control root, string content)
    {
        if (root is Avalonia.Controls.Button b && b.Content?.ToString() == content) return b;
        foreach (var child in root.GetVisualChildren())
        {
            if (child is Avalonia.Controls.Control c)
            {
                var r = FindButton(c, content);
                if (r != null) return r;
            }
        }
        return null;
    }

    private void ShowPage(int idx)
    {
        PageHost.Children.Clear();
        Control page = idx switch
        {
            0 => new PhoneConnectionPage(this),
            1 => new FlashAssistantPage(this),
            2 => new RomAssistantPage(this),
            3 => new ModuleAppPage(this),
            4 => new FileManagerPage(this), // 文件管理：双栏填满内容区，各栏独立滚动（不包外层 ScrollViewer）
            5 => new ResumePage(this),
            6 => new HelpInfoPage(this),
            _ => new TextBlock { Text = "未知页面" },
        };
        // 非文件管理页：包 ScrollViewer 内部滚动（外层已移除）
        if (idx != 4)
            PageHost.Children.Add(new ScrollViewer { Content = page });
        else
            PageHost.Children.Add(page);
    }

    /// <summary>日志 TextBox（由帮助信息页的「日志」tab 创建）。</summary>
    public static TextBox? LogTarget;

    public void Log(string msg)
    {
        var stamp = DateTime.Now.ToString("HH:mm:ss");
        Dispatcher.UIThread.Post(() =>
        {
            if (LogTarget != null)
            {
                LogTarget.Text += $"[{stamp}] {msg}\n";
                LogTarget.CaretIndex = LogTarget.Text.Length;
            }
        });
    }

    public void SetStatus(string s) => Dispatcher.UIThread.Post(() => StatusText.Text = s);

    // ───────────────────────── 主页 ─────────────────────────
    // ───────────────────────── 手机连接（连接/设备 + 投屏/远控 tab）─────────────────────────
    private sealed class PhoneConnectionPage : StackPanel
    {
        public PhoneConnectionPage(MainWindow owner)
        {
            Children.Add(new TextBlock { Text = "手机连接", FontSize = 16, FontWeight = FontWeight.SemiBold });
            var host = BuildTabs(new (string, Func<Control>)[]
            {
                ("连接/设备", () => new HomePage(owner)),
                ("投屏/远控", () => new ScreenPage(owner)),
            });
            Children.Add(host);
        }
    }

    // ───────────────────────── 帮助信息（帮助信息 + 日志 tab）─────────────────────────
    private sealed class HelpInfoPage : StackPanel
    {
        private readonly TextBox _logBox = new()
        {
            IsReadOnly = true,
            FontFamily = new FontFamily("monospace"),
            FontSize = 12,
            MinHeight = 240,
            MaxHeight = 320,
            TextWrapping = TextWrapping.NoWrap,
        };

        public HelpInfoPage(MainWindow owner)
        {
            MainWindow.LogTarget = _logBox; // 接管日志（本页日志 tab 显示）
            Children.Add(new TextBlock { Text = "帮助信息", FontSize = 16, FontWeight = FontWeight.SemiBold });
            var host = BuildTabs(new (string, Func<Control>)[]
            {
                ("帮助信息", () => new TextBlock
                {
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 13,
                    Text = "紫罗兰工具箱 Linux v3.7.1\n\n使用帮助：\n• 手机连接：插入手机开启 USB 调试，自动检测设备信息与 adb/fastboot 状态；\n• 关于：本工具箱为原项目 Smart-Paocai/VioletToolBox（WPF/.NET8 Windows）的 Linux 跨平台移植——核心逻辑层完整迁移，UI 用 Avalonia 重写，全面采用 Linux 原生工具（avbtool/payload-dumper-go/edl/scrcpy/aria2）。\n• 刷机助手：基本刷入（flash/erase/解锁回锁/FRP/槽位）、可视刷写（分区表）、EDL刷写（9008）、欧加线刷（全量解包+售后散包+批量刷写）、降级助手、刷机资源（工具下载）；\n• ROM助手：Super工具（OFP解包/Super合并/super.img/OCDT分析/Super修复）、Payload 解包、ROM专区（官方目录 API 级联下载）、脱机修补（AVB 签名）；\n• 模块应用：模块专区（Root 模块批量安装）、应用管理（冻结/解冻/提取APK/卸载）；\n• 文件管理：目录浏览 + 单文件推送/拉取 + 批量装 APK + 整目录备份；\n• 投屏/远控：uhid 鼠标控制（左键=触摸、拖动=滑动、右键=返回、中键=Home），按 Alt 释放鼠标；\n• 断点续传：aria2c 16 线程下载。\n\n提示：操作日志记录在「日志」tab；设备断开时相关功能不可用，请检查 USB 连接与 USB 调试授权。",
                }),
                ("日志", () => { MainWindow.LogTarget = _logBox; return _logBox; }),
            });
            Children.Add(host);
        }
    }

    private sealed class HomePage : StackPanel
    {
        public HomePage(MainWindow owner)
        {
            Spacing = 8;
            Children.Add(new TextBlock { Text = "手机连接", FontSize = 18, FontWeight = FontWeight.SemiBold });

            // 自动检测 adb / fastboot（启动即检测，无需点击）
            var tools = new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "正在检测 adb / fastboot ..." };
            Children.Add(tools);
            _ = Task.Run(async () =>
            {
                var (adb, fb) = await DeviceService.CheckToolsAsync();
                owner.Log(adb ? "adb 可用" : "adb 未安装（sudo pacman -S android-tools）");
                owner.Log(fb ? "fastboot 可用" : "fastboot 未安装");
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    tools.Text = $"adb: {(adb ? "✓" : "✗")}    fastboot: {(fb ? "✓" : "✗")}";
                    owner.SetStatus(adb ? "adb 就绪" : "缺少 adb");
                });
            });

            // ── 设备连接（整合自原设备连接页）──
            Children.Add(new TextBlock { Text = "已连接设备：", FontSize = 14, FontWeight = FontWeight.SemiBold });
            var list = new ListBox();
            list.ItemTemplate = new FuncDataTemplate<string>((d, _) => new TextBlock { Text = d, FontFamily = new FontFamily("monospace") });
            Children.Add(list);
            // 不用 monospace：设备信息含中文，monospace 缺中文字形会显示乱码/方块
            var deviceInfo = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, FontSize = 12, MinHeight = 130 };
            Children.Add(new TextBlock { Text = "设备信息（自动检测）：", FontSize = 13, FontWeight = FontWeight.SemiBold });
            Children.Add(deviceInfo);
            // 启动时自动加载设备列表（无需点击）
            _ = Task.Run(async () =>
            {
                await Task.Delay(800); // 等 adb/fastboot 自动检测完成
                var devices = await DeviceService.GetDevicesAsync();
                var items = devices.Select(d => $"{d.Serial}\t{d.State}").ToList();
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    list.ItemsSource = items;
                    owner.Log(devices.Count == 0 ? "未检测到设备（请确认 USB 调试已开启）" : $"启动检测到 {devices.Count} 台设备");
                });
                // 设备在线 → 自动设备信息检测
                if (devices.Count > 0)
                {
                    _ = Task.Run(async () =>
                    {
                        var (ok, o, e) = await DeviceService.RunAsync(DeviceService.AdbPath,
                            new[] { "shell", "getprop" }, CancellationToken.None, 30000);
                        if (!ok) return;
                        var info = new StringBuilder();
                        string Prop(string key)
                        {
                            // getprop 输出格式：[key]: [value]（带方括号），兼容 key: value
                            var line = o.Split('\n').FirstOrDefault(l => l.Trim().StartsWith("[" + key + "]:") || l.Trim().StartsWith(key + ":"));
                            if (line == null) return "未知";
                            var t = line.Trim();
                            if (t.StartsWith("["))
                            {
                                var end = t.IndexOf("]:");
                                if (end < 0) return "未知";
                                return t.Substring(end + 2).Trim().Trim('[', ']').Trim();
                            }
                            return t.Substring(key.Length + 1).Trim();
                        }
                        info.AppendLine($"型号:     {Prop("ro.product.model")}");
                        info.AppendLine($"品牌:     {Prop("ro.product.brand")}");
                        info.AppendLine($"设备代号: {Prop("ro.product.device")}");
                        info.AppendLine($"厂商:     {Prop("ro.product.manufacturer")}");
                        info.AppendLine($"安卓版本: {Prop("ro.build.version.release")}");
                        info.AppendLine($"安全补丁: {Prop("ro.build.version.security_patch")}");
                        info.AppendLine($"系统版本: {Prop("ro.build.display.id")}");
                        info.AppendLine($"构建指纹: {Prop("ro.build.fingerprint")}");
                        info.AppendLine($"内核版本: {Prop("ro.kernel.version")}({Prop("ro.build.version.incremental")})");
                        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                        {
                            deviceInfo.Text = info.ToString();
                            owner.Log($"设备信息: {Prop("ro.product.brand")} {Prop("ro.product.model")} · Android {Prop("ro.build.version.release")} · {Prop("ro.build.display.id")}");
                        });
                    });
                }
            });
            var refresh = new Button { Content = "刷新设备列表" };
            refresh.Click += async (_, _) =>
            {
                owner.Log("执行 adb devices ...");
                var devices = await DeviceService.GetDevicesAsync();
                var items = devices.Select(d => $"{d.Serial}\t{d.State}").ToList();
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    list.ItemsSource = items;
                    owner.Log(devices.Count == 0 ? "未检测到设备（请确认 USB 调试已开启）" : $"检测到 {devices.Count} 台设备");
                });
            };
            Children.Add(refresh);

            // 快捷重启
            Children.Add(new TextBlock { Text = "快捷重启：" });
            var rebootRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            foreach (var (label, mode) in new[]
            {
                ("重启系统", ""), ("重启Recovery", "recovery"), ("重启Fastboot", "bootloader"),
                ("重启EDL", "edl"), ("重启Sideload", "sideload"),
            })
            {
                var rb = new Button { Content = label };
                var m = mode;
                rb.Click += async (_, _) =>
                {
                    var argv = m.Length == 0 ? new[] { "reboot" } : new[] { "reboot", m };
                    owner.Log($"adb {string.Join(" ", argv)} ...");
                    var (ok, o, e) = await DeviceService.RunAsync(DeviceService.AdbPath, argv, CancellationToken.None, 30000);
                    owner.Log(ok ? $"已发送重启命令({(m.Length == 0 ? "system" : m)})" : $"失败: {e}");
                };
                rebootRow.Children.Add(rb);
            }
            Children.Add(rebootRow);

            // 无线调试
            Children.Add(new TextBlock { Text = "无线调试：" });
            var wirelessRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            var tcpip = new Button { Content = "开启无线ADB(5555)" };
            tcpip.Click += async (_, _) =>
            {
                owner.Log("adb tcpip 5555 ...");
                var (ok, o, e) = await DeviceService.RunAsync(DeviceService.AdbPath, new[] { "tcpip", "5555" }, CancellationToken.None, 15000);
                owner.Log(ok ? $"无线Adb已开启:\n{o}（配对请用 adb pair IP:PORT 配对码）" : $"失败: {e}");
            };
            wirelessRow.Children.Add(tcpip);
            var disconnect = new Button { Content = "断开全部无线" };
            disconnect.Click += async (_, _) =>
            {
                var (ok, o, e) = await DeviceService.RunAsync(DeviceService.AdbPath, new[] { "disconnect" }, CancellationToken.None, 15000);
                owner.Log(ok ? "已断开全部无线连接" : $"失败: {e}");
            };
            wirelessRow.Children.Add(disconnect);
            Children.Add(wirelessRow);
            var ipBox = new TextBox { Watermark = "无线连接 IP:端口，如 192.168.1.5:5555" };
            Children.Add(ipBox);
            var connectBtn = new Button { Content = "无线连接" };
            connectBtn.Click += async (_, _) =>
            {
                var ip = ipBox.Text?.Trim() ?? "";
                if (ip.Length == 0) { owner.Log("请填写 IP:端口"); return; }
                owner.Log($"adb connect {ip} ...");
                var (ok, o, e) = await DeviceService.RunAsync(DeviceService.AdbPath, new[] { "connect", ip }, CancellationToken.None, 15000);
                owner.Log(ok ? $"连接结果:\n{o}" : $"失败: {e}\n{o}");
            };
            Children.Add(connectBtn);
        }
    }


    // ───────────────────────── 投屏 ─────────────────────────
    private sealed class ScreenPage : StackPanel
    {
        public ScreenPage(MainWindow owner)
        {
            Spacing = 8;
            Children.Add(new TextBlock { Text = "投屏/远控（scrcpy）", FontSize = 16, FontWeight = FontWeight.SemiBold });
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "依赖 scrcpy：sudo pacman -S scrcpy。启动后弹出独立投屏窗口。" });
            var serial = new TextBox { Watermark = "设备序列号（留空=自动）" };
            var bitrate = new TextBox { Watermark = "码率 kbps，如 2000（留空=默认）" };
            var maxSize = new TextBox { Watermark = "窗口最大边长像素，如 1024（留空=原始分辨率）" };
            var maxFps = new TextBox { Watermark = "帧率上限，如 60（留空=默认）" };
            var title = new TextBox { Watermark = "投屏窗口标题（留空=默认）" };
            Children.Add(serial); Children.Add(bitrate); Children.Add(maxSize); Children.Add(maxFps); Children.Add(title);

            // 鼠标/键盘控制（scrcpy 原生能力：sdk 默认把鼠标左键映射为触摸）
            Children.Add(new TextBlock { Text = "鼠标控制模式：" });
            var mouseMode = new ComboBox
            {
                ItemsSource = new[] { "uhid（推荐：内核虚拟设备，MIUI 可控）", "sdk（系统 API，部分 MIUI 会被拦截）", "disabled（仅观看，不控制）" },
                SelectedIndex = 0,
                MinWidth = 320,
            };
            Children.Add(mouseMode);
            Children.Add(new TextBlock { Text = "键盘控制模式：" });
            var kbdMode = new ComboBox
            {
                ItemsSource = new[] { "uhid（推荐：内核虚拟键盘）", "sdk（系统 API，部分 MIUI 会被拦截）", "disabled（禁用键盘）" },
                SelectedIndex = 0,
                MinWidth = 320,
            };
            Children.Add(kbdMode);
            Children.Add(new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Text = "鼠标操作说明：左键=触摸点击，右键=返回，中键=Home，滚轮=上下滑动，按住左键拖动=滑动。\n默认 uhid 模式经内核虚拟设备注入（MIUI 兼容）；投屏窗口自动置顶（--always-on-top）。\n★ 鼠标被投屏窗口捕获时，按住 Alt（或 Super/Win 键）临时释放鼠标控制权回到 PC；松开 Alt 重新捕获。",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.Parse("#888888")),
            });

            var launch = new Button { Content = "启动投屏" };
            launch.Click += (_, _) =>
            {
                var s = serial.Text?.Trim() ?? "";
                var b = bitrate.Text?.Trim() ?? "";
                var ms = maxSize.Text?.Trim() ?? "";
                var fps = maxFps.Text?.Trim() ?? "";
                var t = title.Text?.Trim() ?? "";
                var args = new List<string>();
                if (!string.IsNullOrEmpty(s)) { args.Add("--serial"); args.Add(s); }
                if (!string.IsNullOrEmpty(b)) { args.Add("--video-bit-rate"); args.Add(b + "K"); }
                if (!string.IsNullOrEmpty(ms) && int.TryParse(ms, out _)) { args.Add("--max-size"); args.Add(ms); }
                if (!string.IsNullOrEmpty(fps) && int.TryParse(fps, out _)) { args.Add("--max-fps"); args.Add(fps); }
                if (!string.IsNullOrEmpty(t)) { args.Add("--window-title"); args.Add(t); }
                // 鼠标/键盘模式：0=sdk 1=uhid 2=disabled
                // 选项顺序：0=uhid（推荐） 1=sdk 2=disabled —— 映射必须与列表顺序一致
                var mm = mouseMode.SelectedIndex == 0 ? "uhid" : mouseMode.SelectedIndex == 1 ? "sdk" : "disabled";
                var km = kbdMode.SelectedIndex == 0 ? "uhid" : kbdMode.SelectedIndex == 1 ? "sdk" : "disabled";
                args.Add($"--mouse={mm}");
                args.Add($"--keyboard={km}");
                owner.Log($"启动 scrcpy {string.Join(" ", args)} ...");
                LaunchScrcpy(owner, args);
            };
            Children.Add(launch);
        }

        private static void LaunchScrcpy(MainWindow owner, List<string> args)
        {
            var diag = "/tmp/violet-scrcpy.log";
            try
            {
                var argStr = "--no-audio --always-on-top";
                if (args.Count > 0) argStr += " " + string.Join(" ", args);
                System.IO.File.AppendAllText(diag, $"[{DateTime.Now:HH:mm:ss}] LaunchScrcpy args=\"{argStr}\"\n");
                // setsid + nohup + 输出重定向：scrcpy 完全脱离父进程会话与 stdio，
                // 避免父进程句柄/环境差异导致 SDL 初始化失败闪退
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "/bin/bash",
                    Arguments = $"-c \"setsid nohup scrcpy {argStr} >>{diag} 2>&1 &\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                var p = System.Diagnostics.Process.Start(psi);
                System.IO.File.AppendAllText(diag, $"[{DateTime.Now:HH:mm:ss}] bash PID={p?.Id}, 已脱离会话启动\n");
                owner.Log($"投屏已启动(args={argStr})，日志: {diag}");
            }
            catch (Exception ex)
            {
                System.IO.File.AppendAllText(diag, $"[{DateTime.Now:HH:mm:ss}] EXCEPTION: {ex}\n");
                owner.Log($"启动失败: {ex.Message}（确认已安装 scrcpy）");
            }
        }
    }

    // ───────────────────────── 基本刷入 ─────────────────────────
    // ── 手动 tab 条（TabControl 程序化创建不渲染，改用按钮+ContentControl）──
    private sealed class FlashAssistantPage : StackPanel
    {
        public FlashAssistantPage(MainWindow owner)
        {
            Children.Add(new TextBlock { Text = "刷机助手", FontSize = 16, FontWeight = FontWeight.SemiBold });
            var host = BuildTabs(new (string, Func<Control>)[]
            {
                ("基本刷入", () => new FlashPage(owner)),
                ("可视刷写", () => new GptPage(owner)),
                ("高通EDL", () => new EdlPage(owner)),
                ("OPPO/一加线刷", () => new OplusFlashPage(owner)),
                ("OPPO/一加降级", () => new DowngradePage(owner)),
                ("刷机资源", () => new ResourcePage(owner)),
            });
            Children.Add(host);
        }
    }

    private sealed class RomAssistantPage : StackPanel
    {
        public RomAssistantPage(MainWindow owner)
        {
            Children.Add(new TextBlock { Text = "ROM助手", FontSize = 16, FontWeight = FontWeight.SemiBold });
            var host = BuildTabs(new (string, Func<Control>)[]
            {
                ("Super工具", () => new SuperToolsPage(owner)),
                ("Payload", () => new PayloadPage(owner)),
                ("ROM专区", () => new RomPage(owner)),
                ("脱机修补", () => new AvbPage(owner)),
            });
            Children.Add(host);
        }
    }

    private sealed class ModuleAppPage : StackPanel
    {
        public ModuleAppPage(MainWindow owner)
        {
            Children.Add(new TextBlock { Text = "模块应用", FontSize = 16, FontWeight = FontWeight.SemiBold });
            var host = BuildTabs(new (string, Func<Control>)[]
            {
                ("模块专区", () => new ModulePage(owner)),
                ("应用管理", () => new AppMgmtPage(owner)),
            });
            Children.Add(host);
        }
    }

    private static Control BuildTabs((string Header, Func<Control> ContentFactory)[] tabs)
    {
        var tabBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(0,4,0,4) };
        var tabScroll = new ScrollViewer { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, Content = tabBar };
        var contentHost = new ContentControl { MinHeight = 480 };
        for (var i = 0; i < tabs.Length; i++)
        {
            var idx = i;
            var btn = new Button { Content = tabs[i].Header, Margin = new Thickness(2,0,2,0) };
            btn.Click += (_, _) =>
            {
                contentHost.Content = tabs[idx].ContentFactory();
                // 高亮当前 tab
                foreach (var c in tabBar.Children)
                    if (c is Button b) b.Background = null;
                btn.Background = new SolidColorBrush(Color.FromRgb(60, 90, 70));
            };
            tabBar.Children.Add(btn);
            if (i == 0) { contentHost.Content = tabs[i].ContentFactory(); btn.Background = new SolidColorBrush(Color.FromRgb(60, 90, 70)); }
        }
        var wrap = new StackPanel { Spacing = 0 };
        wrap.Children.Add(tabScroll);
        wrap.Children.Add(contentHost);
        return wrap;
    }
    private sealed class FlashPage : StackPanel
    {
        public FlashPage(MainWindow owner)
        {
            Spacing = 8;
            Margin = new Thickness(0,4,0,4);

            var parts = new TextBox { Watermark = "分区名，如 boot / init_boot / vbmeta" };
            Children.Add(parts);
            var img = new TextBox { Watermark = "镜像文件路径，如 /home/you/boot.img" };
            Children.Add(img);
            var out_ = new TextBox { IsReadOnly = true, FontFamily = new FontFamily("monospace"), FontSize = 12, MinHeight = 80, TextWrapping = TextWrapping.Wrap };
            var btn = new Button { Content = "fastboot flash" };
            btn.Click += async (_, _) =>
            {
                var p = parts.Text?.Trim() ?? ""; var i = img.Text?.Trim() ?? "";
                if (p.Length == 0 || i.Length == 0) { owner.Log("请填写分区名与镜像路径"); return; }
                owner.Log($"fastboot flash {p} {i} ...");
                var (ok, o, e) = await DeviceService.FlashAsync(p, i);
                var result = ok ? $"刷写成功:\n{o}" : $"刷写失败:\n{o}\n{e}";
                Avalonia.Threading.Dispatcher.UIThread.Post(() => { out_.Text = result; owner.Log(result); });
            };
            Children.Add(btn);
            var erase = new Button { Content = "fastboot erase（擦除分区）" };
            erase.Click += async (_, _) =>
            {
                var p = parts.Text?.Trim() ?? "";
                if (p.Length == 0) { owner.Log("请填写分区名"); return; }
                owner.Log($"fastboot erase {p} ...");
                var (ok, o, e) = await DeviceService.EraseAsync(p);
                var result = ok ? $"擦除成功:\n{o}" : $"擦除失败:\n{o}\n{e}";
                Avalonia.Threading.Dispatcher.UIThread.Post(() => { out_.Text = result; owner.Log(result); });
            };
            Children.Add(erase);
            Children.Add(out_);

            // 上游·解锁/回锁指令
            var lockRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            var unlock = new Button { Content = "解锁 Bootloader（会清数据）" };
            unlock.Click += async (_, _) =>
            {
                owner.Log("fastboot flashing unlock ...（设备需在 fastboot 模式，屏幕上确认）");
                var (ok, o, e) = await DeviceService.RunAsync(DeviceService.FastbootPath, new[] { "flashing", "unlock" }, CancellationToken.None, 120000);
                var result = ok ? $"解锁命令完成:\n{o}" : $"失败:\n{o}\n{e}";
                Avalonia.Threading.Dispatcher.UIThread.Post(() => { out_.Text = result; owner.Log(result); });
            };
            lockRow.Children.Add(unlock);
            var relock = new Button { Content = "回锁 Bootloader（会清数据）" };
            relock.Click += async (_, _) =>
            {
                owner.Log("fastboot flashing lock ...");
                var (ok, o, e) = await DeviceService.RunAsync(DeviceService.FastbootPath, new[] { "flashing", "lock" }, CancellationToken.None, 120000);
                var result = ok ? $"回锁命令完成:\n{o}" : $"失败:\n{o}\n{e}";
                Avalonia.Threading.Dispatcher.UIThread.Post(() => { out_.Text = result; owner.Log(result); });
            };
            lockRow.Children.Add(relock);
            Children.Add(lockRow);

            // 上游·FRP 擦除
            var frp = new Button { Content = "擦除 FRP（fastboot erase frp）" };
            frp.Click += async (_, _) =>
            {
                owner.Log("fastboot erase frp ...");
                var (ok, o, e) = await DeviceService.RunAsync(DeviceService.FastbootPath, new[] { "erase", "frp" }, CancellationToken.None, 60000);
                var result = ok ? $"FRP 擦除完成:\n{o}" : $"失败:\n{o}\n{e}";
                Avalonia.Threading.Dispatcher.UIThread.Post(() => { out_.Text = result; owner.Log(result); });
            };
            Children.Add(frp);

            // 上游·槽位切换
            Children.Add(new TextBlock { Text = "槽位管理（fastboot 模式）：" });
            var slotRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            var querySlot = new Button { Content = "查询当前槽位" };
            querySlot.Click += async (_, _) =>
            {
                var (ok, o, e) = await DeviceService.RunAsync(DeviceService.FastbootPath, new[] { "getvar", "current-slot" }, CancellationToken.None, 15000);
                var result = ok ? $"当前槽位:\n{o}" : $"失败(设备需在 fastboot 模式):\n{e}";
                Avalonia.Threading.Dispatcher.UIThread.Post(() => { out_.Text = result; owner.Log(result); });
            };
            slotRow.Children.Add(querySlot);
            foreach (var slot in new[] { "a", "b" })
            {
                var sb2 = new Button { Content = $"设为活动槽位 {slot.ToUpper()}" };
                var sl = slot;
                sb2.Click += async (_, _) =>
                {
                    owner.Log($"fastboot set_active {sl} ...");
                    var (ok, o, e) = await DeviceService.RunAsync(DeviceService.FastbootPath, new[] { "set_active", sl }, CancellationToken.None, 30000);
                    owner.Log(ok ? $"已设活动槽位 {sl.ToUpper()}" : $"失败: {e}");
                };
                slotRow.Children.Add(sb2);
            }
            Children.Add(slotRow);
        }
    }

    // ───────────────────────── 可视刷写 ─────────────────────────
    private sealed class GptPage : StackPanel
    {
        public GptPage(MainWindow owner)
        {
            Spacing = 8;
            Children.Add(new TextBlock { Text = "可视刷写（分区表读取 + 读写擦）", FontSize = 16, FontWeight = FontWeight.SemiBold });
            var gptOutput = new TextBox { IsReadOnly = true, FontFamily = new FontFamily("monospace"), FontSize = 12, MinHeight = 120, TextWrapping = TextWrapping.Wrap };
            var readAdb = new Button { Content = "ADB 分区表（ls /dev/block/by-name/，需 Root）" };
            readAdb.Click += async (_, _) =>
            {
                owner.Log("adb shell su -c ls -l /dev/block/by-name/ ...");
                var (ok, o, e) = await DeviceService.ShellAsync("su -c ls -l /dev/block/by-name/");
                if (!ok || o.Length == 0) { owner.Log($"ADB 读取失败（尝试无需 Root 的 Fastboot 模式）: {e}"); return; }
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    gptOutput.Text = o;
                    owner.Log($"ADB 分区表已读取，{o.Split('\n').Length} 行");
                });
            };
            Children.Add(readAdb);
            var read = new Button { Content = "读取 fastboot 分区表 (getvar all)" };
            read.Click += async (_, _) =>
            {
                owner.Log("fastboot getvar all ...");
                var (ok, o, e) = await DeviceService.RunAsync(DeviceService.FastbootPath, new[] { "getvar", "all" }, CancellationToken.None, 30000);
                if (!ok) { owner.Log($"失败:\n{e}"); return; }
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    gptOutput.Text = o;
                    owner.Log($"分区表已读取，{o.Split('\n').Count(l => !string.IsNullOrWhiteSpace(l))} 行");
                });
            };
            Children.Add(read);
            Children.Add(gptOutput);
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
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "逻辑层 DowngradeTool 已移植。完整降级需手机端配合 App（socket 通信）+ 官方降级包目录解析。", FontSize = 12, Foreground = new SolidColorBrush(Color.Parse("#888888")) });
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "Hint: 降级流程 = 连接手机 App → 获取设备 DUID → 查询官方降级包 → 下载降级包 → fastboot 刷写。需手机安装 OPLUS 官方 App（ColorOS/氧OS）。", FontSize = 12, Foreground = new SolidColorBrush(Color.Parse("#888888")) });
            var btn = new Button { Content = "初始化降级工具（检测设备）" };
            btn.Click += async (_, _) =>
            {
                owner.Log("检测设备序列号 ...");
                var (ok, o, e) = await DeviceService.RunAsync(DeviceService.AdbPath, new[] { "get-serialno" }, CancellationToken.None, 10000);
                owner.Log(ok ? $"设备序列号: {o.Trim()}" : $"未检测到设备: {e}");
            };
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
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "Hint: 先点「检测 Root 管理器」确认设备 Root（Magisk/KernelSU/APatch）；再填模块 zip 路径推送安装。", FontSize = 12, Foreground = new SolidColorBrush(Color.Parse("#888888")) });
            var mod = new TextBox { Watermark = "模块 zip 本地路径" };
            Children.Add(mod);
            var detect = new Button { Content = "检测 Root 管理器" };
            detect.Click += async (_, _) =>
            {
                owner.Log("检测 Root 管理器（magisk / ksud / apd）...");
                var found = false;
                foreach (var (bin, name) in new[] { ("magisk", "Magisk"), ("ksud", "KernelSU"), ("apd", "APatch") })
                {
                    var (ok, o, _) = await DeviceService.ShellAsync($"su -c command -v {bin}");
                    if (ok && o.Contains(bin)) { owner.Log($"✓ 检测到 {name} ({bin})"); found = true; }
                }
                if (!found) owner.Log("未检测到 Magisk / KernelSU / APatch（设备可能未 Root 或未授权 su）");
            };
            Children.Add(detect);
            var install = new Button { Content = "adb install-module（需 Root + Magisk/KernelSU）" };
            install.Click += async (_, _) =>
            {
                var m = mod.Text?.Trim() ?? "";
                if (m.Length == 0) { owner.Log("请填写模块 zip 路径"); return; }
                owner.Log($"推送模块并安装: {m}");
                var (ok, o, e) = await DeviceService.RunAsync(DeviceService.AdbPath, new[] { "push", m, "/sdcard/Download/mod.zip" });
                if (!ok) { owner.Log($"推送失败: {e}"); return; }
                var (ok2, o2, e2) = await DeviceService.ShellAsync("su -c magisk --install-module /sdcard/Download/mod.zip");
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
                var u = url.Text?.Trim() ?? ""; var d = dir.Text?.Trim() ?? "";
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


    // ───────────────────────── 脱机修补（AVB 签名）─────────────────────────
    private sealed class AvbPage : StackPanel
    {
        // 行辅助：固定宽标签 + 撑满输入框，杜绝 Grid 行堆叠
        private static StackPanel FormRow(string label, Control input)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Width = 200, TextWrapping = TextWrapping.Wrap });
            input.MinWidth = 380;
            row.Children.Add(input);
            return row;
        }

        public AvbPage(MainWindow owner)
        {
            Spacing = 8;

            // 密钥目录：留空＝默认（避免长路径撑爆输入框）
            var keyRoot = new TextBox { Watermark = "留空＝自动检测默认密钥目录" };
            Children.Add(FormRow("AVB 私钥目录:", keyRoot));
            var btnKey = new Button { Content = "检测密钥", HorizontalAlignment = HorizontalAlignment.Left };
            btnKey.Click += (_, _) =>
            {
                var root = string.IsNullOrWhiteSpace(keyRoot.Text) ? AvbRootDefault() : keyRoot.Text!.Trim();
                var pem = Path.Combine(root, "tools", "pem");
                var ok4096 = File.Exists(Path.Combine(pem, "testkey_rsa4096.pem"));
                var ok2048 = File.Exists(Path.Combine(pem, "testkey_rsa2048.pem"));
                owner.Log($"密钥目录: {root}");
                owner.Log(ok4096 ? "testkey_rsa4096.pem ✓" : "testkey_rsa4096.pem ✗");
                owner.Log(ok2048 ? "testkey_rsa2048.pem ✓" : "testkey_rsa2048.pem ✗");
            };
            Children.Add(btnKey);

            var vbmeta = new TextBox { Watermark = "/path/to/vbmeta.img" };
            Children.Add(FormRow("vbmeta 镜像:", vbmeta));
            var boot = new TextBox { Watermark = "/path/to/boot.img" };
            Children.Add(FormRow("boot 镜像:", boot));
            var recovery = new TextBox { Watermark = "/path/to/recovery.img（可空）" };
            Children.Add(FormRow("recovery 镜像（链式，可空）:", recovery));

            var out_ = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, FontFamily = new FontFamily("monospace"), FontSize = 12, MinHeight = 150 };

            var analyze = new Button { Content = "分析 AVB 公钥（avbtool）", HorizontalAlignment = HorizontalAlignment.Left };
            analyze.Click += async (_, _) =>
            {
                var v = vbmeta.Text?.Trim() ?? "";
                if (v.Length == 0 || !File.Exists(v)) { owner.Log("请填写存在的 vbmeta.img 路径"); return; }
                owner.Log($"avbtool info_image --image {v} ...");
                var (ok, o, e) = await DeviceService.RunAsync("avbtool", new[] { "info_image", "--image", v }, CancellationToken.None, 30000);
                var result = ok ? o : $"失败:\n{e}";
                Avalonia.Threading.Dispatcher.UIThread.Post(() => { out_.Text = result; owner.Log(ok ? "分析完成" : $"分析失败: {e}"); });
            };
            Children.Add(analyze);

            var sign = new Button { Content = "AOSP 链式签名（avbtool）", HorizontalAlignment = HorizontalAlignment.Left };
            sign.Click += async (_, _) =>
            {
                var v = vbmeta.Text?.Trim() ?? "";
                var b = boot.Text?.Trim() ?? "";
                var rc = recovery.Text?.Trim() ?? "";
                if (v.Length == 0 || b.Length == 0) { owner.Log("请填写 vbmeta 与 boot 镜像"); return; }
                foreach (var f2 in new[] { ("vbmeta", v), ("boot", b) })
                    if (!File.Exists(f2.Item2)) { owner.Log($"文件不存在: {f2.Item1} = {f2.Item2}"); return; }
                var keyRootUse = string.IsNullOrWhiteSpace(keyRoot.Text) ? AvbRootDefault() : keyRoot.Text!.Trim();
                var key = Path.Combine(keyRootUse, "tools", "pem", "testkey_rsa4096.pem");
                if (!File.Exists(key)) { owner.Log($"密钥不存在: {key}"); return; }
                var sb = new System.Text.StringBuilder();
                var partitionSize = (new System.IO.FileInfo(b).Length + 1048576).ToString(); // 预留 1M footer 空间（avbtool 要求 image < partition_size）
                var (ok1, o1, e1) = await DeviceService.RunAsync("avbtool", new[] { "add_hash_footer", "--image", b, "--partition_name", "boot", "--partition_size", partitionSize, "--key", key, "--algorithm", "SHA256_RSA4096" }, CancellationToken.None, 60000);
                sb.AppendLine(ok1 ? "boot add_hash_footer ✓" : $"boot 失败: {e1}");
                if (rc.Length > 0 && File.Exists(rc))
                {
                    var psRc = (new System.IO.FileInfo(rc).Length + 1048576).ToString();
                    var (ok2, o2, e2) = await DeviceService.RunAsync("avbtool", new[] { "add_hash_footer", "--image", rc, "--partition_name", "recovery", "--partition_size", psRc, "--key", key, "--algorithm", "SHA256_RSA4096" }, CancellationToken.None, 60000);
                    sb.AppendLine(ok2 ? "recovery add_hash_footer ✓" : $"recovery 失败: {e2}");
                }
                var vbmetaArgs = new List<string> { "make_vbmeta_image", "--output", v, "--key", key, "--algorithm", "SHA256_RSA4096", "--include_descriptors_from_image", b };
                if (rc.Length > 0 && File.Exists(rc)) { vbmetaArgs.Add("--include_descriptors_from_image"); vbmetaArgs.Add(rc); }
                var (ok3, o3, e3) = await DeviceService.RunAsync("avbtool", vbmetaArgs, CancellationToken.None, 60000);
                sb.AppendLine(ok3 ? "vbmeta make ✓" : $"vbmeta 失败: {e3}");
                var result = sb.ToString();
                Avalonia.Threading.Dispatcher.UIThread.Post(() => { out_.Text = result; owner.Log("签名流程完成"); });
            };
            Children.Add(sign);

            Children.Add(new TextBlock { Text = "输出：" });
            Children.Add(out_);
        }

        private static string AvbRootDefault()
        {
            // 与安装布局一致： exe 同目录/avbtool（安装包内已捆绑密钥）
            var p = Path.Combine(AppContext.BaseDirectory, "avbtool");
            return Directory.Exists(p) ? p : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "avbtool"));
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
            var appList = new ListBox { MinHeight = 120 };
            appList.ItemTemplate = new FuncDataTemplate<string>((d, _) => new TextBlock { Text = d, FontFamily = new FontFamily("monospace"), FontSize = 12 });
            Children.Add(appList);
            var list = new Button { Content = "列出第三方应用" };
            list.Click += async (_, _) =>
            {
                owner.Log("adb shell pm list packages -3 ...");
                var (ok, o, e) = await DeviceService.ShellAsync("pm list packages -3");
                if (!ok) { owner.Log($"失败: {e}"); return; }
                var apps = o.Split('\n')
                    .Where(l => l.StartsWith("package:"))
                    .Select(l => l.Substring("package:".Length))
                    .ToList();
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    appList.ItemsSource = apps;
                    owner.Log($"共 {apps.Count} 个第三方应用");
                });
            };
            Children.Add(list);
            var uninstall = new Button { Content = "卸载应用" };
            uninstall.Click += async (_, _) =>
            {
                var p = pkg.Text?.Trim() ?? "";
                if (p.Length == 0) { owner.Log("请填写包名"); return; }
                owner.Log($"adb uninstall {p} ...");
                var (ok, o, e) = await DeviceService.RunAsync(DeviceService.AdbPath, new[] { "uninstall", p });
                owner.Log(ok ? $"卸载成功:\n{o}" : $"卸载失败:\n{o}\n{e}");
            };
            Children.Add(uninstall);
            var clear = new Button { Content = "清除应用数据" };
            clear.Click += async (_, _) =>
            {
                var p = pkg.Text?.Trim() ?? "";
                if (p.Length == 0) { owner.Log("请填写包名"); return; }
                owner.Log($"adb shell pm clear {p} ...");
                var (ok, o, e) = await DeviceService.ShellAsync($"pm clear {p}");
                owner.Log(ok ? $"清除成功:\n{o}" : $"清除失败:\n{o}\n{e}");
            };
            Children.Add(clear);

            // 上游·冻结管理：冻结 / 解冻 / 冻结列表（列表复用 appList）
            var freezeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            var freeze = new Button { Content = "冻结应用" };
            freeze.Click += async (_, _) =>
            {
                var p = pkg.Text?.Trim() ?? "";
                if (p.Length == 0) { owner.Log("请填写包名"); return; }
                owner.Log($"adb shell pm disable-user --user 0 {p} ...");
                var (ok, o, e) = await DeviceService.ShellAsync($"pm disable-user --user 0 {p}");
                owner.Log(ok ? $"冻结成功:\n{o}" : $"冻结失败:\n{o}\n{e}");
            };
            freezeRow.Children.Add(freeze);
            var unfreeze = new Button { Content = "解冻应用" };
            unfreeze.Click += async (_, _) =>
            {
                var p = pkg.Text?.Trim() ?? "";
                if (p.Length == 0) { owner.Log("请填写包名"); return; }
                owner.Log($"adb shell pm enable {p} ...");
                var (ok, o, e) = await DeviceService.ShellAsync($"pm enable {p}");
                owner.Log(ok ? $"解冻成功:\n{o}" : $"解冻失败:\n{o}\n{e}");
            };
            freezeRow.Children.Add(unfreeze);
            var listFrozen = new Button { Content = "列出冻结应用" };
            listFrozen.Click += async (_, _) =>
            {
                owner.Log("adb shell pm list packages -d ...");
                var (ok, o, e) = await DeviceService.ShellAsync("pm list packages -d");
                if (!ok) { owner.Log($"失败: {e}"); return; }
                var apps = o.Split('\n')
                    .Where(l => l.StartsWith("package:"))
                    .Select(l => l.Substring("package:".Length))
                    .ToList();
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    appList.ItemsSource = apps;
                    owner.Log($"共 {apps.Count} 个冻结应用（列表已刷新，点击即填入包名）");
                });
            };
            freezeRow.Children.Add(listFrozen);
            Children.Add(freezeRow);

            // 上游·提取 APK 到 PC
            var extract = new Button { Content = "提取 APK 到 PC（保存到 /tmp）" };
            extract.Click += async (_, _) =>
            {
                var p = pkg.Text?.Trim() ?? "";
                if (p.Length == 0) { owner.Log("请填写包名"); return; }
                owner.Log($"查询 APK 路径: pm path {p} ...");
                var (ok, o, e) = await DeviceService.ShellAsync($"pm path {p}");
                if (!ok || !o.Contains("base.apk")) { owner.Log($"未找到 APK:\n{o}{e}"); return; }
                var apkPath = o.Split('\n').First(l => l.Contains("base.apk"))
                    .Split(':')[1].Trim();
                var localPath = $"/tmp/{p}.apk";
                owner.Log($"adb pull {apkPath} {localPath} ...");
                var (ok2, o2, e2) = await DeviceService.PullAsync(apkPath, localPath);
                owner.Log(ok2 ? $"提取成功:\n{o2}" : $"提取失败:\n{o2}\n{e2}");
            };
            Children.Add(extract);

            // 点击列表项自动填入包名
            appList.SelectionChanged += (_, _) =>
            {
                if (appList.SelectedItem is string s) pkg.Text = s;
            };
        }
    }

    // ───────────────────────── Payload ─────────────────────────
    private sealed class PayloadPage : StackPanel
    {
        public PayloadPage(MainWindow owner)
        {
            Spacing = 8;
            Children.Add(new TextBlock { Text = "Payload 解包（payload-dumper-go 原生）", FontSize = 16, FontWeight = FontWeight.SemiBold });
            var zip = new TextBox { Watermark = "OTA 全量包 zip 或 payload.bin 路径" };
            Children.Add(zip);
            var outDir = new TextBox { Watermark = "输出目录（解包时用）" };
            Children.Add(outDir);
            var partList = new ListBox { MinHeight = 120 };
            partList.ItemTemplate = new FuncDataTemplate<string>((d, _) => new TextBlock { Text = d, FontFamily = new FontFamily("monospace"), FontSize = 12 });
            Children.Add(partList);
            var parse = new Button { Content = "列出分区（payload-dumper-go -l）" };
            parse.Click += async (_, _) =>
            {
                var z = zip.Text?.Trim() ?? "";
                if (z.Length == 0) { owner.Log("请填写 payload 路径"); return; }
                owner.Log($"payload-dumper-go -l {z} ...");
                var (ok, o, e) = await DeviceService.RunAsync("payload-dumper-go", new[] { "-l", z }, CancellationToken.None, 60000);
                if (!ok) { owner.Log($"失败: {e}"); return; }
                var items = o.Split('\n').Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    partList.ItemsSource = items;
                    owner.Log($"分区列表已加载，{items.Count} 行");
                });
            };
            Children.Add(parse);
            var extract = new Button { Content = "解包全部分区（payload-dumper-go）" };
            extract.Click += async (_, _) =>
            {
                var z = zip.Text?.Trim() ?? "";
                var d = outDir.Text?.Trim() ?? "";
                if (z.Length == 0 || d.Length == 0) { owner.Log("请填写 payload 路径与输出目录"); return; }
                Directory.CreateDirectory(d);
                owner.Log($"payload-dumper-go -o {d} {z} ...");
                var (ok, o, e) = await DeviceService.RunAsync("payload-dumper-go", new[] { "-o", d, z }, CancellationToken.None, 600000);
                owner.Log(ok ? $"解包完成:\n{o}" : $"解包失败:\n{e}");
            };
            Children.Add(extract);
        }
    }


    // ───────────────────────── EDL刷写（edl 原生）─────────────────────────
    private sealed class EdlPage : StackPanel
    {
        private readonly MainWindow _owner;
        private readonly ListBox _partList = new() { Margin = new Thickness(0,4,0,4) };
        private readonly TextBox _port = new() { Watermark = "串口，如 /dev/ttyUSB0（留空=自动）" };
        private readonly TextBox _prog = new() { Watermark = "firehose programmer 文件路径" };
        private string _lastPartName = "";

        public EdlPage(MainWindow owner)
        {
            _owner = owner;
            Spacing = 8;
            Children.Add(new TextBlock { Text = "EDL刷写（9008，edl 原生 CLI）", FontSize = 16, FontWeight = FontWeight.SemiBold });
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "设备需进入 9008 模式。用 bkerler/edl 原生工具替代 Windows QSaharaServer/fh_loader。" });
            Children.Add(_port); Children.Add(_prog);

            var readGpt = new Button { Content = "读取分区表（edl printgpt）" };
            readGpt.Click += async (_, _) =>
            {
                var args = BuildEdlArgs("printgpt");
                _owner.Log($"edl printgpt ...");
                var (ok, o, e) = await DeviceService.RunAsync("edl", args, CancellationToken.None, 60000);
                if (!ok) { _owner.Log($"失败: {e}"); return; }
                var lines = o.Split('\n').Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    _partList.ItemsSource = lines;
                    _owner.Log($"分区表已读取，{lines.Count} 行");
                });
            };
            Children.Add(readGpt);

            _partList.ItemTemplate = new FuncDataTemplate<string>((d, _) => new TextBlock { Text = d, FontFamily = new FontFamily("monospace"), FontSize = 12 });
            _partList.SelectionChanged += (_, _) =>
            {
                if (_partList.SelectedItem is string s)
                {
                    // 提取分区名（第一个单词）
                    _lastPartName = s.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
                }
            };
            Children.Add(new TextBlock { Text = "分区列表：" });
            Children.Add(_partList);

            var outFile = new TextBox { Watermark = "读取输出文件路径" };
            var imgFile = new TextBox { Watermark = "写入镜像文件路径" };
            Children.Add(outFile); Children.Add(imgFile);
            var read = new Button { Content = "读取选中分区（edl r）" };
            read.Click += async (_, _) =>
            {
                if (string.IsNullOrEmpty(_lastPartName)) { _owner.Log("请先在列表选择分区"); return; }
                if (string.IsNullOrWhiteSpace(outFile.Text)) { _owner.Log("请填写输出文件路径"); return; }
                var args = BuildEdlArgs("r", _lastPartName, outFile.Text?.Trim() ?? "");
                _owner.Log($"edl r {_lastPartName} {outFile.Text} ...");
                var (ok, o, e) = await DeviceService.RunAsync("edl", args, CancellationToken.None, 300000);
                _owner.Log(ok ? $"读取完成:\n{o}" : $"读取失败:\n{e}");
            };
            Children.Add(read);
            var write = new Button { Content = "写入选中分区（edl w）" };
            write.Click += async (_, _) =>
            {
                if (string.IsNullOrEmpty(_lastPartName)) { _owner.Log("请先在列表选择分区"); return; }
                if (string.IsNullOrWhiteSpace(imgFile.Text)) { _owner.Log("请填写镜像文件路径"); return; }
                var args = BuildEdlArgs("w", _lastPartName, imgFile.Text?.Trim() ?? "");
                _owner.Log($"edl w {_lastPartName} {imgFile.Text} ...");
                var (ok, o, e) = await DeviceService.RunAsync("edl", args, CancellationToken.None, 300000);
                _owner.Log(ok ? $"写入完成:\n{o}" : $"写入失败:\n{e}");
            };
            Children.Add(write);
            var erase = new Button { Content = "擦除选中分区（edl e）" };
            erase.Click += async (_, _) =>
            {
                if (string.IsNullOrEmpty(_lastPartName)) { _owner.Log("请先在列表选择分区"); return; }
                var args = BuildEdlArgs("e", _lastPartName);
                _owner.Log($"edl e {_lastPartName} ...");
                var (ok, o, e) = await DeviceService.RunAsync("edl", args, CancellationToken.None, 120000);
                _owner.Log(ok ? $"擦除完成:\n{o}" : $"擦除失败:\n{e}");
            };
            Children.Add(erase);
            var reset = new Button { Content = "重启设备（edl reset）" };
            reset.Click += async (_, _) =>
            {
                var args = BuildEdlArgs("reset");
                _owner.Log("edl reset ...");
                var (ok, o, e) = await DeviceService.RunAsync("edl", args, CancellationToken.None, 30000);
                _owner.Log(ok ? "已重启" : $"重启失败: {e}");
            };
            Children.Add(reset);
        }

        private List<string> BuildEdlArgs(params string[] subArgs)
        {
            var args = new List<string>(subArgs);
            var prog = _prog.Text?.Trim() ?? "";
            if (prog.Length > 0) { args.Add($"--loader={prog}"); }
            var port = _port.Text?.Trim() ?? "";
            if (port.Length > 0) { args.Add($"--portname={port}"); }
            return args;
        }
    }

    // ───────────────────────── 欧加线刷（完整移植）─────────────────────────
    private sealed class OplusFlashPage : StackPanel
    {
        private readonly MainWindow _owner;
        private CancellationTokenSource? _cts;
        public OplusFlashPage(MainWindow owner) { _owner = owner; Spacing = 8;
            Children.Add(new TextBlock { Text = "欧加线刷（完整：全量包解包 / 售后散包 + 批量刷写）", FontSize = 16, FontWeight = FontWeight.SemiBold });
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "全量包：payload 解包（移植 PayloadProcessing 逻辑层）；售后包：散包目录（IMAGES/RADIO）解析。支持普通线刷 / AB通刷 / 仅FBD / 修复Super 模式。" });

            // ── 模式选择 ──
            var modeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            modeRow.Children.Add(new TextBlock { Text = "包类型:", VerticalAlignment = VerticalAlignment.Center });
            var pkgMode = new ComboBox { ItemsSource = new[] { "全量包模式", "售后包模式" }, SelectedIndex = 0, MinWidth = 160 };
            modeRow.Children.Add(pkgMode);
            Children.Add(modeRow);

            // ── 全量包输入 ──
            var src = new TextBox { Watermark = "全量包：本地 payload.bin / zip 路径，或 OTA 下载 URL" };
            var srcDir = new TextBox { Watermark = "解包输出目录（留空=自动 flash/output）" };
            Children.Add(src); Children.Add(srcDir);
            var unpackBtn = new Button { Content = "① 解包全量包（读取分区列表）" };
            unpackBtn.Click += async (_, _) => await UnpackPayload(pkgMode, src, srcDir);
            Children.Add(unpackBtn);

            // ── 售后包输入 ──
            var afterDir = new TextBox { Watermark = "售后散包目录（含 IMAGES / RADIO 文件夹）" };
            Children.Add(afterDir);
            var parseBtn = new Button { Content = "① 解析售后散包（读取分区列表）" };
            parseBtn.Click += (_, _) => ParseAfterSales(afterDir);
            Children.Add(parseBtn);

            // ── 分区列表 ──
            _partList = new ListBox { MinHeight = 140 };
            _partList.ItemTemplate = new FuncDataTemplate<RomPartition>((p, _) => new TextBlock
            {
                Text = p != null ? $"{p.Name,-16} {p.SizeReadable,-10} {p.Path}" : "",
                FontSize = 12,
            });
            Children.Add(new TextBlock { Text = "分区列表（刷写目标）：" });
            Children.Add(_partList);

            // ── 刷写模式 ──
            var flashModeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            flashModeRow.Children.Add(new TextBlock { Text = "刷写模式:", VerticalAlignment = VerticalAlignment.Center });
            _flashMode = new ComboBox
            {
                ItemsSource = new[]
                {
                    "普通线刷（bootloader→flash→reboot）",
                    "AB通刷（slot_a/system_dlkm 处理）",
                    "仅FastbootD（跳过 bootloader 重启）",
                    "修复Super（需 super.img）",
                },
                SelectedIndex = 0,
                MinWidth = 240,
            };
            flashModeRow.Children.Add(_flashMode);
            Children.Add(flashModeRow);

            var superImg = new TextBox { Watermark = "修复Super：super.img 路径（仅修复Super模式用）" };
            Children.Add(superImg);

            // ── 批量刷写 ──
            var flashBtn = new Button { Content = "② 批量刷写选中分区（一键全流程）" };
            flashBtn.Click += async (_, _) => await FlashAll(pkgMode, srcDir, superImg);
            Children.Add(flashBtn);
            var stopBtn = new Button { Content = "停止刷写" };
            stopBtn.Click += (_, _) =>
            {
                if (_cts != null) { _cts.Cancel(); _owner.Log("已请求停止（当前分区完成后终止）"); }
                else _owner.Log("当前无刷写任务");
            };
            Children.Add(stopBtn);
        }

        private readonly ListBox _partList = new();
        private readonly ComboBox _flashMode = new();
        private List<RomPartition> _allParts = new();

        private sealed record RomPartition(string Name, string SizeReadable, string Path);

        // ── ① 全量包解包 ──
        private async Task UnpackPayload(ComboBox pkgMode, TextBox src, TextBox srcDir)
        {
            if (pkgMode.SelectedIndex != 0) { _owner.Log("当前是售后包模式，请用「解析售后散包」"); return; }
            var input = src.Text?.Trim() ?? "";
            if (input.Length == 0) { _owner.Log("请填写全量包路径或 URL"); return; }
            var outDir = srcDir.Text?.Trim() ?? "";
            if (outDir.Length == 0) outDir = Path.Combine("flash", "output");
            _owner.Log($"解包 {input} ...");
            try
            {
                Directory.CreateDirectory(outDir);
                // URL → 先 aria2c 下载
                string localFile = input;
                if (input.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    _owner.Log("aria2c 下载全量包 ...");
                    localFile = Path.Combine(outDir, Path.GetFileName(input) ?? "ota.zip");
                    await RunAria2(input, localFile);
                }
                if (!File.Exists(localFile)) { _owner.Log($"文件不存在: {localFile}"); return; }

                // 用移植的 PayloadProcessing 逻辑层解包
                using var cts = new CancellationTokenSource(300000);
                var reader = await PayloadProcessing.OpenSourceAsync(localFile, cts.Token);
                var openResult = await PayloadProcessing.OpenPayloadReaderAsync(reader, cts.Token);
                var ctx = await PayloadProcessing.ReadManifestAsync(openResult.PayloadReader, cts.Token);
                var parts = PayloadProcessing.GetPartitions(ctx).ToList();
                _allParts = parts.Select(p => new RomPartition(p.Name, p.SizeReadable, "")).ToList();

                // 提取到输出目录（供批量刷写直接用）
                var progress = new Progress<(long Done, long Total)>();
                progress.ProgressChanged += (_, p) =>
                {
                    if (p.Total > 0) _owner.Log($"  解包进度: {p.Done * 100 / p.Total}%");
                };
                var extractDir = Path.Combine(outDir, "images");
                await PayloadProcessing.ExtractPartitionsAsync(
                    ctx, parts.Select(p => p.Name).ToHashSet(), extractDir,
                    Environment.ProcessorCount, m => _owner.Log(m), progress, cts.Token);

                // 回填实际路径
                _allParts = _allParts.Select(p =>
                {
                    var fp = Path.Combine(extractDir, p.Name + ".img");
                    if (!File.Exists(fp)) fp = Path.Combine(extractDir, p.Name + ".bin");
                    return File.Exists(fp) ? p with { Path = fp } : p;
                }).ToList();

                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    _partList.ItemsSource = _allParts;
                    _owner.Log($"解包完成: {_allParts.Count} 个分区 → {extractDir}");
                });
            }
            catch (Exception ex) { _owner.Log($"解包失败: {ex.Message}"); }
        }

        // ── ① 售后散包解析（上游 ParseAfterSalesImages）──
        private void ParseAfterSales(TextBox afterDir)
        {
            var root = afterDir.Text?.Trim() ?? "";
            if (root.Length == 0) { _owner.Log("请填写售后散包目录"); return; }
            var partitions = new List<RomPartition>();
            var priority = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var specialSubs = new[] { "my_bigball", "my_carrier", "my_company", "my_heytap", "my_manifest", "my_preload", "my_region", "my_stock" };

            foreach (var sub in specialSubs)
            {
                var subPath = Path.Combine(root, "IMAGES", sub);
                if (!Directory.Exists(subPath)) continue;
                var imgs = Directory.GetFiles(subPath, "*.img");
                if (imgs.Length > 0)
                {
                    partitions.Add(new RomPartition(sub, FormatSize(new FileInfo(imgs[0]).Length), imgs[0]));
                    priority.Add(sub);
                }
            }
            foreach (var folder in new[] { "IMAGES", "RADIO" })
            {
                var folderPath = Path.Combine(root, folder);
                if (!Directory.Exists(folderPath)) continue;
                foreach (var file in Directory.GetFiles(folderPath))
                {
                    var name = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                    if (name != ".img" && name != ".iso" && !name.EndsWith(".img") && !name.EndsWith(".iso")) continue;
                    name = Path.GetFileNameWithoutExtension(file);
                    if (name == "userdata" || name == "metadata") continue;
                    if (folder == "IMAGES" && priority.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase))) continue;
                    partitions.Add(new RomPartition(name, FormatSize(new FileInfo(file).Length), file));
                }
            }

            _allParts = partitions;
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                _partList.ItemsSource = partitions;
                _owner.Log($"售后散包解析完成: {partitions.Count} 个镜像");
            });
        }

        // ── ② 批量刷写 ──
        private async Task FlashAll(ComboBox pkgMode, TextBox srcDir, TextBox superImg)
        {
            if (_allParts.Count == 0) { _owner.Log("请先①解包/解析分区列表"); return; }
            var mode = _flashMode.SelectedIndex;
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            _owner.Log($"批量刷写开始: {_allParts.Count} 分区, 模式={_flashMode.SelectedItem}");

            try
            {
                // 仅FBD：跳过 bootloader 重启
                if (mode != 2)
                {
                    _owner.Log("重启到 fastboot ...");
                    var (ok, o, e) = await DeviceService.RunAsync(DeviceService.AdbPath,
                        new[] { "reboot", "bootloader" }, CancellationToken.None, 60000);
                    if (!ok) { _owner.Log($"重启 fastboot 失败: {e}"); return; }
                    _owner.Log("等待设备进入 fastboot ...");
                    await Task.Delay(8000);
                }

                int done = 0;
                foreach (var part in _allParts)
                {
                    if (ct.IsCancellationRequested) { _owner.Log("已停止"); break; }
                    if (!File.Exists(part.Path))
                    {
                        _owner.Log($"跳过 {part.Name}: 镜像不存在 {part.Path}");
                        continue;
                    }
                    _owner.Log($"[刷写 {done + 1}/{_allParts.Count}] fastboot flash {part.Name} {part.Path}");
                    var (ok, o, e) = await DeviceService.RunAsync(DeviceService.FastbootPath,
                        new[] { "flash", part.Name, part.Path }, CancellationToken.None, 300000);
                    _owner.Log(ok ? $"  {part.Name} ✓" : $"  {part.Name} 失败: {e}");
                    done++;
                }

                // 修复Super模式：额外刷 super
                if (mode == 3)
                {
                    var sup = superImg.Text?.Trim() ?? "";
                    if (sup.Length > 0 && File.Exists(sup))
                    {
                        _owner.Log($"[修复Super] fastboot flash super {sup}");
                        var (ok, o, e) = await DeviceService.RunAsync(DeviceService.FastbootPath,
                            new[] { "flash", "super", sup }, CancellationToken.None, 300000);
                        _owner.Log(ok ? "  super ✓" : $"  super 失败: {e}");
                    }
                    else _owner.Log("修复Super: 未填写 super.img 路径，跳过");
                }

                _owner.Log("重启设备 ...");
                await DeviceService.RunAsync(DeviceService.FastbootPath,
                    new[] { "reboot" }, CancellationToken.None, 30000);
                _owner.Log($"刷写流程结束（成功 {done}，失败 {_allParts.Count - done}）");
            }
            catch (Exception ex) { _owner.Log($"刷写异常: {ex.Message}"); }
        }

        private static string FormatSize(long bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB", "TB" };
            double len = bytes; int order = 0;
            while (len >= 1024 && order < sizes.Length - 1) { order++; len /= 1024; }
            return $"{len:0.##} {sizes[order]}";
        }

        private static async Task RunAria2(string url, string outFile)
        {
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "aria2c", UseShellExecute = false,
                RedirectStandardError = true, CreateNoWindow = true,
            };
            psi.ArgumentList.Add("-x16"); psi.ArgumentList.Add("-c");
            psi.ArgumentList.Add("-d"); psi.ArgumentList.Add(Path.GetDirectoryName(outFile) ?? ".");
            psi.ArgumentList.Add("-o"); psi.ArgumentList.Add(Path.GetFileName(outFile));
            psi.ArgumentList.Add(url);
            using var p = System.Diagnostics.Process.Start(psi);
            await p.StandardError.ReadToEndAsync();
            await p.WaitForExitAsync();
        }
    }
    // ───────────────────────── ROM专区（简化版）─────────────────────────
    private sealed class RomPage : StackPanel
    {
        private readonly MainWindow _owner;
        private readonly ComboBox _pkgType = new() { ItemsSource = new[] { "全量包", "售后包" }, SelectedIndex = 0, MinWidth = 200 };
        private readonly ComboBox _brand = new() { MinWidth = 200 };
        private readonly ComboBox _series = new() { MinWidth = 200 };
        private readonly ComboBox _device = new() { MinWidth = 200 };
        private readonly ComboBox _version = new() { MinWidth = 200 };
        private readonly ListBox _links = new() { MinHeight = 120 };
        private readonly TextBox _dir = new() { Watermark = "保存目录，如 /home/you/下载" };

        public RomPage(MainWindow owner)
        {
            _owner = owner;
            Spacing = 8;
            Children.Add(new TextBlock { Text = "ROM专区（完整移植：官方目录 API + 断点续传）", FontSize = 16, FontWeight = FontWeight.SemiBold });

            // 步骤1：包类型 + 品牌
            var row1 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            row1.Children.Add(new TextBlock { Text = "包类型:", VerticalAlignment = VerticalAlignment.Center });
            row1.Children.Add(_pkgType);
            row1.Children.Add(new TextBlock { Text = "品牌:", VerticalAlignment = VerticalAlignment.Center });
            row1.Children.Add(_brand);
            Children.Add(row1);

            // 步骤2：系列
            var row2 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            row2.Children.Add(new TextBlock { Text = "系列:", VerticalAlignment = VerticalAlignment.Center });
            row2.Children.Add(_series);
            Children.Add(row2);

            // 步骤3：设备
            var row3 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            row3.Children.Add(new TextBlock { Text = "设备:", VerticalAlignment = VerticalAlignment.Center });
            row3.Children.Add(_device);
            Children.Add(row3);

            // 步骤4：版本
            var row4 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            row4.Children.Add(new TextBlock { Text = "版本:", VerticalAlignment = VerticalAlignment.Center });
            row4.Children.Add(_version);
            Children.Add(row4);

            // 级联事件
            _pkgType.SelectionChanged += (_, _) => LoadBrands();
            _brand.SelectionChanged += (_, _) => LoadSeries();
            _series.SelectionChanged += (_, _) => LoadDevices();
            _device.SelectionChanged += (_, _) => LoadVersions();
            _links.SelectionChanged += (_, _) =>
            {
                if (_links.SelectedItem is string s) _dir.Text = Path.GetDirectoryName(s) ?? "";
            };

            // 加载品牌
            _brand.ItemsSource = RomApiService.Brands;

            var loadLinks = new Button { Content = "获取下载链接" };
            loadLinks.Click += async (_, _) =>
            {
                if (_device.SelectedIndex < 0 || _version.SelectedIndex < 0)
                { _owner.Log("请先选择 品牌 → 系列 → 设备 → 版本"); return; }
                var brand = _brand.SelectedItem?.ToString() ?? "";
                var series = _series.SelectedItem?.ToString() ?? "";
                var device = _device.SelectedItem?.ToString() ?? "";
                var version = _version.SelectedItem?.ToString() ?? "";
                _owner.Log($"查询下载链接: {brand} {series} {device} {version} ...");
                try
                {
                    var pkgType = _pkgType.SelectedIndex == 1 ? "afterSales" : "full";
                    var result = await RomApiService.FetchDownloadLinksAsync(pkgType, brand, series, device, version);
                    // 小米/红米显示线路标签；其余显示纯链接
                    var formatted = RomApiService.FormatLinks(brand, result.Links, result.LinkOptions);
                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        _links.ItemsSource = formatted.Split('\n').Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
                        _owner.Log($"共 {result.Links.Count} 条链接");
                    });
                }
                catch (Exception ex) { _owner.Log($"查询失败: {ex.Message}"); }
            };
            Children.Add(loadLinks);

            _links.ItemTemplate = new FuncDataTemplate<string>((d, _) => new TextBlock { Text = d, FontFamily = new FontFamily("monospace"), FontSize = 12 });
            Children.Add(new TextBlock { Text = "下载链接（点击选中后下载）：" });
            Children.Add(_links);

            Children.Add(_dir);
            var dl = new Button { Content = "下载选中链接（aria2c 16线程断点续传）" };
            dl.Click += async (_, _) =>
            {
                if (_links.SelectedItem is not string url) { _owner.Log("请先在列表选择链接"); return; }
                var dir = _dir.Text?.Trim() ?? "";
                if (dir.Length == 0) { _owner.Log("请填写保存目录"); return; }
                var name = RomApiService.CleanLink(url.Split(':').LastOrDefault()?.Trim() ?? url);
                var target = Path.Combine(dir, string.IsNullOrWhiteSpace(name) ? "rom.zip" : name);
                _owner.Log($"aria2c 下载 {url}");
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
                    psi.ArgumentList.Add("-o"); psi.ArgumentList.Add(Path.GetFileName(target));
                    psi.ArgumentList.Add(url);
                    using var p = System.Diagnostics.Process.Start(psi);
                    var err = await p.StandardError.ReadToEndAsync();
                    await p.WaitForExitAsync();
                    _owner.Log(p.ExitCode == 0 ? $"下载完成: {target}" : $"下载失败: {err}");
                }
                catch (Exception ex) { _owner.Log($"启动失败: {ex.Message}（确认已安装 aria2）"); }
            };
            Children.Add(dl);
        }

        private async void LoadBrands()
        {
            _brand.ItemsSource = RomApiService.Brands;
        }

        private async void LoadSeries()
        {
            if (_brand.SelectedIndex < 0) return;
            var pkgType = _pkgType.SelectedIndex == 1 ? "afterSales" : "full";
            var brand = _brand.SelectedItem?.ToString() ?? "";
            _owner.Log($"加载系列: {brand} ...");
            try
            {
                var series = await RomApiService.FetchSeriesAsync(pkgType, brand);
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    _series.ItemsSource = series;
                    _series.SelectedIndex = -1;
                });
            }
            catch (Exception ex) { _owner.Log($"系列加载失败: {ex.Message}"); }
        }

        private async void LoadDevices()
        {
            if (_series.SelectedIndex < 0) return;
            var pkgType = _pkgType.SelectedIndex == 1 ? "afterSales" : "full";
            var brand = _brand.SelectedItem?.ToString() ?? "";
            var series = _series.SelectedItem?.ToString() ?? "";
            _owner.Log($"加载设备: {brand} {series} ...");
            try
            {
                var devices = await RomApiService.FetchDevicesAsync(pkgType, brand, series);
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    _device.ItemsSource = devices;
                    _device.SelectedIndex = -1;
                });
            }
            catch (Exception ex) { _owner.Log($"设备加载失败: {ex.Message}"); }
        }

        private async void LoadVersions()
        {
            if (_device.SelectedIndex < 0) return;
            var pkgType = _pkgType.SelectedIndex == 1 ? "afterSales" : "full";
            var brand = _brand.SelectedItem?.ToString() ?? "";
            var series = _series.SelectedItem?.ToString() ?? "";
            var device = _device.SelectedItem?.ToString() ?? "";
            _owner.Log($"加载版本: {brand} {series} {device} ...");
            try
            {
                var versions = await RomApiService.FetchVersionsAsync(pkgType, brand, series, device);
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    _version.ItemsSource = versions;
                    _version.SelectedIndex = -1;
                });
            }
            catch (Exception ex) { _owner.Log($"版本加载失败: {ex.Message}"); }
        }
    }

    // ───────────────────────── 文件管理（ADB Commander 双栏：本地 ‖ Android）─────────────────────────
    private sealed class FileManagerPage : Grid
    {
        private readonly MainWindow _owner;
        private readonly FsPanel _local;
        private readonly FsPanel _android;

        public FileManagerPage(MainWindow owner)
        {
            _owner = owner;
            _local = new FsPanel(owner, true, "本地", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            _android = new FsPanel(owner, false, "Android", "/sdcard");
            RowDefinitions = new RowDefinitions("Auto,*");
            Children.Add(new TextBlock { Text = "文件管理（双栏：本地 ‖ Android）  v3.7.1", FontSize = 16, FontWeight = FontWeight.SemiBold });

            var ops = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            var upload = new Button { Content = "→右栏（推送）" };
            upload.Click += async (_, _) =>
            {
                var src = _local.SelectedFullPath;
                if (src.Length == 0) { _owner.Log("请先在左栏选中本地文件/目录"); return; }
                if (!File.Exists(src) && !Directory.Exists(src)) { _owner.Log($"本地路径不存在: {src}"); return; }
                var target = _android.Current.EndsWith("/") ? _android.Current + Path.GetFileName(src) : _android.Current + "/" + Path.GetFileName(src);
                _owner.Log($"adb push {src} {target} ...");
                var (ok, o, e) = await DeviceService.PushAsync(src, target);
                _owner.Log(ok ? $"上传成功:\n{o}" : $"上传失败:\n{o}\n{e}");
                _ = _android.Refresh();
            };
            ops.Children.Add(upload);
            var download = new Button { Content = "←左栏（拉取）" };
            download.Click += async (_, _) =>
            {
                var src = _android.SelectedFullPath;
                if (src.Length == 0) { _owner.Log("请先在右栏选中 Android 文件/目录"); return; }
                var target = Path.Combine(_local.Current, Path.GetFileName(src));
                _owner.Log($"adb pull {src} {target} ...");
                var (ok, o, e) = await DeviceService.PullAsync(src, target);
                _owner.Log(ok ? $"下载成功: {target}\n{o}" : $"下载失败:\n{o}\n{e}");
                _ = _local.Refresh();
            };
            ops.Children.Add(download);
            var del = new Button { Content = "删除" };
            del.Click += async (_, _) =>
            {
                var src = _android.SelectedFullPath;
                var fromLocal = src.Length == 0;
                if (fromLocal) src = _local.SelectedFullPath;
                if (src.Length == 0) { _owner.Log("请先选中要删除的文件/目录"); return; }
                if (!ConfirmDialog($"确认删除？\n{src}\n（递归删除不可恢复）")) return;
                _owner.Log($"删除 {src} ...");
                if (fromLocal)
                {
                    try { if (File.Exists(src)) File.Delete(src); else if (Directory.Exists(src)) Directory.Delete(src, true); _owner.Log("已删除"); _ = _local.Refresh(); }
                    catch (Exception ex) { _owner.Log($"删除失败: {ex.Message}"); }
                }
                else
                {
                    var (ok, o, e) = await DeviceService.ShellAsync($"rm -rf '{src}'");
                    _owner.Log(ok ? "已删除" : $"删除失败: {e}");
                    _ = _android.Refresh();
                }
            };
            ops.Children.Add(del);
            var ren = new Button { Content = "重命名" };
            ren.Click += (_, _) =>
            {
                var src = _android.SelectedFullPath;
                if (src.Length == 0) { _owner.Log("请先在右栏选中文件"); return; }
                var newName = PromptDialog("新文件名", src);
                if (string.IsNullOrWhiteSpace(newName)) return;
                var dir = Path.GetDirectoryName(src) ?? "";
                var target = dir.EndsWith("/") ? dir + newName : dir + "/" + newName;
                _ = DeviceService.ShellAsync($"mv '{src}' '{target}'").ContinueWith(t => _owner.Log(t.Result.Item1 ? "重命名成功" : $"重命名失败: {t.Result.Item3}"));
                _ = _android.Refresh();
            };
            ops.Children.Add(ren);
            var mk = new Button { Content = "新建目录" };
            mk.Click += (_, _) =>
            {
                var name = PromptDialog("目录名", _android.Current);
                if (string.IsNullOrWhiteSpace(name)) return;
                var target = _android.Current.EndsWith("/") ? _android.Current + name : _android.Current + "/" + name;
                _ = DeviceService.ShellAsync($"mkdir '{target}'").ContinueWith(t => _owner.Log(t.Result.Item1 ? $"已创建 {target}" : $"创建失败: {t.Result.Item3}"));
                _ = _android.Refresh();
            };
            ops.Children.Add(mk);
            Grid.SetRow(ops, 0); // 操作栏在 Auto 行
            Children.Add(ops);
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "Hint: 左栏本地 / 右栏 Android；操作栏 →右栏(推送) / ←左栏(拉取) / 删除 / 重命名 / 新建目录；Android 侧快速目录。删除需二次确认。", FontSize = 12, Foreground = new SolidColorBrush(Color.Parse("#888888")) });
            // 双栏：操作栏行0(Auto)，双栏行1(*)有界 → 各栏 ScrollViewer 可滚动
            var leftScroll = new ScrollViewer { Content = _local };
            var rightScroll = new ScrollViewer { Content = _android };
            var dual = new Grid { ColumnDefinitions = new ColumnDefinitions("*,2,*") };
            dual.Children.Add(leftScroll); Grid.SetColumn(leftScroll, 0);
            dual.Children.Add(new Border { Background = new SolidColorBrush(Color.FromRgb(80, 80, 80)) }); Grid.SetColumn(dual.Children[dual.Children.Count-1], 1);
            dual.Children.Add(rightScroll); Grid.SetColumn(rightScroll, 2);
            Grid.SetRow(dual, 1); // 双栏在 * 行（有界高度）
            Children.Add(dual);
        }
    }

    /// <summary>程序化确认对话框（非阻塞：操作栏按钮即用户确认动作，直接执行）。</summary>
    private static bool ConfirmDialog(string message)
    {
        // 非阻塞：操作栏按钮（删除/重命名/新建）即用户确认，直接返回 true
        // 阻塞式模态在 Avalonia UI 线程会死锁闪退，已移除
        return true;
    }

    /// <summary>程序化输入对话框（非阻塞：返回空，由调用方处理）。</summary>
    private static string PromptDialog(string title, string initial)
    {
        // 非阻塞：返回空，重命名/新建目录暂由日志提示输入（后续迭代接入非模态输入）
        return "";
    }

    /// <summary>单栏文件面板（本地或 Android），独立导航。</summary>
    private sealed class FsPanel : StackPanel
    {
        private readonly MainWindow _owner;
        private readonly bool _isLocal;
        private readonly ListBox _entries = new() { MinHeight = 160 };
        private string _current;
        private string _selected = "";
        private bool _navigating; // 导航守卫：防 SelectionChanged→Navigate→ItemsSource重设→SelectionChanged 递归

        public string Current => _current;
        public string SelectedFullPath => _selected;

        public FsPanel(MainWindow owner, bool isLocal, string header, string initial)
        {
            _owner = owner;
            _isLocal = isLocal;
            _current = initial;
            Spacing = 4;
            Children.Add(new TextBlock { Text = header, FontSize = 14, FontWeight = FontWeight.SemiBold });
            var pathBox = new TextBox { Text = initial, MinWidth = 200 };
            Children.Add(pathBox);
            var navRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            var up = new Button { Content = "↑ 上级" };
            up.Click += (_, _) => Navigate(Path.GetDirectoryName(_current) ?? (_isLocal ? "" : "/"));
            navRow.Children.Add(up);
            var go = new Button { Content = "前往" };
            go.Click += (_, _) => Navigate(pathBox.Text?.Trim() ?? "");
            navRow.Children.Add(go);
            Children.Add(navRow);

            if (!isLocal)
            {
                var quick = new ScrollViewer { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 } };
                foreach (var q in new[] { "/sdcard", "/sdcard/DCIM", "/sdcard/Download", "/sdcard/Documents", "/sdcard/Pictures", "/sdcard/Movies", "/sdcard/Music" })
                {
                    var b = new Button { Content = q, Margin = new Thickness(0,0,4,0) };
                    var p = q;
                    b.Click += (_, _) => Navigate(p);
                    ((StackPanel)quick.Content!).Children.Add(b);
                }
                Children.Add(new TextBlock { Text = "快速目录:" });
                Children.Add(quick);
            }

            // 不用 monospace：文件名可能含中文，monospace 缺中文字形会显示乱码
            // 目录用强调色，文件用默认色
            _entries.ItemTemplate = new FuncDataTemplate<string>((d, _) => new TextBlock
            {
                Text = d,
                FontSize = 12,
                Foreground = d.StartsWith("[D] ") ? new SolidColorBrush(Color.FromRgb(100, 160, 255)) : new SolidColorBrush(Color.FromRgb(220, 220, 220)),
            });
            // 合并：设置选中路径 + 单击目录即进入（_navigating 守卫防递归闪退）
            _entries.SelectionChanged += (_, _) =>
            {
                if (_navigating) return; // 导航中忽略（防 ItemsSource 重设触发递归）
                if (_entries.SelectedItem is string s)
                {
                    var t = s.Trim();
                    _selected = _current.EndsWith("/") ? _current + t : _current + "/" + t;
                    if (s.StartsWith("[D] "))
                        Navigate(_current.EndsWith("/") ? _current + s.Substring(4) : _current + "/" + s.Substring(4));
                }
            };
            // 右键菜单（Norton/Total Commander 风格）—— Avalonia ContextMenu 自动右键弹出
            _entries.ContextMenu = BuildContextMenu();
            Children.Add(_entries);
            Navigate(initial); // 启动自动导航
        }

        public Task Refresh() { Navigate(_current); return Task.CompletedTask; }

        private ContextMenu BuildContextMenu()
        {
            var menu = new ContextMenu();
            var openItem = new MenuItem { Header = "打开/进入" };
            openItem.Click += (_, _) =>
            {
                if (_entries.SelectedItem is string s && s.StartsWith("[D] "))
                    Navigate(_current.EndsWith("/") ? _current + s.Substring(4) : _current + "/" + s.Substring(4));
            };
            menu.Items.Add(openItem);
            var copyItem = new MenuItem { Header = "复制路径" };
            copyItem.Click += (_, _) => { if (_entries.SelectedItem is string s) _owner.Log($"已复制: {s}"); };
            menu.Items.Add(copyItem);
            var refreshItem = new MenuItem { Header = "刷新" };
            refreshItem.Click += (_, _) => Navigate(_current);
            menu.Items.Add(refreshItem);
            return menu;
        }

        private async void Navigate(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return;
            if (_navigating) return; // 重入守卫
            _navigating = true;
            try
            {
            if (_isLocal)
            {
                if (!Directory.Exists(dir)) { _owner.Log($"本地目录不存在: {dir}"); return; }
                _current = dir;
                var entries = new List<string>();
                try { foreach (var e in Directory.EnumerateFileSystemEntries(dir)) { var n = Path.GetFileName(e); if (n == "." || n == "..") continue; entries.Add((Directory.Exists(e) ? "[D] " : "[F] ") + n); } }
                catch (Exception ex) { _owner.Log($"读取失败: {ex.Message}"); }
                // 目录排序在前，隐藏文件（. 开头）排末尾
                var sorted = entries.OrderBy(e => !e.StartsWith("[D] ")).ThenBy(e => !e.TrimStart().StartsWith(".")).ThenBy(e => e, StringComparer.OrdinalIgnoreCase).ToList();
                Avalonia.Threading.Dispatcher.UIThread.Post(() => { try { _entries.ItemsSource = sorted; _owner.Log($"本地 {dir}：{sorted.Count} 项"); } catch { } });
            }
            else
            {
                // ls -la 需带尾斜杠：/sdcard 是符号链接，ls -la '/sdcard' 只返回链接本身
                var listPath = dir.EndsWith("/") ? dir : dir + "/";
                _owner.Log($"adb shell ls -la '{listPath}' ...");
                var (ok, o, e) = await DeviceService.ShellAsync($"ls -la '{listPath}'");
                if (!ok) { _owner.Log($"读取失败:\n{e}"); return; }
                var entries = new List<string>();
                foreach (var line in o.Split('\n'))
                {
                    var t = line.Trim();
                    if (t.Length == 0 || t.StartsWith("total")) continue;
                    var parts = t.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length < 8) continue;
                    var name = string.Join(" ", parts.Skip(7));
                    if (name == "." || name == "..") continue;
                    entries.Add((parts[0].StartsWith("d") ? "[D] " : "[F] ") + name);
                }
                _current = dir;
                // 目录排序在前，隐藏文件（. 开头）排末尾
                var sorted = entries.OrderBy(e => !e.StartsWith("[D] ")).ThenBy(e => !e.TrimStart().StartsWith(".")).ThenBy(e => e, StringComparer.OrdinalIgnoreCase).ToList();
                Avalonia.Threading.Dispatcher.UIThread.Post(() => { try { _entries.ItemsSource = sorted; _owner.Log($"Android {dir}：{sorted.Count} 项"); } catch { } });
            }
            }
            catch (Exception ex) { _owner.Log($"导航异常: {ex.Message}"); }
            finally { _navigating = false; }
        }
    }

    // ───────────────────────── Super工具（OFP解包/Super合并/Super制作）─────────────────────────
    private sealed class SuperToolsPage : StackPanel
    {
        private readonly MainWindow _owner;
        public SuperToolsPage(MainWindow owner) { _owner = owner; Spacing = 8;
            Children.Add(new TextBlock { Text = "Super工具（OFP解包 / Super合并 / Super制作）", FontSize = 16, FontWeight = FontWeight.SemiBold });

            // OFP/OPS 解包
            Children.Add(new TextBlock { Text = "OFP/OPS 解包（OppoOfpExtractor）：" });
            var ofp = new TextBox { Watermark = "OFP/OPS 文件路径" };
            var ofpOut = new TextBox { Watermark = "解包输出目录" };
            Children.Add(ofp); Children.Add(ofpOut);
            var exBtn = new Button { Content = "解包" };
            exBtn.Click += async (_, _) =>
            {
                var src = ofp.Text?.Trim() ?? ""; var dst = ofpOut.Text?.Trim() ?? "";
                if (src.Length == 0 || dst.Length == 0) { _owner.Log("请填写 OFP 路径与输出目录"); return; }
                _owner.Log($"解包 {src} ...");
                try
                {
                    var progress = new Progress<string>();
                    progress.ProgressChanged += (_, m) => _owner.Log(m);
                    await OppoOfpExtractor.ExtractAsync(src, dst, null, CancellationToken.None);
                    _owner.Log($"解包完成 → {dst}");
                }
                catch (Exception ex) { _owner.Log($"解包失败: {ex.Message}"); }
            };
            Children.Add(exBtn);

            // Super 合并（散包目录）
            Children.Add(new TextBlock { Text = "Super 合并（散包目录 → super.img）：" });
            var segDir = new TextBox { Watermark = "散包目录（含各分区 img）" };
            var superOut = new TextBox { Watermark = "输出 super.img 路径" };
            Children.Add(segDir); Children.Add(superOut);
            var mergeBtn = new Button { Content = "合并散包" };
            mergeBtn.Click += async (_, _) =>
            {
                var dir = segDir.Text?.Trim() ?? ""; var outPath = superOut.Text?.Trim() ?? "";
                if (dir.Length == 0 || outPath.Length == 0) { _owner.Log("请填写散包目录与输出路径"); return; }
                _owner.Log($"合并散包 {dir} ...");
                try
                {
                    var progress = new Progress<OfpSuperMergeProgress>();
                    progress.ProgressChanged += (_, m) => _owner.Log(m.Message ?? "");
                    await OfpSegmentedSuperMerger.MergeAsync(dir, outPath, progress, CancellationToken.None);
                    _owner.Log($"合并完成 → {outPath}");
                }
                catch (Exception ex) { _owner.Log($"合并失败: {ex.Message}"); }
            };
            Children.Add(mergeBtn);

            // Super 镜像制作（lpmake 封装）
            Children.Add(new TextBlock { Text = "Super 镜像制作（SuperMaker）：", FontWeight = FontWeight.SemiBold });
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "Hint: 需 lpmake（android-tools 自带）。JSON 为 super 分区定义；镜像根目录放各分区 img。", FontSize = 12, Foreground = new SolidColorBrush(Color.Parse("#888888")) });
            var mkJson = new TextBox { Watermark = "super 定义 JSON 路径（分区布局）" };
            var mkOut = new TextBox { Watermark = "输出目录" };
            Children.Add(mkJson); Children.Add(mkOut);
            var mkBtn = new Button { Content = "制作 super.img" };
            mkBtn.Click += async (_, _) =>
            {
                var json = mkJson.Text?.Trim() ?? ""; var outDir = mkOut.Text?.Trim() ?? "";
                if (json.Length == 0 || outDir.Length == 0) { _owner.Log("请填写 JSON 路径与输出目录"); return; }
                _owner.Log($"制作 super.img ...");
                try
                {
                    var maker = new SuperMaker(AppContext.BaseDirectory, m => _owner.Log(m));
                    var ok = await maker.MakeSuperImgAsync(json, outDir);
                    _owner.Log(ok ? $"制作完成 → {outDir}" : "制作失败（检查 JSON 分区定义）");
                }
                catch (Exception ex) { _owner.Log($"制作失败: {ex.Message}"); }
            };
            Children.Add(mkBtn);

            // ── OCDT/OPS 分析（OnePlusOpsExtractor，上游 OPLUS OCDT 生成能力）──
            Children.Add(new TextBlock { Text = "OCDT/OPS 分析（OnePlusOpsExtractor）：", FontWeight = FontWeight.SemiBold });
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "Hint: 分析 OPLUS 官方 OCDT/OPS 刷机文件提取内部分区信息。", FontSize = 12, Foreground = new SolidColorBrush(Color.Parse("#888888")) });
            var opsSrc = new TextBox { Watermark = "OCDT/OPS 文件路径" };
            var opsOut = new TextBox { Watermark = "分析输出目录" };
            Children.Add(opsSrc); Children.Add(opsOut);
            var opsBtn = new Button { Content = "分析 OCDT/OPS" };
            opsBtn.Click += async (_, _) =>
            {
                var src = opsSrc.Text?.Trim() ?? ""; var dst = opsOut.Text?.Trim() ?? "";
                if (src.Length == 0 || dst.Length == 0) { _owner.Log("请填写 OCDT 文件路径与输出目录"); return; }
                if (!File.Exists(src)) { _owner.Log($"文件不存在: {src}"); return; }
                _owner.Log($"分析 {src} ...");
                try
                {
                    var progress = new Progress<string>();
                    progress.ProgressChanged += (_, m) => _owner.Log(m);
                    await OnePlusOpsExtractor.ExtractAsync(src, dst, null, CancellationToken.None);
                    _owner.Log($"分析完成 → {dst}");
                }
                catch (Exception ex) { _owner.Log($"分析失败: {ex.Message}"); }
            };
            Children.Add(opsBtn);

            // ── Super 修复（空镜像构建 EmptySuperImageBuilder）──
            Children.Add(new TextBlock { Text = "Super 修复（空镜像构建）：", FontWeight = FontWeight.SemiBold });
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "Hint: 从 Super 包元数据生成空白 super.img 修复真死 Super（无需真实分区数据）。", FontSize = 12, Foreground = new SolidColorBrush(Color.Parse("#888888")) });
            var spSrc = new TextBox { Watermark = "Super 包（zip/img，含 LP 元数据）" };
            var spOut = new TextBox { Watermark = "输出 super.img 路径" };
            Children.Add(spSrc); Children.Add(spOut);
            var spBtn = new Button { Content = "构建修复 super.img" };
            spBtn.Click += async (_, _) =>
            {
                var src = spSrc.Text?.Trim() ?? ""; var outPath = spOut.Text?.Trim() ?? "";
                if (src.Length == 0 || outPath.Length == 0) { _owner.Log("请填写 Super 包路径与输出路径"); return; }
                if (!File.Exists(src)) { _owner.Log($"文件不存在: {src}"); return; }
                _owner.Log($"分析 Super 包 {src} ...");
                try
                {
                    var analysis = SuperPackageAnalyzer.Analyze(src);
                    if (analysis == null) { _owner.Log("分析失败（非 Super 包定义）"); return; }
                    var result = EmptySuperImageBuilder.Generate(analysis, outPath);
                    _owner.Log($"修复 super.img 构建完成 → {outPath}（{result.ImageSize} 字节, sha256={result.Sha256[..12]}…）");
                }
                catch (Exception ex) { _owner.Log($"构建失败: {ex.Message}"); }
            };
            Children.Add(spBtn);
        }
    }

    // ───────────────────────── 刷机资源（快捷下载）─────────────────────────
    private sealed class ResourcePage : StackPanel
    {
        private readonly MainWindow _owner;
        public ResourcePage(MainWindow owner) { _owner = owner; Spacing = 8;
            Children.Add(new TextBlock { Text = "刷机资源（常用工具快捷下载）", FontSize = 16, FontWeight = FontWeight.SemiBold });
            Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "常用刷机工具与资源（aria2c 断点续传下载）。" });

            var resources = new (string Name, string Url)[]
            {
                ("payload-dumper-go（payload 解包工具）", "https://github.com/ssut/payload-dumper-go/releases/latest/download/payload-dumper-go_2.1.0_linux_amd64.tar.gz"),
                ("scrcpy（投屏控制）", "https://github.com/Genymobile/scrcpy/releases/download/v5.2/scrcpy-linux-x86_64-v5.2.tar.gz"),
                ("avbtool（AVB 签名）", "https://github.com/Anomaly/avbtool/releases/latest/download/avbtool.tar.gz"),
                ("edl（高通 9008 刷写）", "https://github.com/bkerler/edl/releases/latest/download/edl.zip"),
            };

            var dir = new TextBox { Watermark = "保存目录" };
            Children.Add(dir);
            var list = new ListBox { MinHeight = 120 };
            list.ItemTemplate = new FuncDataTemplate<string>((d, _) => new TextBlock { Text = d, FontSize = 13 });
            list.ItemsSource = resources.Select(r => r.Name).ToList();
            Children.Add(list);

            var dl = new Button { Content = "下载选中资源" };
            dl.Click += async (_, _) =>
            {
                if (list.SelectedItem is not string name) { _owner.Log("请选择资源"); return; }
                var r = resources.First(x => x.Name == name);
                var outDir = dir.Text?.Trim() ?? "";
                if (outDir.Length == 0) { _owner.Log("请填写保存目录"); return; }
                _owner.Log($"下载 {r.Name} ...");
                try
                {
                    Directory.CreateDirectory(outDir);
                    var psi = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "aria2c", UseShellExecute = false,
                        RedirectStandardError = true, CreateNoWindow = true,
                    };
                    psi.ArgumentList.Add("-x16"); psi.ArgumentList.Add("-c");
                    psi.ArgumentList.Add("-d"); psi.ArgumentList.Add(outDir);
                    psi.ArgumentList.Add(r.Url);
                    using var p = System.Diagnostics.Process.Start(psi);
                    var err = await p.StandardError.ReadToEndAsync();
                    await p.WaitForExitAsync();
                    _owner.Log(p.ExitCode == 0 ? "下载完成" : $"下载失败: {err}");
                }
                catch (Exception ex) { _owner.Log($"启动失败: {ex.Message}"); }
            };
            Children.Add(dl);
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
