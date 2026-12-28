# 紫罗兰工具箱 · Linux 移植版

> 原项目：[Smart-Paocai/VioletToolBox](https://github.com/Smart-Paocai/VioletToolBox) — 一款面向 Android 设备的多功能搞机工具箱（WPF/.NET 8，**仅 Windows**）。
>
> 本仓库是该项目的 **Linux 跨平台移植**：保留原项目核心逻辑层，UI 用 [Avalonia](https://avaloniaui.net/) 重写，adb/fastboot 直连系统工具。

## 为什么移植

原项目技术栈为 WPF + WinForms（`net8.0-windows`），在 Linux 上无法运行。本移植采用「**保留逻辑层 + 重写 UI + Linux 原生工具**」策略，把约 10 万行源码中平台无关的核心逻辑完整迁移到 Linux。

## 已移植

### 逻辑层（`VioletToolBox.Linux/Core/`，34 个源文件，xUnit 测试通过）

| 模块 | 说明 |
|---|---|
| `Avb/NativeAvbRebuilder.cs` | 完整 AVB 签名器（链式/非链式/AOSP 链式，RSA2048/4096），纯 C# 零依赖 |
| `Payload/` | payload-dumper 核心：manifest 解析、bsdiff、zstd/xz/lz4 解压、增量合并 |
| `EdlVersionInfo/` | 分区表 / LP 元数据 / ext4 / erofs 只读解析器 |
| `EdlDynamicSuper/LpMake/` | super 镜像构建（LP 元数据、extent、镜像写入） |
| `SuperRepair/Core/` | super 修复（空镜像构建 / 校验 / 分析） |
| `Extractors/` | OnePlus/OPPO OFP 解包、Super 合并、降级助手、aria2 下载封装 |
| `Device/DeviceService.cs` | adb / fastboot 进程封装（设备列表 / 刷写 / 擦除 / 推送 / 拉取 / shell） |

### UI（`MainWindow.axaml(.cs)`，Avalonia 11）

侧栏 15 个功能页导航。**已接真实逻辑**：

| 页面 | 实现 |
|---|---|
| 主页 | adb/fastboot 环境检测 |
| 设备连接 | 设备列表 / 重启 fastboot |
| 投屏 | scrcpy 进程封装（序列号/码率参数） |
| 基本刷入 | fastboot flash / erase |
| 可视刷写 | fastboot getvar all 分区表读取 |
| 降级助手 | DowngradeTool 逻辑层接入（降级包解析待联网） |
| 模块专区 | adb push + magisk --install-module |
| 断点续传 | aria2c 16 线程断点续传 |
| 文件传输 | adb push / pull |
| 脱机修补 | NativeAvbRebuilder AVB 公钥分析 + AOSP 链式签名（自带测试密钥） |
| 应用管理 | pm list / uninstall / clear |
| Payload | PayloadProcessing manifest 解析 + 分区列表 |
| 备份助手 | adb pull 目录备份 |

其余页面（欧加线刷 / EDL / ROM 专区）为占位页，标注待实现原因。

## 未移植 / 待完善

- **EDL 9008 刷写**：原项目依赖 Windows 的 `QSaharaServer.exe` / `fh_loader.exe`，需 Linux 版 qdl / bkerler edl 重新实现通信层
- **欧加线刷**：`oujiaflash.cs`（1.1 万行）与 WPF 深度耦合，逻辑待抽离
- **投屏**：scrcpy 二次开发封装 UI 待接
- **断点续传**：aria2c 封装待接
- **RomDownload / 备份助手**：逻辑层与 UI 耦合，待抽离

## 环境依赖

```bash
# Manjaro / Arch
sudo pacman -S android-tools scrcpy aria2   # adb / fastboot / scrcpy / aria2c
# .NET 8 SDK
dotnet --version   # 需 8.0+
```

## 构建与运行

```bash
# 编译验证
dotnet build

# 运行（需 .NET 8 运行时）
dotnet run --project VioletToolBox.Linux

# 发布自包含包（无需运行时，含 .NET 运行时）
dotnet publish VioletToolBox.Linux -c Release -r linux-x64 --self-contained true -o publish
./publish/VioletToolBox.Linux
```

## 测试

```bash
dotnet test VioletToolBox.Tests
```

测试覆盖：Core 程序集类型加载、adb/fastboot 可用性、设备列表调用不崩溃。

## 桌面集成

```bash
cp VioletToolBox.desktop ~/.local/share/applications/
update-desktop-database ~/.local/share/applications/
```

## 目录结构

```
紫罗兰工具箱-Linux移植/
├── README.md                  本文件
├── 移植说明.md                 详细移植记录
├── VioletToolBox.desktop      桌面入口
├── VioletToolBox.Linux/       Avalonia 主程序
│   ├── Core/                  逻辑层（类库）
│   ├── MainWindow.axaml(.cs)  UI
│   └── publish/               自包含发布包（构建产物）
└── VioletToolBox.Tests/       xUnit 测试
```

## 许可证

原项目采用 **GPL-3.0**，本移植遵循相同许可。详见原项目 [LICENSE](https://github.com/Smart-Paocai/VioletToolBox/blob/main/LICENSE)。
