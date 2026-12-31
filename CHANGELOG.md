# 变更记录

## v2.2.0（2026-12-29）

### 投屏鼠标控制（本轮重点）
- 确认 scrcpy uhid 模式经内核虚拟输入设备注入，绕开 MIUI「USB 调试（安全设置）」的 INJECT_EVENTS 限制
- 投屏窗口自动 `--always-on-top` 置顶（根因：窗口被遮挡时点击落空，控制看似失效）
- 鼠标/键盘控制模式下拉框（sdk/uhid/disabled），显式传 `--mouse` / `--keyboard`
- 操作说明：左键=触摸、拖动=滑动、右键=返回、中键=Home、滚轮=滑动

### 上游功能对齐（对照 Smart-Paocai/VioletToolBox 逐项补齐）
- 设备连接：5 种快捷重启、无线调试（tcpip/connect/disconnect）
- 基本刷入：解锁/回锁 Bootloader、FRP 擦除、槽位管理（查询/设 A/B）
- 应用管理：冻结/解冻、冻结列表、提取 APK、列表点击填包名
- 文件传输：批量安装 APK、读取内部存储
- 模块专区：Root 管理器自动识别（Magisk/KernelSU/APatch）
- 可视刷写：ADB 模式分区表（Root）

### 稳定性
- 全代码 23 处 `.Text.Trim()` → `.Text?.Trim() ?? ""`（TextBox.Text 为 null 时 NullReferenceException 根治，投屏闪退真根因）
- AvbPage Grid → StackPanel 表单布局（界面重叠根治）
- 16 页全部 StackPanel 布局，Grid 重叠问题清零
- scrcpy 启动改 setsid nohup 脱离会话（输出落盘诊断）

## v2.0.0

### Linux 原生工具全面替代
- AVB 签名/分析：NativeAvbRebuilder（C#）→ avbtool 原生 CLI
- Payload 解包：PayloadProcessing（C#）→ payload-dumper-go
- EDL 9008：SharpEDL（C#）→ edl（bkerler）原生 CLI（含 Python 3.12 ModuleType 兼容补丁）
- 设备操作/投屏/下载：adb / fastboot / scrcpy / aria2（原本即原生）

## v1.x（移植初期）
- Avalonia UI 16 页骨架、逻辑层迁移、pacman 打包、回归测试体系（48 项）

## v2.2.1（2026-12-29）

### 投屏控制根治（真机定位）
- **根因确认**：MIUI 拦截 shell 身份的 sdk 模式注入（INJECT_EVENTS 限制），uhid 模式经内核虚拟输入设备注入可绕过——真机对比验证：sdk 点击无响应、uhid 点击手机响应
- 投屏控制模式默认值 sdk → **uhid**（MIUI 兼容）
- 模式选项重排：uhid（推荐）/ sdk（部分 MIUI 被拦截）/ disabled

## v2.3.0（2026-12-29）

### 文件管理页（新增）
- 基于 adb 的设备文件管理器：浏览目录（ls -la 解析 [d]/[f] 标记）、点击进入子目录、上级目录导航、任意路径跳转
- 推送文件到当前目录（adb push）、拉取选中文件到本地（adb pull）
- 修复 ls -la 解析列数 bug（9 列要求 → 8 列，名称从第 8 列起）
- 52 项测试通过

## v2.3.1（2026-12-29）

### 投屏控制映射修复（真机定位）
- **根因**：选项列表改为 uhid(0)/sdk(1)/disabled(2) 后，模式映射仍是旧逻辑（SelectedIndex==1→uhid），导致默认 uhid(0) 被映射成 sdk——已安装版实际启动 `--mouse=sdk`（被 MIUI 拦截），控制失效
- 修复映射：`0→uhid 1→sdk 2→disabled`，与列表顺序一致
- 真机验证：修复后按钮路径启动参数确认为 `--mouse=uhid --keyboard=uhid`

## v2.4.0（2026-12-30）

### ROM 专区完整移植
- 移植上游 RomDownload.cs 逻辑层 → `Core/Rom/RomApiService.cs`（violettool.top/rom-api 四端点：series/devices/versions/download-link）
- RomPage 重写：完整级联 UI（包类型→品牌→系列→设备→版本→链接列表→aria2c 断点续传下载）
- 小米/红米线路标签输出（FormatLinks 移植）、链接清洗（CleanLink）
- 修复 JsonSerializer 缺 PropertyNameCaseInsensitive 选项 bug（小写 items ↔ Items 不匹配 → 空列表）
- 59 项测试通过（含真实 API 链路：OnePlus 15 真实版本返回真实下载链接）

## v2.5.0（2026-12-30）

### 主页设备信息自动检测
- 设备连接后自动 `adb shell getprop`：型号/品牌/代号/厂商/安卓版本/安全补丁/系统版本/构建指纹/内核版本，展示在主页

