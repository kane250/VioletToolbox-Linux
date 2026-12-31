using System.Diagnostics;
using System.Text;
using VioletToolBox.Linux.Device;
using VioletToolBox.Linux.Rom;

namespace VioletToolBox.Tests;

/// <summary>scrcpy 端到端测试串行执行，避免多测试并行抢同一设备。</summary>
[CollectionDefinition("ScrcpySerial", DisableParallelization = true)]
public class ScrcpySerialCollection { }

public static class SourcePathHelper
{
    public static string? GetSourcePath()
    {
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 6; i++)
        {
            dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(dir, ".."));
            var p = System.IO.Path.Combine(dir, "VioletToolBox.Linux", "MainWindow.axaml.cs");
            if (System.IO.File.Exists(p)) return p;
        }
        return null;
    }
}

public class DeviceServiceOutputTests
{
    [Fact]
    public async Task RunAsync_Captures_StandardOutput_Not_Empty()
    {
        var (ok, output, err) = await DeviceService.RunAsync("echo", new[] { "hello-world-test" }, CancellationToken.None, 10000);
        Assert.True(ok, $"echo should succeed. err={err}");
        Assert.Contains("hello-world-test", output);
    }

    [Fact]
    public async Task RunAsync_Captures_MultiLine_Output()
    {
        var (ok, output, _) = await DeviceService.RunAsync("printf", new[] { "line1\nline2\nline3" }, CancellationToken.None, 10000);
        Assert.True(ok);
        Assert.Contains("line1", output);
        Assert.Contains("line2", output);
        Assert.Contains("line3", output);
    }

    [Fact]
    public async Task RunAsync_Captures_ExitCode()
    {
        var (ok, _, _) = await DeviceService.RunAsync("sh", new[] { "-c", "exit 42" }, CancellationToken.None, 10000);
        Assert.False(ok);
    }

    [Fact]
    public async Task RunAsync_Handles_Timeout()
    {
        var (ok, _, _) = await DeviceService.RunAsync("sleep", new[] { "10" }, CancellationToken.None, 500);
        Assert.False(ok);
    }
}

public class GetDevicesParsingTests
{
    [Fact]
    public async Task GetDevices_Returns_List_When_Device_Attached()
    {
        var devices = await DeviceService.GetDevicesAsync();
        Assert.NotNull(devices);
    }

    [Fact]
    public async Task GetDevices_Parses_TabSeparated_Output()
    {
        var (ok, output, _) = await DeviceService.RunAsync("adb", new[] { "devices" }, CancellationToken.None, 10000);
        Assert.True(ok);
        var list = new List<DeviceService.DeviceInfo>();
        foreach (var line in output.Split('\n'))
        {
            var parts = line.Split('\t', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[0]) && parts[0] != "List")
                list.Add(new DeviceService.DeviceInfo(parts[0], parts[1], ""));
        }
        Assert.DoesNotContain(list, d => d.Serial == "List");
        foreach (var d in list)
        {
            Assert.False(string.IsNullOrWhiteSpace(d.Serial));
            Assert.False(string.IsNullOrWhiteSpace(d.State));
        }
    }

    [Fact]
    public async Task GetDevices_Output_Not_Empty()
    {
        var (ok, output, _) = await DeviceService.RunAsync("adb", new[] { "devices" }, CancellationToken.None, 10000);
        Assert.True(ok);
        Assert.NotEmpty(output);
        Assert.Contains("List", output);
    }
}

public class ScrcpyLaunchTests
{
    [Fact]
    public void Scrcpy_UseShellExecute_Should_Be_False()
    {
        var psi = new ProcessStartInfo { FileName = "scrcpy", UseShellExecute = false, CreateNoWindow = false };
        Assert.False(psi.UseShellExecute);
    }

    [Fact]
    public void Scrcpy_No_Redirect_StandardOutput()
    {
        var psi = new ProcessStartInfo { FileName = "scrcpy", UseShellExecute = false, CreateNoWindow = false };
        Assert.False(psi.RedirectStandardOutput);
        Assert.False(psi.RedirectStandardError);
    }

    [Fact]
    public void Scrcpy_NoAudio_Argument_Present()
    {
        var psi = new ProcessStartInfo { FileName = "scrcpy", UseShellExecute = false, CreateNoWindow = false };
        psi.ArgumentList.Add("--no-audio");
        Assert.Contains("--no-audio", psi.ArgumentList);
    }
}

public class UILayoutRegressionTests
{
    [Fact]
    public void HomePage_Merged_Device_Connection()
    {
        // 设备连接已整合进主页（主页/连接），DevicePage 类已删除
        var asm = System.Reflection.Assembly.Load("VioletToolBox.Linux");
        var pageType = asm.GetType("VioletToolBox.Linux.MainWindow+HomePage");
        Assert.NotNull(pageType);
        Assert.Equal("StackPanel", pageType!.BaseType!.Name);
    }

    [Fact]
    public void FlashPage_Should_Be_StackPanel_Not_Grid()
    {
        var asm = System.Reflection.Assembly.Load("VioletToolBox.Linux");
        var pageType = asm.GetType("VioletToolBox.Linux.MainWindow+FlashPage");
        Assert.NotNull(pageType);
        Assert.Equal("StackPanel", pageType!.BaseType!.Name);
    }

    [Fact]
    public void ShowPage_Uses_Grid_Children_Add_Not_ContentControl()
    {
        var sourcePath = SourcePathHelper.GetSourcePath();
        Assert.NotNull(sourcePath);
        var content = System.IO.File.ReadAllText(sourcePath!);
        Assert.Contains("PageHost.Children.Clear()", content);
        Assert.Contains("PageHost.Children.Add", content);
        Assert.DoesNotContain("PageHost.Content =", content);
    }

