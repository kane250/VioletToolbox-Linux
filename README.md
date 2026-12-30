# 紫罗兰工具箱 · Linux 移植版

> 原项目：[Smart-Paocai/VioletToolBox](https://github.com/Smart-Paocai/VioletToolBox) — 一款面向 Android 设备的多功能搞机工具箱（WPF/.NET 8，**仅 Windows**，约 110 项功能）。
>
> 本仓库是该项目的 **Linux 跨平台移植**：核心逻辑层保留，UI 用 [Avalonia](https://avaloniaui.net/) 重写，**全面采用 Linux 原生工具**（avbtool / payload-dumper-go / edl / adb / fastboot / scrcpy / aria2）替代 Windows 专有组件。

## 移植策略

「保留逻辑层 + 重写 UI + Linux 原生工具」三管齐下：

- **逻辑层**：原项目平台无关的 C# 核心（AVB 签名、payload 解包、LP/super 构建、OFP 解包等）完整迁移
- **UI**：Avalonia 11 跨平台，16 个功能页全部接真实逻辑
- **原生工具**：Windows 专有工具（QSaharaServer/fh_loader/内置 avbtool）全部替换为 Linux 原生 CLI

## 功能页（16 页，全部接真实逻辑）

| 页面 | 实现（Linux 原生） |
|---|---|
| 主页 | adb/fastboot 环境检测 |
| 设备连接 | 设备列表 + 5 种快捷重启（系统/Recovery/Fastboot/EDL/Sideload）+ 无线调试（tcpip/connect/disconnect）+ 槽位 |
| 投屏 | scrcpy 封装：鼠标/键盘控制模式（sdk/uhid/disabled）+ 码率/尺寸/帧率/标题 + **自动置顶** |
| 基本刷入 | fastboot flash/erase + 解锁/回锁 Bootloader + FRP 擦除 + 槽位管理 |
| 可视刷写 | fastboot getvar all + ADB 分区表（Root） |
| 欧加线刷 | 完整移植：全量包解包（移植 PayloadProcessing）+ 售后散包解析 + 批量刷写（普通/AB通刷/仅FBD/修复Super） |
| EDL 刷写 | edl（bkerler）原生 CLI：printgpt/r/w/e/reset |
| 降级助手 | DowngradeTool 逻辑层（降级包解析待联网） |
| 模块专区 | Root 管理器自动识别（Magisk/KernelSU/APatch）+ adb push + magisk --install-module |
| 断点续传 | aria2c 16 线程断点续传 |
| 文件传输 | adb push/pull + 批量安装 APK + 读取内部存储 |
| 脱机修补 | avbtool 原生 CLI：info_image 分析 + AOSP 链式签名（boot/recovery/vbmeta） |
| 应用管理 | pm list / 冻结 / 解冻 / 提取 APK / 卸载 / 清数据 |
| Payload | payload-dumper-go：-l 列分区 / -o 解包 |
| 备份助手 | adb pull 目录备份 |
| ROM 专区 | 完整移植：官方目录 API 级联（包类型/品牌/系列/设备/版本）+ 多线路链接 + aria2c 断点续传 |
| Super工具 | OFP/OPS 解包、散包 Super 合并、super.img 制作 |
| 刷机资源 | 常用工具快捷下载（payload-dumper/scrcpy/avbtool/edl） |

## 构建与安装

```bash
# 依赖
sudo pacman -S android-tools scrcpy aria2 payload-dumper-go   # Manjaro/Arch
# EDL 可选：pip install git+https://github.com/bkerler/edl.git

# 构建
dotnet publish VioletToolBox.Linux/VioletToolBox.Linux.csproj -c Release -r linux-x64 --self-contained true -o publish

# 测试（48 项，含真机功能测试）
dotnet test VioletToolBox.Tests/VioletToolBox.Tests.csproj
```

pacman 包：`violettoolbox-linux`（随 Release 附件分发）。

## 投屏鼠标控制说明

scrcpy 原生支持 PC 鼠标控制手机（uhid 模式经内核虚拟输入设备注入，绕开 MIUI 的 INJECT_EVENTS 限制）：

- 左键 = 触摸点击；按住左键拖动 = 滑动；右键 = 返回；中键 = Home；滚轮 = 上下滑动
- 投屏窗口自动 `--always-on-top` 置顶；若仍被遮挡，点击窗口标题栏激活
- 控制模式可选：sdk（系统 API）/ uhid（内核虚拟设备，推荐 MIUI）/ disabled（仅观看）

## 与上游的已知差距

受 Linux 环境限制，以下功能逻辑层已移植但 UI 未接入：OPLUS 云端目录解析（降级助手/欧加线刷全量模式）、OCDT 分析、Super 合并/OFP 解包 UI、OnePlus 自动 Root、刷机资源页。

## 许可证

GPL-3.0（同原项目）。