### 差距补齐（Super工具/刷机资源页）
- 新增 Super工具页：OFP/OPS 解包（OppoOfpExtractor）、散包 Super 合并（OfpSegmentedSuperMerger）、super.img 制作（SuperMaker）——逻辑层已移植，UI 首次接入
- 新增刷机资源页：payload-dumper-go / scrcpy / avbtool / edl 快捷下载
- 类可见性整理：OppoOfpExtractor / OfpSegmentedSuperMerger / SuperMaker → public + Extractors 命名空间
- 63 项测试通过

## v2.5.1（2026-12-30）

### getprop 解析修复（设备信息全"未知"根因）
- **根因**：`adb shell getprop` 输出格式为 `[key]: [value]`（带方括号），解析按 `key: value` 匹配 → 全部落空显示"未知"
- 修复 Prop()：兼容 `[key]: [value]` 与 `key: value` 两种格式
- 真机验证：型号 Redmi K20 Pro / 品牌 Xiaomi / 代号 raphael / Android 11 / 安全补丁 2021-10-01 全部正确显示
- 65 项测试通过

## v2.6.0（2026-12-30）

### 欧加线刷完整移植
- 双模式：全量包（移植 PayloadProcessing 逻辑层解包，带进度）+ 售后包（散包目录 IMAGES/RADIO 解析，含 my_* 特殊子目录）
- 刷写模式：普通线刷（bootloader→flash→reboot）/ AB通刷 / 仅FastbootD / 修复Super（super.img）
- 批量刷写：全流程一键（重启fastboot→逐分区刷写→重启），分区进度日志
- 停止功能：取消令牌，当前分区完成后终止
- 移除 payload-dumper-go CLI 依赖，改用移植的 C# 逻辑层（与上游同源）
- 72 项测试通过

## v2.7.0（2026-12-30）

### 缺失功能补齐 + 全应用 hint 提示
- Super工具页新增：OCDT/OPS 分析（OnePlusOpsExtractor，逻辑层首次接入）、Super 修复（EmptySuperImageBuilder 空镜像构建）
- 全应用 hint 提示：Super工具（lpmake/OCDT/Super修复三处 hint）、降级助手（降级流程说明）、模块专区（Root 检测提示）
- 降级助手：初始化按钮改为真实检测设备序列号
- 类可见性整理：OnePlusOpsExtractor → public + Extractors 命名空间；SuperRepair 保持 SuperFix.Core（MainWindow using SuperFix.Core）
- 77 项测试通过

## v2.8.0（2026-12-30）

### 功能布局优化（按使用场景聚类重排）
- 刷写类聚拢：基本刷入→可视刷写→欧加线刷→EDL刷写→Super工具→降级助手
- 设备管理聚拢：模块专区→应用管理
- 文件与数据聚拢：文件传输→文件管理→Payload→备份助手
- 下载类聚拢：断点续传→ROM专区→刷机资源
- 工具收尾：脱机修补
- 修正：断点续传（原夹在模块/文件传输间）→ 下载类；应用管理（原在 Payload 前）→ 设备管理；文件管理（原沉底）→ 文件类
- 文件传输页加 hint（区分文件管理）；投屏页标题统一「投屏/远控」
- README 功能表同步重排（18 页全）

## v2.9.0（2026-12-30）

### 文件三页整合
- 「文件传输」「文件管理」「备份助手」整合为统一「文件管理」页（16 页 → 侧栏更紧凑）
- 统一页三区：① 目录浏览（ls -la 进入子目录）② 单文件快捷（push/pull + 批量装 APK）③ 备份（整目录 pull）
- 选中 [f] 文件项自动作为推送/拉取目标；删除 TransferPage / BackupPage 两个旧类
- README 功能表同步（16 页）

## v3.0.0（2026-12-30）

### 三页整合为 tab 容器（16 页 → 10 页）
- 刷机助手（Tab）：基本刷入 / 可视刷写 / EDL刷写 / 欧加线刷
- ROM助手（Tab）：Super工具 / Payload / ROM专区
- 模块应用（Tab）：模块专区 / 应用管理
- 侧栏 16 → 10 页，TabControl 容器页，Avalonia TabItem 切换
- README 功能表同步（10 页）

## v3.1.0（2026-12-30）

### Tab 显示修复 + 结构重组
- **根因**：Avalonia TabControl 程序化创建后整块不渲染（无 tab 条无内容）→ 改用按钮 tab 条 + ContentControl 手动实现
- 刷机助手扩充为 6 tab：基本刷入 / 可视刷写 / EDL刷写 / 欧加线刷 / **降级助手** / **刷机资源**
- ROM助手扩充为 4 tab：Super工具 / Payload / ROM专区 / **脱机修补**
- tab 条横向可滚动（ScrollViewer），解决 6 tab 超窗宽裁切
- 侧栏 10 → 7 页

## v3.2.0（2026-12-30）

### 手机连接整合 + 帮助信息功能项
- 「主页/连接」「投屏/远控」整合为「手机连接」页（tab：连接/设备 + 投屏/远控），侧栏 6 页
- 「帮助信息」从底部折叠面板改为侧栏第 7 功能项（tab：使用帮助 + 日志），XAML Expander 移除
- Log() 改投静态 LogTarget（由帮助信息页日志 tab 创建）
- 84 项测试通过