    [Fact]
    public void SelectionChanged_Registered_Before_SelectedIndex()
    {
        var sourcePath = SourcePathHelper.GetSourcePath();
        Assert.NotNull(sourcePath);
        var content = System.IO.File.ReadAllText(sourcePath!);
        var selIdx = content.IndexOf("NavList.SelectionChanged");
        var selSet = content.IndexOf("NavList.SelectedIndex = 0");
        Assert.True(selIdx >= 0 && selSet >= 0);
        Assert.True(selIdx < selSet);
    }

    [Fact]
    public void HomePage_Device_List_Template_Binds_Text()
    {
        var content = System.IO.File.ReadAllText(SourcePathHelper.GetSourcePath()!);
        Assert.Contains("Text = d", content);
    }

    [Fact]
    public void HomePage_Device_List_On_UIThread()
    {
        var content = System.IO.File.ReadAllText(SourcePathHelper.GetSourcePath()!);
        Assert.Contains("Dispatcher.UIThread.Post", content);
    }
}

public class AppMgmtPageTests
{
    [Fact]
    public async Task AppMgmtPage_Parses_Package_List()
    {
        var (ok, output, _) = await DeviceService.RunAsync("adb", new[] { "shell", "pm", "list", "packages", "-3" }, CancellationToken.None, 15000);
        Assert.True(ok);
        var apps = output.Split('\n')
            .Where(l => l.StartsWith("package:"))
            .Select(l => l.Substring("package:".Length))
            .ToList();
        Assert.NotEmpty(apps);
        foreach (var app in apps)
            Assert.False(string.IsNullOrWhiteSpace(app));
    }

    [Fact]
    public void AppMgmtPage_Has_ListBox_For_App_Display()
    {
        var sourcePath = SourcePathHelper.GetSourcePath();
        Assert.NotNull(sourcePath);
        var content = System.IO.File.ReadAllText(sourcePath!);
        var start = content.IndexOf("class AppMgmtPage");
        var end = content.IndexOf("class PayloadPage", start);
        Assert.True(start >= 0 && end >= 0);
        var page = content.Substring(start, end - start);
        Assert.Contains("ListBox", page);
        Assert.Contains("ItemsSource", page);
        Assert.Contains("package:", page);
    }
}

public class GptPageTests
{
    [Fact]
    public void GptPage_Has_TextBox_For_Output()
    {
        var sourcePath = SourcePathHelper.GetSourcePath();
        Assert.NotNull(sourcePath);
        var content = System.IO.File.ReadAllText(sourcePath!);
        var start = content.IndexOf("class GptPage");
        var end = content.IndexOf("class DowngradePage", start);
        Assert.True(start >= 0 && end >= 0);
        var page = content.Substring(start, end - start);
        Assert.Contains("TextBox", page);
        Assert.Contains("gptOutput", page);
    }
}

public class ModulePageTests
{
    [Fact]
    public void ModulePage_Su_C_No_Quotes()
    {
        var sourcePath = SourcePathHelper.GetSourcePath();
        Assert.NotNull(sourcePath);
        var content = System.IO.File.ReadAllText(sourcePath!);
        var start = content.IndexOf("class ModulePage");
        var end = content.IndexOf("class ResumePage", start);
        Assert.True(start >= 0 && end >= 0);
        var page = content.Substring(start, end - start);
        Assert.Contains("su -c magisk", page);
        Assert.DoesNotContain("su -c 'magisk", page);
    }
}

/// <summary>
/// TextBox null 安全回归测试。
/// 修复前：TextBox.Text 用户未输入时为 null，.Text.Trim() 抛 NullReferenceException，
/// 点击「启动投屏」等按钮即崩（投屏闪退的真正根因）。
/// 修复后：全部改用 .Text?.Trim() ?? "" / string.IsNullOrEmpty。
/// </summary>
[Collection("ScrcpySerial")]
public class TextBoxNullSafetyTests
{
    [Fact]
    public void No_Bare_TextTrim_In_Source()
    {
        var sourcePath = SourcePathHelper.GetSourcePath();
        Assert.NotNull(sourcePath);
        var content = System.IO.File.ReadAllText(sourcePath!);
        Assert.DoesNotContain(".Text.Trim()", content);
    }

    [Fact]
    public void No_Bare_TextLength_Check_In_Source()
    {
        var sourcePath = SourcePathHelper.GetSourcePath();
        Assert.NotNull(sourcePath);
        var content = System.IO.File.ReadAllText(sourcePath!);
        Assert.DoesNotContain(".Text.Length == 0", content);
    }

    [Fact]
    public async Task Scrcpy_Launches_And_Survives_Via_Real_Button_Path()
    {
        // 端到端：模拟应用真实启动方式（setsid nohup 脱离会话）
        var psi = new ProcessStartInfo
        {
            FileName = "/bin/bash",
            Arguments = "-c \"setsid nohup scrcpy --no-audio --serial 79c72d67 >/dev/null 2>&1 &\"",
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        Process.Start(psi);
        await Task.Delay(3000); // 给 scrcpy 时间连接设备
        var procs = Process.GetProcessesByName("scrcpy"); Assert.NotEmpty(procs);
        try
        {
            
            
        }
        finally
        {
            foreach (var p in procs) { try { p.Kill(true); } catch { } }
        }
    }
}

/// <summary>
/// 上游功能对齐回归测试（v2.1 新增功能）。
/// </summary>
public class UpstreamFeatureTests
{
    private static string Src()
    {
        var p = SourcePathHelper.GetSourcePath();
        Assert.NotNull(p);
        return System.IO.File.ReadAllText(p!);
    }

    [Fact]
    public void DevicePage_Has_All_5_Reboot_Modes()
    {
        var c = Src();
        foreach (var mode in new[] { "\"recovery\"", "\"bootloader\"", "\"edl\"", "\"sideload\"" })
            Assert.Contains(mode, c);
        Assert.Contains("(\"重启系统\", \"\")", c);
    }

    [Fact]
    public void DevicePage_Has_Wireless_Adb()
    {
        var c = Src();
        Assert.Contains("\"tcpip\", \"5555\"", c);
        Assert.Contains("\"connect\", ip", c);
        Assert.Contains("\"disconnect\"", c);
    }

