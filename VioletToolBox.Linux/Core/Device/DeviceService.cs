using System.Diagnostics;
using System.Text;

namespace VioletToolBox.Linux.Device;

/// <summary>
/// Linux 原生 adb / fastboot 进程封装。依赖系统 PATH 中的 android-tools
/// (Manjaro: sudo pacman -S android-tools)。
/// </summary>
public static class DeviceService
{
    public sealed record DeviceInfo(string Serial, string State, string Product);

    public static string AdbPath { get; } = "adb";
    public static string FastbootPath { get; } = "fastboot";

    public static async Task<(bool Ok, string Output, string Error)> RunAsync(
        string fileName, IEnumerable<string> args, CancellationToken ct = default, int timeoutMs = 60000)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);

        using var p = new Process { StartInfo = psi };
        var sbOut = new StringBuilder();
        var sbErr = new StringBuilder();
        p.OutputDataReceived += (_, e) => { if (e.Data != null) sbOut.AppendLine(e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data != null) sbErr.AppendLine(e.Data); };

        p.Start();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();

        var done = p.WaitForExitAsync(ct);
        var timedOut = await Task.WhenAny(done, Task.Delay(timeoutMs, ct)) != done;
        if (!timedOut) await done;
        if (timedOut && !p.HasExited) { try { p.Kill(true); } catch { } }
        // 等待异步输出读取完成
        await Task.Delay(200);

        return (p.ExitCode == 0 && !timedOut, sbOut.ToString(), sbErr.ToString());
    }

    public static async Task<List<DeviceInfo>> GetDevicesAsync(CancellationToken ct = default)
    {
        var (ok, out_, _) = await RunAsync(AdbPath, new[] { "devices" }, ct);
        var list = new List<DeviceInfo>();
        if (!ok) return list;
        foreach (var line in out_.Split('\n'))
        {
            var parts = line.Split('\t', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[0]) && parts[0] != "List")
                list.Add(new DeviceInfo(parts[0], parts[1], ""));
        }
        return list;
    }

    public static Task<(bool, string, string)> RebootAsync(string mode, CancellationToken ct = default)
        => RunAsync(AdbPath, new[] { "reboot", mode }, ct);

    public static Task<(bool, string, string)> FlashAsync(string partition, string image, CancellationToken ct = default)
        => RunAsync(FastbootPath, new[] { "flash", partition, image }, ct, 120000);

    public static Task<(bool, string, string)> EraseAsync(string partition, CancellationToken ct = default)
        => RunAsync(FastbootPath, new[] { "erase", partition }, ct, 120000);

    public static Task<(bool, string, string)> PushAsync(string local, string remote, CancellationToken ct = default)
        => RunAsync(AdbPath, new[] { "push", local, remote }, ct, 300000);

    public static Task<(bool, string, string)> PullAsync(string remote, string local, CancellationToken ct = default)
        => RunAsync(AdbPath, new[] { "pull", remote, local }, ct, 300000);

    public static Task<(bool, string, string)> ShellAsync(string command, CancellationToken ct = default)
        => RunAsync(AdbPath, new[] { "shell", command }, ct, 60000);

    public static Task<(bool, string, string)> GetvarAsync(string variable, CancellationToken ct = default)
        => RunAsync(FastbootPath, new[] { "getvar", variable }, ct);

    /// <summary>检测 adb / fastboot 是否可用。</summary>
    public static async Task<(bool Adb, bool Fastboot)> CheckToolsAsync()
    {
        var (a, _, _) = await RunAsync(AdbPath, new[] { "version" }, CancellationToken.None, 10000);
        var (f, _, _) = await RunAsync(FastbootPath, new[] { "--version" }, CancellationToken.None, 10000);
        return (a, f);
    }
}