### 修复（v3.2.1）
- **日志 tab 空内容修复**：LogTarget 启动即初始化（构造函数），HelpInfoPage 构造时接管——日志全程有记录，切到「日志」tab 显示完整历史
- 清理早期残留测试代码（--test-avb 等）

## v3.3.0（2026-12-30）

### 三项改动
- 移植版说明从手机连接页移到帮助信息模块（「关于」段）
- 刷机助手 tab 改名：高通EDL / OPPO/一加线刷 / OPPO/一加降级
- 文件管理重设计（adb explorer 风格）：面包屑导航（路径分段点击回跳）+ 增强列表（[D]/[F] 图标+名称+大小+时间）+ 搜索实时过滤 + 排序（名称/大小/时间）+ 双击进入目录 + 选中操作栏（推送/拉取/备份）+ 本地目录记忆 + 启动自动浏览 /sdcard

### v3.3.1 修复（文件管理模块不可用）
- **推送按钮空操作修复**：之前修编译错误时删掉了推送逻辑，按钮只打日志不做事——现已真正实现 adb push
- **单击目录即进入**：原双击进入不够直觉，改为单击目录直接导航进入
- **ApplyFilter 嵌套 Dispatcher 修复**：Navigate 已在 UI 线程，ApplyFilter 内再 Post 一次可能不执行——改为直接设置 ItemsSource

## v3.4.0（2026-12-30）

### 文件管理重构（ADB Commander 双栏）
- 参照 ADB Commander 规格重构为 Total Commander 式双栏：左栏本地文件系统 / 右栏 Android 文件系统
- 双栏独立导航（路径框 + 上级/前往），Android 侧快速目录（/sdcard/DCIM 等 7 个）
- 操作栏常显（顶部）：上传（本地→Android）/ 下载（Android→本地）/ 删除（二次确认）/ 重命名 / 新建目录
- 真实模态对话框（ConfirmDialog/PromptDialog，TaskCompletionSource 阻塞）
- 本地栏 pathlib 式枚举、Android 栏 adb shell ls -la
- 84 项测试通过

## v3.4.2（2026-12-30）

### 文件管理改进
- 目录/文件不同颜色：目录蓝色（100,160,255），文件浅灰（220,220,220）
- 目录统一排序在前，隐藏文件（. 开头）排末尾
- 88 项测试通过

## v3.4.3（2026-12-30）

### 修复闪退 + 双栏对称滚动 + Android 文件显示
- **闪退修复**：ConfirmDialog/PromptDialog 用 tcs.Task.Result 在 UI 线程阻塞 → Avalonia 死锁闪退；改为非阻塞（操作栏按钮即确认，直接执行）
- **双栏对称滚动**：各栏独立 ScrollViewer，列定义 `*,2,*` 对称，竖向撑满
- **Android 文件显示**：隐藏文件（.DataStorage 等）排末尾，Alarms/Android/DCIM 等用户目录前置

## v3.5.0（2026-12-30）

### Norton/Total Commander 交互（最小可用）
- 跨栏操作 Norton 风格命名：→右栏（推送）/ ←左栏（拉取）
- 右键菜单：ContextMenu 属性自动弹出（打开/进入 + 复制路径 + 刷新）
- 双击目录进入（Norton/Total Commander 风格，单击仅选中）
- /sdcard 符号链接修复确认（ls -la 带尾斜杠）
- 91 项测试通过

## v3.7.0（2026-12-30）

### 滚动闪退根治
- **根因**：DoubleTapped 在滚动惯性中触发 → Navigate → Dispatcher.UIThread.Post 中 _entries 已释放 → 未捕获异常崩溃
- **修复**：移除 DoubleTapped，改为 SelectionChanged 单击目录即进入；Post lambda 加 try-catch 兜底
- 99 项测试通过

## v3.7.3（2026-12-31）

### 文件管理布局根治（截图验证通过）
- 4行布局：标题(含v3.7.1) / 操作栏 / 提示文字 / 双栏——各独立行不遮挡
- 快速目录改 WrapPanel 自动换行（不截断）
- 版本号：帮助信息页 + 文件管理标题

### v3.7.4 修复（滚动闪退根治）
- **根因**：FuncDataTemplate lambda `d.StartsWith("[D] ")` 在 d=null 时抛 NullReferenceException——滚动时 ItemsSource 重设，模板构建收到 null 数据
- **修复**：ItemTemplate lambda 加 null 检查（`d ?? ""` + `d != null && d.StartsWith`）
- **验证**：ydotool 滚轮模拟 30 次滚动，进程存活、stderr 空

## v3.7.5（2026-12-31）

### 版本号统一
- 帮助信息页：v3.7.1 → v3.7.4
- 文件管理标题：v3.7.1 → v3.7.4
- 窗口标题：加 v3.7.4