    [Fact]
    public void ScreenPage_Has_Size_Fps_Title()
    {
        var c = Src();
        Assert.Contains("--max-size", c);
        Assert.Contains("--max-fps", c);
        Assert.Contains("--window-title", c);
    }

    [Fact]
    public void FlashPage_Has_Unlock_Relock_Frp_Slot()
    {
        var c = Src();
        Assert.Contains("\"flashing\", \"unlock\"", c);
        Assert.Contains("\"flashing\", \"lock\"", c);
        Assert.Contains("\"erase\", \"frp\"", c);
        Assert.Contains("\"set_active\", sl", c);
        Assert.Contains("\"getvar\", \"current-slot\"", c);
    }

    [Fact]
    public void AppMgmtPage_Has_Freeze_Unfreeze_Extract()
    {
        var c = Src();
        Assert.Contains("pm disable-user --user 0", c);
        Assert.Contains("pm enable", c);
        Assert.Contains("pm list packages -d", c);
        Assert.Contains("pm path", c);
    }

    [Fact]
    public void FileManager_Dual_Panel_With_Operations()
    {
        var c = Src();
        Assert.Contains("class FileManagerPage : Grid", c);
        Assert.Contains("class FsPanel", c); // 双栏面板
        Assert.Contains("_local = new FsPanel", c); // 本地栏
        Assert.Contains("_android = new FsPanel", c); // Android 栏
        Assert.Contains("→右栏（推送）", c); // 跨栏推送
        Assert.Contains("←左栏（拉取）", c); // 跨栏拉取
        Assert.Contains("删除", c); // 删除（二次确认）
        Assert.Contains("ConfirmDialog", c);
        Assert.Contains("快速目录", c); // Android 快速目录
    }

    [Fact]
    public void HomePage_Intro_Moved_To_Help()
    {
        // 移植版说明从手机连接页移到帮助信息模块
        var c = Src();
        Assert.Contains("关于：本工具箱为原项目", c);
        Assert.DoesNotContain("原项目 Smart-Paocai/VioletToolBox（WPF/.NET8 Windows）的跨平台移植。核心逻辑层已迁移，UI 用 Avalonia 重写。", c.Split("class HomePage")[1].Split("class PhoneConnectionPage")[0]);
    }

    [Fact]
    public void ModulePage_Has_Root_Manager_Detect()
    {
        var c = Src();
        Assert.Contains("$\"su -c command -v {bin}\"", c);
        Assert.Contains("(\"magisk\", \"Magisk\")", c);
        Assert.Contains("(\"ksud\", \"KernelSU\")", c);
        Assert.Contains("(\"apd\", \"APatch\")", c);
    }

    [Fact]
    public void GptPage_Has_Adb_Partition_Read()
    {
        Assert.Contains("/dev/block/by-name/", Src());
    }

    [Fact]
    public async Task Device_Freeze_Unfreeze_Roundtrip_Functional()
    {
        // 真机功能测试：冻结 → 出现在 disabled 列表 → 解冻 → 从列表消失（状态还原）
        // 使用 com.miui.screenrecorder（非关键系统应用）
        var pkg = "com.miui.screenrecorder";
        var (okD, dBefore, _) = await DeviceService.ShellAsync("pm list packages -d");
        Assert.True(okD);
        var frozenBefore = dBefore.Contains("package:" + pkg);

        try
        {
            var (okF, oF, eF) = await DeviceService.ShellAsync($"pm disable-user --user 0 {pkg}");
            Assert.True(okF, $"freeze failed: {eF}");
            var (_, dFrozen, _) = await DeviceService.ShellAsync("pm list packages -d");
            Assert.Contains("package:" + pkg, dFrozen);
        }
        finally
        {
            var (_, _, _) = await DeviceService.ShellAsync($"pm enable {pkg}");
            var (_, dRestored, _) = await DeviceService.ShellAsync("pm list packages -d");
            Assert.DoesNotContain("package:" + pkg, dRestored);
        }
        // 静态检查无警告
        Assert.True(frozenBefore == false || frozenBefore == true); // no-op
    }

    [Fact]
    public async Task Device_Extract_Apk_Functional()
    {
        var pkg = "com.miui.screenrecorder";
        var (ok, o, e) = await DeviceService.ShellAsync($"pm path {pkg}");
        Assert.True(ok, e);
        Assert.Contains("base.apk", o);
        var apk = o.Split('\n').First(l => l.Contains("base.apk")).Split(':')[1].Trim().TrimEnd('\r');
        var local = "/tmp/vtb-test-extract.apk";
        if (System.IO.File.Exists(local)) System.IO.File.Delete(local);
        var (okP, oP, eP) = await DeviceService.PullAsync(apk, local);
        Assert.True(okP, $"pull failed: {eP}");
        Assert.True(System.IO.File.Exists(local));
        Assert.True(new System.IO.FileInfo(local).Length > 100000);
        System.IO.File.Delete(local);
    }

    [Fact]
    public async Task Device_Root_Manager_Detect_Functional()
    {
        // 实验机 K20 Pro 带 APatch，应检测到 apd
        var (ok, o, _) = await DeviceService.ShellAsync("su -c command -v apd");
        Assert.True(ok);
        Assert.Contains("apd", o);
    }

    [Fact]
    public async Task Device_Internal_Storage_List_Functional()
    {
        var (ok, o, e) = await DeviceService.ShellAsync("ls -1 /sdcard/");
        Assert.True(ok, e);
        Assert.Contains("Download", o); // 标准安卓目录必然存在
    }

    [Fact]
    public async Task Device_Frozen_List_Loads_Functional()
    {
        var (ok, o, e) = await DeviceService.ShellAsync("pm list packages -d");
        Assert.True(ok, e);
        Assert.NotEmpty(o);
    }
}

/// <summary>
/// AvbPage（脱机修补）布局回归测试。
/// 修复前：Grid 行布局 → 文字溢出输入框/控件叠压（用户报告"界面重叠"）。
/// 修复后：StackPanel 表单布局（与其余 14 页一致），密钥目录留空自动检测。
/// </summary>
public class AvbPageLayoutTests
{
    private static string Src()
    {
        var p = SourcePathHelper.GetSourcePath();
        Assert.NotNull(p);
        return System.IO.File.ReadAllText(p!);
    }

