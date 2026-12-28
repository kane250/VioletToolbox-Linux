using System.IO;
using System.IO.Ports;
using SharpEDL;
using SharpEDL.DataClass;
using PartitionInfo = SharpEDL.DataClass.PartitionInfo;

namespace VioletToolBox.Linux.Edl;

/// <summary>
/// Linux 原生 EDL 9008 服务，用 SharpEDL 跨平台库替代原项目 Windows 的
/// QSaharaServer.exe / fh_loader.exe。需设备进入 9008 模式 + 对应 firehose programmer 文件。
/// </summary>
public sealed class EdlService
{
    private SerialPort? _port;
    private FirehoseServer? _firehose;

    public bool IsConnected => _firehose != null && _port?.IsOpen == true;

    /// <summary>连接设备：打开串口 → Sahara 握手 → 发送 programmer → 建立 Firehose 会话。</summary>
    public void Connect(string portName, string programmerPath, Action<string> log)
    {
        if (string.IsNullOrWhiteSpace(portName))
            throw new ArgumentException("未指定串口（如 /dev/ttyUSB0）");
        if (!File.Exists(programmerPath))
            throw new FileNotFoundException("firehose programmer 文件不存在", programmerPath);

        log($"打开串口 {portName} ...");
        _port = new SerialPort(portName) { BaudRate = 115200, DtrEnable = true, RtsEnable = true };
        _port.Open();
        Thread.Sleep(500);

        log("Sahara 握手 ...");
        var sahara = new SaharaServer(_port);
        sahara.ReadHello();
        sahara.SendHelloResponse(SaharaMode.ImageTxPending, 0, 0);

        log($"发送 programmer: {Path.GetFileName(programmerPath)}");
        long len = new FileInfo(programmerPath).Length;
        var req = new SaharaReadDataRequest { ImageID = 1, Offset = 0, Size = (uint)len };
        using var fs = File.OpenRead(programmerPath);
        sahara.SendProgrammer(req, fs, (uint)len);
        sahara.SendDonePacket();

        log("建立 Firehose 会话 ...");
        _firehose = new FirehoseServer(_port);
        Thread.Sleep(500);
        log("EDL 连接成功");
    }

    /// <summary>读取设备分区表（GPT）。</summary>
    public List<PartitionInfo> ReadGpt(Action<string> log)
    {
        ThrowIfDisconnected();
        log("读取分区表 ...");
        var parts = _firehose!.GetPartitionsFromDevice(true);
        log($"分区表读取完成，共 {parts.Count} 个分区");
        return parts;
    }

    /// <summary>读取分区到文件。</summary>
    public void ReadPartition(PartitionInfo part, string outFile, Action<string> log)
    {
        ThrowIfDisconnected();
        log($"读取分区 {part.Label} → {outFile} ...");
        _firehose!.ReadbackImage(part, File.Create(outFile));
        log($"分区 {part.Label} 读取完成");
    }

    /// <summary>写入分区（自动判断 sparse）。</summary>
    public void WritePartition(PartitionInfo part, string imgFile, Action<string> log)
    {
        ThrowIfDisconnected();
        log($"写入分区 {part.Label} ← {imgFile} ...");
        using var fs = File.OpenRead(imgFile);
        if (part.Sparse) _firehose!.WriteSparseImage(part, fs);
        else _firehose!.WriteUnsparseImage(part, fs);
        log($"分区 {part.Label} 写入完成");
    }

    /// <summary>擦除分区。</summary>
    public void ErasePartition(PartitionInfo part, Action<string> log)
    {
        ThrowIfDisconnected();
        log($"擦除分区 {part.Label} ...");
        _firehose!.ErasePartition(part);
        log($"分区 {part.Label} 擦除完成");
    }

    /// <summary>重启设备。</summary>
    public void Reset(Action<string> log)
    {
        ThrowIfDisconnected();
        log("重启设备 ...");
        _firehose!.ResetDevice(2, null);
    }

    public void Disconnect()
    {
        _firehose = null;
        if (_port != null)
        {
            try { if (_port.IsOpen) _port.Close(); } catch { }
            _port.Dispose();
            _port = null;
        }
    }

    private void ThrowIfDisconnected()
    {
        if (!IsConnected) throw new InvalidOperationException("EDL 未连接，请先连接设备");
    }
}
