using System.Reflection;
using VioletToolBox.Linux.Avb;
using VioletToolBox.Linux.Payload.Core;
using VioletToolBox.Linux.SuperRepair;
using Yu.Modular.Qualcomm.Firehose.Parsers;
using VioletToolBox.Linux.Device;

namespace VioletToolBox.Tests;

public class CoreLoadTests
{
    private static readonly string[] ExpectedTypes =
    {
        "VioletToolBox.Linux.Avb.NativeAvbRebuilder",
        "VioletToolBox.Linux.Payload.Core.PayloadContext",
        "VioletToolBox.Linux.Payload.Core.PayloadProcessing",
        "SuperFix.Core.SuperPackageAnalyzer",
        "Yu.Modular.Qualcomm.Firehose.Parsers.LpMetadataParser",
        "Yu.Modular.Qualcomm.Firehose.Parsers.Ext4Reader",
        "Yu.Modular.Qualcomm.Firehose.Parsers.ErofsReader",
        "VioletToolBox.Linux.Device.DeviceService",
    };

    [Fact]
    public void Core_Assemblies_Load_All_Expected_Types()
    {
        var asm = Assembly.Load("VioletToolBox.Core");
        var names = asm.GetTypes().Select(t => t.FullName).ToHashSet();
        var missing = ExpectedTypes.Where(n => !names.Contains(n)).ToList();
        Assert.Empty(missing);
    }
}

public class DeviceFunctionalTests
{
    [Fact]
    public async Task Adb_Tool_Is_Available_On_Linux()
    {
        var (adb, _) = await DeviceService.CheckToolsAsync();
        Assert.True(adb, "adb should be available (android-tools installed)");
    }

    [Fact]
    public async Task Fastboot_Tool_Is_Available_On_Linux()
    {
        var (_, fb) = await DeviceService.CheckToolsAsync();
        Assert.True(fb, "fastboot should be available (android-tools installed)");
    }

    [Fact]
    public async Task GetDevices_Returns_List_Without_Crash()
    {
        var devices = await DeviceService.GetDevicesAsync();
        Assert.NotNull(devices);
    }
}