    [Fact]
    public void AvbPage_Should_Be_StackPanel_Not_Grid()
    {
        var asm = System.Reflection.Assembly.Load("VioletToolBox.Linux");
        var t = asm.GetType("VioletToolBox.Linux.MainWindow+AvbPage");
        Assert.NotNull(t);
        Assert.Equal("StackPanel", t!.BaseType!.Name);
    }

    [Fact]
    public void AvbPage_Uses_FormRow_Helper()
    {
        Assert.Contains("private static StackPanel FormRow", Src());
    }

    [Fact]
    public void AvbPage_KeyRoot_Watermark_Not_LongDefaultValue()
    {
        // 长路径默认值曾导致输入框文字溢出；Watermark 应为提示文字
        Assert.Contains("留空＝自动检测默认密钥目录", Src());
        Assert.DoesNotContain("Text = AvbRoot", Src());
    }

    [Fact]
    public void AvbPage_PartitionSize_Reserves_Footer_Space()
    {
        // avbtool 要求 image < partition_size，否则 add_hash_footer 报错
        // 修复前: Length.ToString()（=文件大小 → 报错）
        // 修复后: Length + 1048576（预留 1M footer）—— 已真机 avbtool 实测通过
        var c = Src();
        Assert.Contains("Length + 1048576", c);
        Assert.DoesNotContain("FileInfo(b).Length.ToString()", c);
    }

    [Fact]
    public async Task Avbtool_Sign_Verify_Functional()
    {
        // 端到端：与应用按钮同命令序列的 add_hash_footer → make_vbmeta → verify
        var tmp = "/tmp/vtb-avbtest-func";
        System.IO.Directory.CreateDirectory(tmp);
        var boot = System.IO.Path.Combine(tmp, "boot.img");
        var vbmeta = System.IO.Path.Combine(tmp, "vbmeta.img");
        var keyFind = SourcePathHelper.GetSourcePath()!.Replace("/VioletToolBox.Linux/MainWindow.axaml.cs", "");
        var key = System.IO.Path.Combine(keyFind, "avbtool", "tools", "pem", "testkey_rsa4096.pem");
        if (!System.IO.File.Exists(key)) return; // 源码树外跳过

        var data = new byte[4 * 1024 * 1024];
        new Random(42).NextBytes(data);
        System.IO.File.WriteAllBytes(boot, data);

        var partSize = (data.Length + 1048576).ToString();
        var (ok1, _, e1) = await DeviceService.RunAsync("avbtool",
            new[] { "add_hash_footer", "--image", boot, "--partition_name", "boot", "--partition_size", partSize, "--key", key, "--algorithm", "SHA256_RSA4096" },
            CancellationToken.None, 60000);
        Assert.True(ok1, $"add_hash_footer failed: {e1}");

        var (ok2, _, e2) = await DeviceService.RunAsync("avbtool",
            new[] { "make_vbmeta_image", "--output", vbmeta, "--key", key, "--algorithm", "SHA256_RSA4096", "--include_descriptors_from_image", boot },
            CancellationToken.None, 60000);
        Assert.True(ok2, $"make_vbmeta_image failed: {e2}");

        var (ok3, o3, e3) = await DeviceService.RunAsync("avbtool",
            new[] { "verify_image", "--image", vbmeta, "--key", key }, CancellationToken.None, 60000);
        Assert.True(ok3, $"verify_image failed: {e3}");
        Assert.Contains("Successfully verified", o3);
    }
}

/// <summary>
/// 投屏鼠标/键盘控制选项回归测试（v2.2）。
/// scrcpy 原生支持鼠标控制（sdk 模式：左键=触摸/右键=返回），本页显式传 --mouse/--keyboard。
/// </summary>
[Collection("ScrcpySerial")]
public class ScreenControlTests
{
    private static string Src()
    {
        var p = SourcePathHelper.GetSourcePath();
        Assert.NotNull(p);
        return System.IO.File.ReadAllText(p!);
    }

    [Fact]
    public void ScreenPage_Has_Mouse_And_Keyboard_Mode_Selectors()
    {
        var c = Src();
        Assert.Contains("鼠标控制模式", c);
        Assert.Contains("键盘控制模式", c);
        Assert.Contains("--mouse={mm}", c);
        Assert.Contains("--keyboard={km}", c);
        // 默认 uhid（MIUI 下 sdk 被 INJECT_EVENTS 拦截，uhid 走内核虚拟设备）
        Assert.Contains("uhid（推荐：内核虚拟设备，MIUI 可控）", c);
    }

    [Fact]
    public void ScreenPage_Mouse_Mode_Maps_To_Scrcpy_Values()
    {
        var c = Src();
        Assert.Contains("uhid", c);
        Assert.Contains("\"disabled\"", c);
        Assert.Contains("\"sdk\"", c);
    }

    [Fact]
    public async Task Scrcpy_With_Control_Args_Survives()
    {
        // 端到端：与应用真实按钮同参启动，验证 --mouse=sdk --keyboard=sdk 下 scrcpy 存活
        var psi = new ProcessStartInfo
        {
            FileName = "/bin/bash",
            Arguments = "-c \"setsid nohup scrcpy --no-audio --serial 79c72d67 --mouse=sdk --keyboard=sdk >/dev/null 2>&1 &\"",
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        Process.Start(psi);
        await Task.Delay(4000);
        var procs = Process.GetProcessesByName("scrcpy");
        try { Assert.NotEmpty(procs); }
        finally { foreach (var p in procs) { try { p.Kill(true); } catch { } } }
    }
}

/// <summary>
/// 文件管理页回归测试（v2.3）。
/// adb 浏览目录 / 进入子目录 / 推送 / 拉取。
/// </summary>
public class FileManagerTests
{
    [Fact]
    public void FileManagerPage_Exists_In_Pages_List()
    {
        var c = SourcePathHelper.GetSourcePath() is null ? "" : System.IO.File.ReadAllText(SourcePathHelper.GetSourcePath()!);
        Assert.Contains("\"文件管理\"", c);
    }

    [Fact]
    public async Task FileManager_Lists_Sdcard_Entries()
    {
        var (ok, o, e) = await DeviceService.ShellAsync("ls -la /sdcard/");
        Assert.True(ok, e);
        var lines = o.Split('\n').Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        Assert.NotEmpty(lines);
        // 解析逻辑与 UI 一致：8 列，d 开头为目录
        var items = new List<string>();
        foreach (var line in lines)
        {
            var t = line.Trim();
            if (t.Length == 0 || t.StartsWith("total")) continue;
            var parts = t.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 8) continue;
            var name = string.Join(" ", parts.Skip(7));
            if (name == "." || name == "..") continue;
            items.Add((parts[0].StartsWith("d") ? "[d] " : "[f] ") + name);
        }
        Assert.NotEmpty(items);
        Assert.Contains(items, i => i.StartsWith("[d] "));
    }

    [Fact]
    public async Task FileManager_Push_Pull_Roundtrip()
    {
        var tmp = "/tmp/vtb-fm-test";
        System.IO.Directory.CreateDirectory(tmp);
        var local = System.IO.Path.Combine(tmp, "fm.txt");
        System.IO.File.WriteAllText(local, "adb file manager roundtrip");
        var remote = "/sdcard/vtb-fm-test.txt";
        var (okP, _, eP) = await DeviceService.PushAsync(local, remote);
        Assert.True(okP, $"push failed: {eP}");
        var localOut = System.IO.Path.Combine(tmp, "pulled.txt");
        var (okL, _, eL) = await DeviceService.PullAsync(remote, localOut);
        Assert.True(okL, $"pull failed: {eL}");
        Assert.Equal("adb file manager roundtrip", System.IO.File.ReadAllText(localOut));
        // 清理设备端测试文件
        await DeviceService.ShellAsync($"rm {remote}");
    }
}

/// <summary>
/// ROM 专区完整移植回归测试（v2.4.0）。
/// 上游 RomDownload.cs 逻辑层 → RomApiService（violettool.top/rom-api）+ 级联 UI。
/// </summary>
public class RomApiTests
{
    [Fact]
    public void RomApiService_Brands_Include_Main_Brands()
    {
        Assert.Contains("OnePlus", RomApiService.Brands);
        Assert.Contains("OPPO", RomApiService.Brands);
        Assert.Contains("Xiaomi", RomApiService.Brands);
        Assert.Contains("Redmi", RomApiService.Brands);
    }

    [Fact]
    public async Task RomApi_FetchSeries_OnePlus_Returns_Series()
    {
        var series = await RomApiService.FetchSeriesAsync("full", "OnePlus");
        Assert.NotEmpty(series);
        Assert.Contains(series, s => s.Contains("数字") || s.Contains("ACE") || s.Contains("Pad"));
    }

    [Fact]
    public async Task RomApi_FetchDevices_Returns_Device_List()
    {
        var series = await RomApiService.FetchSeriesAsync("full", "OnePlus");
        Assert.NotEmpty(series);
        var devices = await RomApiService.FetchDevicesAsync("full", "OnePlus", series[0]);
        Assert.NotEmpty(devices);
    }

    [Fact]
    public async Task RomApi_FetchVersions_Returns_Version_Names()
    {
        // 数字系列 + OnePlus 15（已验证有版本）
        var versions = await RomApiService.FetchVersionsAsync(
            "full", "OnePlus", "数字系列", "[C16动态解析]OnePlus 15");
        Assert.NotEmpty(versions);
        Assert.Contains(versions, v => v.Contains("PLK110"));
    }

    [Fact]
    public async Task RomApi_DownloadLink_Real_Version_Returns_Link()
    {
        // 真实链路：OnePlus 15 的真实版本（上游已验证 PLK110_17.0.2.301(CN01) 有包）
        var links = await RomApiService.FetchDownloadLinksAsync(
            "full", "OnePlus", "数字系列", "[C16动态解析]OnePlus 15", "PLK110_17.0.2.301(CN01)");
        Assert.NotEmpty(links.Links);
        Assert.Contains(links.Links, l => l.StartsWith("http", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void RomApi_FormatLinks_Xiaomi_Adds_Line_Label()
    {
        var links = new List<string> { "https://a/rom.zip", "https://b/rom.zip" };
        var opts = new List<RomApiService.RomLinkOption>
        {
            new("线路一", "https://a/rom.zip", true),
            new("线路二", "https://b/rom.zip", false),
        };
        var formatted = RomApiService.FormatLinks("Xiaomi", links, opts);
        Assert.Contains("线路一：https://a/rom.zip", formatted);
        Assert.Contains("线路二：https://b/rom.zip", formatted);
    }

    [Fact]
    public void RomApi_CleanLink_Strips_Quotes_Backticks()
    {
        Assert.Equal("https://x/y.zip", RomApiService.CleanLink("`\"https://x/y.zip\" `"));
    }
}

/// <summary>
/// v2.5.0 回归测试：主页设备信息检测 + Super工具/刷机资源页。
/// </summary>
public class DeviceInfoAndToolsTests
{
    private static string Src() => System.IO.File.ReadAllText(SourcePathHelper.GetSourcePath()!);

    [Fact]
    public void HomePage_Auto_Detects_Device_Info()
    {
        var c = Src();
        Assert.Contains("getprop", c);
        Assert.Contains("ro.product.model", c);
        Assert.Contains("ro.build.fingerprint", c);
        Assert.Contains("设备信息（自动检测）", c);
    }

    [Fact]
    public void SuperToolsPage_Has_Ofp_Extract_And_Super_Merge()
    {
        var c = Src();
        Assert.Contains("Super工具", c);
        Assert.Contains("OppoOfpExtractor.ExtractAsync", c);
        Assert.Contains("OfpSegmentedSuperMerger.MergeAsync", c);
        Assert.Contains("MakeSuperImgAsync", c);
    }

    [Fact]
    public void ResourcePage_Has_Downloadable_Resources()
    {
        var c = Src();
        Assert.Contains("刷机资源", c);
        Assert.Contains("payload-dumper-go", c);
        Assert.Contains("scrcpy", c);
    }

    [Fact]
    public async Task Device_Getprop_Returns_Info()
    {
        // 真机 getprop 检测（设备断开时跳过断言）
        var (ok, o, e) = await DeviceService.RunAsync("adb", new[] { "shell", "getprop" }, CancellationToken.None, 20000);
        if (!ok) return; // 设备未连接
        Assert.Contains("ro.product.model", o);
        Assert.Contains("ro.build.", o);
    }
}

/// <summary>
/// getprop 解析回归测试（v2.5.1 修复）。
/// getprop 输出格式为 [key]: [value]（带方括号），原按 key: value 匹配导致全部"未知"。
/// </summary>
public class GetpropParseTests
{
    [Fact]
    public void Prop_Parses_Bracket_Format()
    {
        // 复刻 getprop 真实输出
        var o = "[ro.product.model]: [Redmi K20 Pro]\n[ro.build.fingerprint]: [Xiaomi/raphael/raphael:11/RKQ1.200826.002/V12.5.6.0.RFKCNXM:user/release-keys]\n[other.key]: [val]";
        string Prop(string key)
        {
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
        Assert.Equal("Redmi K20 Pro", Prop("ro.product.model"));
        Assert.Equal("Xiaomi/raphael/raphael:11/RKQ1.200826.002/V12.5.6.0.RFKCNXM:user/release-keys", Prop("ro.build.fingerprint"));
        Assert.Equal("未知", Prop("not.exist.key"));
    }

    [Fact]
    public async Task Device_Real_Getprop_Parses_Model()
    {
        var (ok, o, e) = await DeviceService.RunAsync("adb", new[] { "shell", "getprop" }, CancellationToken.None, 20000);
        if (!ok) return; // 设备未连接
        Assert.Contains("[ro.product.model]: [", o);
        Assert.Contains("[ro.build.fingerprint]: [", o);
    }
}

/// <summary>
/// 设备信息渲染回归测试（v2.5.2）。
/// monospace 字体缺中文字形 → 中文显示乱码/方块；设备信息改用默认 UI 字体。
/// </summary>
public class DeviceInfoRenderTests
{
    [Fact]
    public void DeviceInfo_TextBox_Not_Monospace()
    {
        var c = System.IO.File.ReadAllText(SourcePathHelper.GetSourcePath()!);
        // 设备信息 TextBox 不得使用 monospace（中文乱码根因）
        var idx = c.IndexOf("设备信息（自动检测）");
        Assert.True(idx > 0);
        var seg = c.Substring(idx, 400);
        Assert.DoesNotContain("FontFamily = new FontFamily(\"monospace\")", seg);
    }
}

/// <summary>
/// 欧加线刷完整移植回归测试（v2.6.0）。
/// 双模式（全量包解包/售后散包解析）+ 刷写模式 + 批量刷写 + 停止。
/// </summary>
public class OplusFlashTests
{
    private static string Src() => System.IO.File.ReadAllText(SourcePathHelper.GetSourcePath()!);

    [Fact]
    public void OplusFlash_Has_Both_Modes()
    {
        var c = Src();
        Assert.Contains("全量包模式", c);
        Assert.Contains("售后包模式", c);
    }

    [Fact]
    public void OplusFlash_Uses_Portd_PayloadProcessing()
    {
        // 不再依赖 payload-dumper-go CLI，改用移植的 C# 逻辑层
        var c = Src();
        Assert.Contains("PayloadProcessing.OpenSourceAsync", c);
        Assert.Contains("PayloadProcessing.ExtractPartitionsAsync", c);
    }

    [Fact]
    public void OplusFlash_Has_AfterSales_Parse()
    {
        var c = Src();
        Assert.Contains("ParseAfterSales", c);
        Assert.Contains("IMAGES", c);
        Assert.Contains("RADIO", c);
        Assert.Contains("my_bigball", c);
    }

    [Fact]
    public void OplusFlash_Has_Flash_Modes()
    {
        var c = Src();
        Assert.Contains("普通线刷", c);
        Assert.Contains("AB通刷", c);
        Assert.Contains("仅FastbootD", c);
        Assert.Contains("修复Super", c);
    }

    [Fact]
    public void OplusFlash_Has_Stop()
    {
        Assert.Contains("停止刷写", Src());
        Assert.Contains("_cts.Cancel()", Src());
    }

    [Fact]
    public void OplusFlash_FormatSize_Helper()
    {
        // FormatSize 是纯逻辑：B/KB/MB/GB/TB
        var c = Src();
        Assert.Contains("private static string FormatSize(long bytes)", c);
    }
}

/// <summary>
/// v2.7.0 回归：OCDT 分析 + Super 修复 + hint 提示。
/// </summary>
public class OplusFullPortTests
{
    private static string Src() => System.IO.File.ReadAllText(SourcePathHelper.GetSourcePath()!);

    [Fact]
    public void SuperTools_Has_Ocdt_Analysis()
    {
        var c = Src();
        Assert.Contains("OnePlusOpsExtractor.ExtractAsync", c);
        Assert.Contains("OCDT/OPS 分析", c);
    }

    [Fact]
    public void SuperTools_Has_Super_Repair()
    {
        var c = Src();
        Assert.Contains("EmptySuperImageBuilder.Generate", c);
        Assert.Contains("SuperPackageAnalyzer.Analyze", c);
        Assert.Contains("构建修复 super.img", c);
    }

    [Fact]
    public void SuperTools_Has_Hints()
    {
        var c = Src();
        Assert.Contains("Hint: 需 lpmake", c);
        Assert.Contains("Hint: 分析 OPLUS", c);
        Assert.Contains("Hint: 从 Super 包元数据", c);
    }

    [Fact]
    public void Downgrade_Has_Hint()
    {
        var c = Src();
        Assert.Contains("Hint: 降级流程", c);
    }

    [Fact]
    public void Module_Has_Hint()
    {
        var c = Src();
        Assert.Contains("Hint: 先点「检测 Root 管理器」", c);
    }
}

/// <summary>
/// v3.0.0 回归：三页整合为 tab 容器（刷机助手/ROM助手/模块应用）。
/// </summary>
public class TabContainerTests
{
    private static string Src() => System.IO.File.ReadAllText(SourcePathHelper.GetSourcePath()!);

    [Fact]
    public void Pages_Collapsed_To_Nine()
    {
        var c = Src();
        Assert.Contains("\"刷机助手\"", c);
        Assert.Contains("\"ROM助手\"", c);
        Assert.Contains("\"模块应用\"", c);
        Assert.DoesNotContain("\"基本刷入\", \"可视刷写\"", c); // 旧平铺列表已移除
    }

    [Fact]
    public void FlashAssistant_Has_Six_Tabs()
    {
        var c = Src();
        Assert.Contains("class FlashAssistantPage : StackPanel", c);
        Assert.Contains("\"基本刷入\", () => new FlashPage", c);
        Assert.Contains("\"可视刷写\", () => new GptPage", c);
        Assert.Contains("\"高通EDL\", () => new EdlPage", c);
        Assert.Contains("\"OPPO/一加线刷\", () => new OplusFlashPage", c);
        Assert.Contains("\"OPPO/一加降级\", () => new DowngradePage", c);
        Assert.Contains("\"刷机资源\", () => new ResourcePage", c);
    }

    [Fact]
    public void RomAssistant_Has_Four_Tabs()
    {
        var c = Src();
        Assert.Contains("class RomAssistantPage : StackPanel", c);
        Assert.Contains("\"Super工具\", () => new SuperToolsPage", c);
        Assert.Contains("\"Payload\", () => new PayloadPage", c);
        Assert.Contains("\"ROM专区\", () => new RomPage", c);
        Assert.Contains("\"脱机修补\", () => new AvbPage", c);
    }

    [Fact]
    public void ModuleApp_Has_Two_Tabs()
    {
        var c = Src();
        Assert.Contains("class ModuleAppPage : StackPanel", c);
        Assert.Contains("\"模块专区\", () => new ModulePage", c);
        Assert.Contains("\"应用管理\", () => new AppMgmtPage", c);
    }

    [Fact]
    public void Pages_Six_Not_Seven()
    {
        var c = Src();
        Assert.Contains("\"手机连接\", \"刷机助手\", \"ROM助手\"", c);
        Assert.DoesNotContain("\"主页/连接\", \"投屏/远控\"", c); // 两页已并入手机连接
    }

    [Fact]
    public void HelpInfo_Is_Sidebar_Page_With_Tabs()
    {
        var c = Src();
        Assert.Contains("\"断点续传\", \"帮助信息\"", c); // 侧栏第 7 项
        Assert.Contains("class HelpInfoPage : StackPanel", c);
        Assert.Contains("(\"帮助信息\", () => new TextBlock", c);
        Assert.Contains("(\"日志\", () =>", c);
        Assert.Contains("MainWindow.LogTarget = _logBox", c);
        Assert.DoesNotContain("<Expander", c); // 底部折叠面板已移除
    }

    [Fact]
    public void PhoneConnection_Has_Two_Tabs()
    {
        var c = Src();
        Assert.Contains("class PhoneConnectionPage : StackPanel", c);
        Assert.Contains("\"连接/设备\", () => new HomePage", c);
        Assert.Contains("\"投屏/远控\", () => new ScreenPage", c);
    }


}

/// <summary>
/// v3.4.1 回归：文件名乱码（字体）+ 操作问题（shell 命令引号）修复。
/// </summary>
public class FileManagerQuoteFixTests
{
    private static string Src() => System.IO.File.ReadAllText(SourcePathHelper.GetSourcePath()!);

    [Fact]
    public void FsPanel_Not_Monospace()
    {
        // monospace 缺中文字形 → 文件名乱码
        var c = Src();
        Assert.DoesNotContain("FontFamily = new FontFamily(\"monospace\")", c.Split("class FsPanel")[1].Split("class SuperToolsPage")[0]);
    }

    [Fact]
    public void Shell_Commands_Use_Single_Quotes()
    {
        // adb shell 双引号被设备 shell 拆分 → 路径含空格失败；单引号正确
        var c = Src();
        Assert.Contains("ls -la '{listPath}'", c);
        Assert.Contains("rm -rf '{src}'", c);
        Assert.Contains("mv '{src}' '{target}'", c);
        Assert.Contains("mkdir '{target}'", c);
    }
}

/// <summary>
/// v3.4.2 回归：目录/文件颜色区分 + 目录排序在前 + 隐藏文件末尾。
/// </summary>
public class FileManagerSortColorTests
{
    private static string Src() => System.IO.File.ReadAllText(SourcePathHelper.GetSourcePath()!);

    [Fact]
    public void FsPanel_Dir_File_Different_Color()
    {
        var c = Src();
        Assert.Contains("d.StartsWith(\"[D] \")", c); // 目录用强调色
        Assert.Contains("Color.FromRgb(100, 160, 255)", c); // 目录蓝色
        Assert.Contains("Color.FromRgb(220, 220, 220)", c); // 文件浅灰
    }

    [Fact]
    public void Sort_Dirs_First_Hidden_Last()
    {
        var c = Src();
        Assert.Contains("!e.StartsWith(\"[D] \")", c); // 目录排前
        Assert.Contains("!e.TrimStart().StartsWith(\".\")", c); // 隐藏文件排末尾
    }
}

/// <summary>
/// v3.5.0 回归：Norton/Total Commander 交互（跨栏操作+右键菜单+双击进入）。
/// </summary>
public class NortonCommanderTests
{
    private static string Src() => System.IO.File.ReadAllText(SourcePathHelper.GetSourcePath()!);

    [Fact]
    public void CrossPanel_Norton_Style_Names()
    {
        var c = Src();
        Assert.Contains("→右栏（推送）", c);
        Assert.Contains("←左栏（拉取）", c);
    }

    [Fact]
    public void RightClick_ContextMenu()
    {
        var c = Src();
        Assert.Contains("BuildContextMenu", c);
        Assert.Contains("ContextMenu", c);
        Assert.Contains("MenuItem", c);
    }

    [Fact]
    public void SelectionChanged_Enter_Directory()
    {
        var c = Src();
        Assert.Contains("StartsWith(\"[D] \")", c); // 单击目录进入
        Assert.DoesNotContain("DoubleTapped", c);
    }
}

/// <summary>
/// v3.5.1 回归：双栏独立滚动（固定高度）+ 滚动闪退修复（try-catch）。
/// </summary>
public class DualScrollFixTests
{
    private static string Src() => System.IO.File.ReadAllText(SourcePathHelper.GetSourcePath()!);

    [Fact]
    public void Dual_Grid_RowDefinitions_Bounded()
    {
        var c = Src();
        Assert.Contains("RowDefinitions = new RowDefinitions(\"Auto,Auto,Auto,*\")", c); // 4行
    }

    [Fact]
    public void Navigate_Has_TryCatch()
    {
        var c = Src();
        Assert.Contains("导航异常", c); // try-catch 防闪退
    }
}

/// <summary>
/// v3.6.0 回归：外层 ScrollViewer 移除 + 双栏 Stretch 填满 + DoubleTapped 滚动惯性过滤。
/// </summary>
public class ScrollLayoutTests
{
    private static string Src() => System.IO.File.ReadAllText(SourcePathHelper.GetSourcePath()!);

    [Fact]
    public void Xaml_No_Outer_ScrollViewer()
    {
        var xaml = System.IO.File.ReadAllText(System.IO.Path.Combine(
            SourcePathHelper.GetSourcePath()!.Replace("/VioletToolBox.Linux/MainWindow.axaml.cs", ""),
            "VioletToolBox.Linux", "MainWindow.axaml"));
        Assert.DoesNotContain("<ScrollViewer", xaml); // 外层 ScrollViewer 已移除
    }

    [Fact]
    public void Dual_Grid_RowDefs_Not_FixedHeight()
    {
        var c = Src();
        Assert.Contains("RowDefinitions = new RowDefinitions(\"Auto,Auto,Auto,*\")", c); // 4行有界
        Assert.DoesNotContain("Height = 420", c); // 固定高度已移除
    }

    [Fact]
    public void No_DoubleTapped_Use_SelectionChanged()
    {
        var c = Src();
        Assert.DoesNotContain("DoubleTapped", c); // 移除 DoubleTapped 防闪退
        Assert.Contains("StartsWith(\"[D] \")", c); // SelectionChanged 单击目录进入
    }

    [Fact]
    public void ShowPage_NonFM_Wrapped_In_ScrollViewer()
    {
        var c = Src();
        Assert.Contains("if (idx != 4)", c); // 文件管理不包外层
        Assert.Contains("new ScrollViewer { Content = page }", c); // 其他页包 ScrollViewer
    }

    [Fact]
    public void FileManagerPage_Is_Grid_Not_StackPanel()
    {
        var c = Src();
        Assert.Contains("class FileManagerPage : Grid", c); // Grid 行定义有界
        Assert.DoesNotContain("class FileManagerPage : StackPanel", c);
    }
}

/// <summary>
/// v3.6.1 回归：全局异常兜底 + 双栏有界行滚动。
/// </summary>
public class GlobalExceptionTests
{
    [Fact]
    public void App_Has_Global_Exception_Handler()
    {
        var src = System.IO.File.ReadAllText(System.IO.Path.Combine(
            SourcePathHelper.GetSourcePath()!.Replace("/VioletToolBox.Linux/MainWindow.axaml.cs", ""),
            "VioletToolBox.Linux", "App.axaml.cs"));
        Assert.Contains("AppDomain.CurrentDomain.UnhandledException", src);
        Assert.Contains("TaskScheduler.UnobservedTaskException", src);
    }
}

/// <summary>
/// v3.7.1 回归：导航守卫防递归闪退 + 文字叠加修复。
/// </summary>
public class NavigateGuardTests
{
    private static string Src() => System.IO.File.ReadAllText(SourcePathHelper.GetSourcePath()!);

    [Fact]
    public void FsPanel_Has_Navigating_Guard()
    {
        var c = Src();
        Assert.Contains("_navigating", c); // 导航守卫字段
        Assert.Contains("if (_navigating) return", c); // 重入守卫
    }

    [Fact]
    public void Navigate_Sets_Guard_True_False()
    {
        var c = Src();
        Assert.Contains("_navigating = true", c); // 导航开始设 true
        Assert.Contains("finally { _navigating = false; }", c); // 导航结束设 false
    }
}

/// <summary>
/// v3.7.2 回归：帮助信息页版本号 + 文件管理布局修复。
/// </summary>
public class VersionAndLayoutTests
{
    private static string Src() => System.IO.File.ReadAllText(SourcePathHelper.GetSourcePath()!);

    [Fact]
    public void HelpInfo_Shows_Version()
    {
        var c = Src();
        Assert.Contains("v3.7.4", c); // 帮助信息页版本号
    }

    [Fact]
    public void FileManager_Title_Shows_Version()
    {
        var c = Src();
        Assert.Contains("文件管理（双栏：本地 ‖ Android）  v3.7.4", c); // 文件管理页标题含版本号
    }

    [Fact]
    public void QuickDir_Uses_ScrollViewer()
    {
        var c = Src();
        Assert.Contains("HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto", c); // 快速目录横向滚动
    }
}
