# 司南工具箱（WINHELP）模块地图 / 代码导览

> 用途：本文件是项目的**总索引**。当你在 VS 里"只看到部分代码、找不到某个模块"时，先查这里。
> 维护约定：新增/合并模块后，请同步更新本文件与 `ModuleRegistry.cs`（模块元数据单一来源），`MainWindow.InitPages()` 会自动遍历注册。
> 版本：随主程序 6.1.0。命名空间统一为 `WINHELP`；程序集名/EXE 名为「司南工具箱」（AppData 数据目录仍为 `WINHELP`）。

## v6.1.0 彻底修复点击失效与点击动画延迟（2026-10-01）

- **根因**：`ClickAnim` 在**预览按下阶段调用 `CaptureMouse()`**（v5.9.1 为「拖出后仍能回弹」而加），
  抬起后才用 `Dispatcher.BeginInvoke(DispatcherPriority.Input)` 延迟释放。三个后果：
  1. **按下与抬起之间元素若被移出可视树**（分页切换、首页收藏 `ApplySort` 重排、缓存页摘挂）
     或 UI 线程繁忙，抬起事件可能不再送达 → 释放逻辑丢失 → **全局鼠标输入被永久路由到那个元素**，
     其它按钮 `Click` 永不触发（现象：页面很多地方点击不了，重启才好）。
  2. 回弹动画写在延迟回调里，UI 线程一忙就延后播放（现象：**点击之后动画有延迟**）。
  3. 按住即捕获会让元素被 WPF 视为「鼠标悬停」并触发 `MouseEnter`，
     悬停放大动画（0.18s）立刻覆盖按压缩小动画 —— 首页卡片（`HoverScale=1.02`）按住时反而**变大**。
- **修复**：`ClickAnim` **不再触碰鼠标捕获**，回弹动画改为在抬起时同步播放；
  缩放反馈改用「直写基础值 + `FillBehavior.Stop`」，去掉 `Completed` 回调（每次交互少分配 4 个委托、
  少两次动画时钟改写）；时长收敛为按下 60ms / 回弹 140ms、`BackEase.Amplitude` 2.4 → 1.15
  （原 0.28s 大幅过冲是「点了半天才归位」的观感来源）。
- **语义保持**：按下缩小、松开 / 移出元素（拖出即回弹）/ 离树复位，全部与原先一致；
  「按住卡片拖出后松开 = 取消导航」由 `HomePage.Card_Click` 的落点校验兜底。
- 验证：`uicheck` 真实鼠标点击套件 32/32（侧栏 10 项导航、首页卡片 16 次点击、10 个页面交互控件
  z 序探针、连续点击 / 拖出 / 窗外释放 / 滚轮 / 最小化还原）；`ClickAnim` 行为单测 17/17
  （旧实现同一套用例仅 9/17：按下即持有捕获、抬起后仍持有、卡片停在 1.02 残留）。
- 版本同步：6.1.0（csproj / iss / README / MODULES.md）。

## v6.0.1 修复全局按钮点击无响应（2026-08-22）

- **根因**：v5.9.1 给 `ClickAnim` 加的「按下即捕获鼠标」在**预览抬起阶段**立即
  `ReleaseMouseCapture()`——ButtonBase 检测到捕获丢失会先取消按压态（IsPressed=false），
  待冒泡的 MouseLeftButtonUp 到达时按压态已不存在，Click 事件永远不触发，
  表现为全应用所有按钮点了没反应（首页卡片走 MouseUp 自定义导航不受影响，故仍可跳页）。
- **修复**：`ClickAnim.OnPreviewUp` 不再同步释放捕获，改为
  `Dispatcher.BeginInvoke(DispatcherPriority.Input)` 延迟到本轮输入处理完成
  （ButtonBase 已触发 Click 并复位 IsPressed）后再释放；拖出元素松开仍能回弹。
- 验证：全局鼠标诊断钩子确认 Click 恢复触发；真实点击侧栏「个性装扮」「主界面」均正常跳页；
  导航冒烟遍历全部模块页无异常。
- 版本同步：6.0.1（csproj / iss / README / MODULES.md）。

## v6.0.0 模块精简 + 新增 WiFi 密码查看（2026-08-22）

- **新增 `wifi` WiFi 密码模块**：列出本机已保存的 WLAN 配置文件（`netsh wlan show profiles`），
  选中后可查看 / 复制明文密码（`netsh wlan show profiles name="X" key=clear`，OEM 代码页解码）。
  只读查询、不修改任何设置；显示密码前经 `RiskGuard.ConfirmTwice` 双重确认。
- **删除 `companion` 陪伴运行**（与「新手修电脑」定位无关）：连带删除 CompanionPage /
  CompanionWindow / CompanionSettingsWindow / CompanionManager / CompanionSettingsManager /
  NotesStore / GlobalHotkeyCapture；清理 App 托盘菜单、全局热键注册（含 F11）、
  命令面板「切换陪伴」动作；SettingsManager 移除 LauncherHotkey*/CompanionHotkey* 字段
  （旧 settings.json 中的多余字段由反序列化器自动忽略）。
- **删除 `site` 网站与官网**（静态链接列表，与 `tool` WIN 助手重复）：连带删除 SiteFinderPage；
  版本号初始化改为直接读程序集版本（UpdateManager.LocalVersion 回退路径本就存在）。
- **删除死代码 PluginManifest.cs / PluginLoader**（无任何调用方）。
- 版本同步：6.0.0（csproj / iss / README / MODULES.md）。

## v5.9.1 模块瘦身 + 按钮风格统一 + 动画残留修复（2026-08-22）

- **删除与「新手修电脑」定位无关的模块**（PRODUCT.md 立场收敛）：
  - `snapshot` 截图标注、`recorder` 录音录像（连带删除死代码 `AviWriter.cs`）；
  - `notes` 便签页（`NotesStore.cs` **保留**——陪伴运行小窗仍可快速添加桌面便签）；
  - `report` 月度报告（使用统计/成就，非核心）；
  - `setup` 装机助手（连同 `SiteCatalog.cs` 删除，功能与 `tool` WIN 助手重复）。
- **按钮设计风格全面统一**：新增全局隐式 Button 模板（圆角 4 印刷标签形态，
  hover = 6% 墨色遮罩 / pressed = 12% 遮罩），彻底取代 WPF 默认 Aero2 外观；
  `ThemeManager.ApplyButtonTheme/ApplyIconButtonTheme` 改为只负责配色
  （清除本地模板回落全局模板，删除 MouseEnter/Leave 换色机制与 `_hoverHandlers` 表）；
  页面级 ActionButton/ToolButton/CardButton/SiteOpenButton/GlassToolbarButton/PrintedLabelButton
  全部继承统一模板；焦点环圆角同步为 5。
- **UI 残留修复**：
  - 导航残留颜色：`SetActiveNav` 重置循环补 `ClearValue(BackgroundProperty)`，
    修复切换分区后旧激活标签保留强调色块的问题；
  - 点击动画残留：`ClickAnim` 按下即捕获鼠标（拖出元素松开也能回弹）、
    `LostMouseCapture` 兜底恢复、动画完成后清除并直写终值（消除 HoldEnd 持有）、
    Unloaded 时重置变换（跳页中途离树不再冻结在半程缩放）；
  - 首页卡片改为抬起（MouseUp）导航，按压→回弹完整播放，按住拖出即取消。
- 版本同步：5.9.1（csproj / iss / README / MODULES.md）。

## v5.8.0 UI 状态优化（2026-08-18，基于 impeccable 设计原则审查）

- **「一键优化」loading 反馈**：点击后顶栏与首页两个按钮同步切换为「转圈 + 优化中…」并禁用（禁用态透明度由全局隐式样式提供，0.6），完成后恢复；新增防重入守卫，优化进行中重复点击/命令面板重复触发被忽略。
- **忙碌指示器复用**：新增 `BusyButton.cs`（转圈 + 文案 + 禁用三合一）与 `GlassTheme.xaml` 的 `SpinnerRing` 样式（270° 圆环旋转动画），后续长耗时操作可直接复用。
- **UI 线程解卡**：一键优化前的「创建还原点 / 扫描大文件 / 查询回收站」改为后台线程执行，预检阶段界面不再卡死。
- **禁用态视觉（全局）**：隐式 Button 样式新增 `IsEnabled=False → Opacity 0.6` 触发器，全应用扫描/清理/下载/测速等忙碌按钮统一获得禁用反馈。
- **键盘焦点可见性（a11y）**：`ThemeManager.ApplyButtonTheme/ApplyIconButtonTheme` 为所有主题按钮设置 `FocusVisualStyle` 焦点环；侧栏导航项新增 `IsKeyboardFocused` 高亮触发。
- **语义令牌收敛**：首页卡片边框 `#E6E9EF` → `CardBorder` 令牌；顶栏优化结果文字 `#27AE60` → 新增 `SuccessBrush` 令牌。
- 版本同步：5.8.0（csproj / iss / SiteFinderPage / MODULES.md / README）。

## v5.7.0 许可证改为 MIT（2026-08-17）

- **许可证 GPL v2 → MIT**：根 `LICENSE`、`license.txt`（安装向导许可页）替换为 MIT 全文/摘要；全部 65 个 .cs 统一为 MIT 头注释（其中 48 个此前无头，本次补齐）。
- **UI 文案同步**：主窗口页脚 / 体检报告页脚 / 网站页开源声明由 GPL v2 改为 MIT。
- 无其他功能变更。
- 版本同步：5.7.0（csproj / iss / SiteFinderPage / MODULES.md / README）。

## v5.6.0 UI 全面重构与新手关怀（2026-08-07）

- **导引栏移至右侧**：`MainWindow.xaml` 内容/导航两栏对调，`GlassSidebar` 描边改到左侧；导航项由纯文字升级为「首字徽标 + 标题」（与首页卡片同语言），激活时徽标切换为实底强调色，指示条朝向内容区。
- **首页重设计**：欢迎条改为主题色渐变横幅（问候 + 日期块 + 统计 + 一键优化 + 求助家人），卡片圆角/阴影微调。
- **启动动画全新重做（SplashWindow）**：弃用 emoji 罗盘，改为「渐变徽标 + 雷达扩散环 + 旋转弧 + 文案交错浮现 + 流光进度条」，全程硬件加速、无 emoji。
- **新增「关怀模式」**：`AppearancePage` 新增界面缩放（85%–140%，快捷预设 100%/125%/140%），窗口根 LayoutTransform + 尺寸等比放大（上限夹到屏幕工作区，防小屏 140% 出界），面向老人/低视力/远距离；`ThemeManager.UiScale` 持久化。
- **新增 `driver` 驱动管理模块**：驱动健康检测（Win32_PnPEntity 错误码≠0 → 白话原因 + 修复建议）、关键设备驱动信息（显卡/声卡/网卡版本与日期）、驱动备份入口（跳转系统急救 dism 备份）、按显卡/主板品牌自动匹配官方驱动下载页。
- **自定义背景图片优化**：模糊/星空装饰层改为覆盖整窗（含标题栏）；Acrylic 模式根背景改浅灰底，消除“清晰壁纸 + 模糊壁纸 + 半透明玻璃”三重叠加的白色发虚；有图时玻璃面板 alpha 整体调低（卡片 ~55%、面板 ~61%），壁纸清晰透出，不再有“白色默认框”感。
- **删除 `protool` 专业工具**（ProToolPage + ToolCatalog.cs）：纯下载链接列表，与 `tool` WIN 助手重叠，且面向专业用户与本软件新手定位不符。
- **求助家人方案改为文档**：首页不占按钮；新增《求助与远程协助优化指南.md》沉淀远程协助工具选型、三步求助法与安全提示，供“电脑帮助”页落地。
- **Win11 适配（第二轮优化）**：新增 `Win11Chrome.cs`（DWM 圆角，`DWMWA_WINDOW_CORNER_PREFERENCE`=33，仅 Win11 22000+ 生效）；主窗口/启动窗口圆角跟随系统，最大化时自动恢复方角；标题栏按钮改为 Win11 风格（40×32 悬浮圆角、悬停浅灰、关闭悬停 #C42B1C 红 + 白字形，字形描边随按钮 Foreground 变色）。
- 版本同步：5.6.0（csproj / iss / SiteFinderPage / MODULES.md / README）。

## v5.5.0 性能与实用性增强（2026-08-06 第三轮）

- **系统清理**：分类扫描并行化（`Task.WhenAll`，去掉人为 Delay）；临时目录单次遍历同时算大小+收集文件（省一半 IO）；大文件扫描 5 根目录 `Parallel.ForEach`。
- **一键体检**：临时/浏览器缓存/更新缓存三路扫描并行。
- **重复文件**：SHA-256 校验候选组间 `Parallel.ForEach`（大组显著提速）。
- **卸载残留**：新增「全选/反选」按钮；删除后一次性从集合移除（替代逐项跨线程 Remove）。
- **月度报告**：新增「导出报告」（txt，含累计/本月/成就/近 12 月趋势）。
- **截图标注**：取色自动复制到剪贴板。
- **网络测速**：新增「取消」按钮（CTS 贯穿 Ping 与下载）。
- **Agent 助手**：气泡上限 200 条（StackPanel 无虚拟化，防超长对话渲染卡顿）。
- **主窗口**：「下载页面」无可用地址时给出提示（不再静默）。

## v5.4.0 全面修复与重构（2026-08-06，基于全量审计）

- **发布方式变更（修复退出崩溃）**：弃用 `PublishSingleFile`，改为**自包含文件夹发布**（保留 ReadyToRun）。
  根因：单文件 + R2R 组合在进程退出（AppDomain 卸载）时 CRT 回调需加载 `vcruntime140_cor3.dll`，
  bundle 按需解压时序失败 → 每次退出 `DllNotFoundException`（crash.log 实锤）。文件夹发布使
  `vcruntime140_cor3.dll` 常驻 exe 目录，退出稳定。**注意**：安装脚本 `WINHELP_Installer.iss` [Files] 段已改为
  `dist\*` 递归打包（Excludes: BAND,pdb,svg）；`dist/` 交付形态从单文件变为「exe + 运行时 DLL 目录」。
- **网络诊断模块重构（NetworkDiagnosticsPage）**：修复"断开 WiFi 仍检测正常"与"新手看不懂"：
  - 弃用误导性 `GetIsNetworkAvailable()`，以「默认路由出口接口」为核心判定（有效 IPv4 非 169.254 APIPA + 网关存在）；
  - WiFi 专查（netsh wlan 解析 SSID / 信号 / 连接状态），直观回答"WiFi 连没连上"；
  - 外网探测双通道：ICMP + HTTP 204（gstatic / msftconnecttest / miui），防 ICMP 被拦误判；
  - 结论分级：未连接 / 未获取 IP / 无网关 / 路由器不可达 / 外网中断 / DNS 异常 / 正常，配白话标签 + 修复建议；
  - 全部检测移入后台线程（原 `Task.Run(() => Dispatcher.Invoke(全部逻辑))` 把 Ping/DNS 拉回 UI 线程卡死 5~10s）；
  - 按钮 try/catch/finally 恢复，画刷静态复用。
- **多语言修复**：首页卡片首字徽标随语言切换（英文模式显示英文标题首字母）；AgentAssistantPage 提示、
  SearchWindow 快捷键提示改走 `UiLanguage.L`/`local:Loc`。
- **全局故障修复**：`HardwareInfo.FormatMHz` 非法格式串 `F(2)`→`:F2`（CPU 频率此前恒"无法读取"）；
  `ToolRegistry.RunDiagnosticAsync` `WaitForExit(12000)`→异步等待（AI 代操作不再卡 UI 12s）；
  `SystemStatusPage` 进程启动检测超时按失败处理（此前超时误报"正常"）；`HomePage.RefreshStats` 扫盘异步化；
  `WindowShredder` 数据模型实现 INPC（粉碎后状态实时刷新）；`SearchWindow` 关闭时退订静态 ThemeChanged（修泄漏）；
  `StartupPage` 注册表 + WMI 查询移到 Loaded 后后台；`SystemCleanerPage`/网络诊断 async void 补齐 catch/finally；
  `App.OnExit` 补 `SchedulerManager.Stop()`；主窗口/陪伴窗定时器关闭时 Stop；WindowUninstaller 根键、
  RescuePage 进程对象、HardwareInfo WMI 集合、ToolRegistry 进程对象均补 Dispose。
- **安全修复**：`WindowShredder` 入口拒绝重解析点（junction/符号链接，防粉碎跟随链接删除目标真实文件）；
  `UpdateManager` 资产名 `Path.GetFileName` 净化 + 下载 URL 域名白名单 + 最终响应 host 校验；
  `ToolRegistry.kill_process` 进程名正则白名单 `[A-Za-z0-9_.-]+`；`WindowUninstaller` 卸载命令先展开环境变量
  再判解释器（防 `%comspec%` 绕过）；`SafeUrl.ValidateApiBase` DNS 解析后按 IP 网段复查 + 元数据别名黑名单；
  `CheckupPage` HTML 报告 Summary 转义；`App.LogCrash` 消息/堆栈脱敏（用户名、个人目录）；`StartupPage` XML
  解析显式 `DtdProcessing.Prohibit`；`IssueCatalog` 清临时目录命令 `%temp%`→`%LOCALAPPDATA%\Temp`（防环境变量篡改）。
- **用户逻辑**：顶部搜索框在非首页输入时仅首次跳回首页（不再每击键整页切换）。
- **第二轮性能/实用性（同日）**：显卡同名去重（Win32_VideoController 重复枚举）；首页统计 60s TTL 缓存；
  计划任务一次性渲染（消除 O(n²)）；系统状况语言切换 WMI 防重入；RescuePage/WindowRecorder 页面加载检测移后台；
  crash.log 1MB 轮转；Agent 流式输出 60ms 节流；SettingsManager 防抖保存（SaveDebounced/SaveNow）；
  文件粉碎支持取消 + 显示当前文件；重复文件页新增「全部清理（每组保留 1 个）」并保存组列表整体重渲染。

## v5.3.0 UI 全面重写（重大变更）

- **去掉 QQ 风格蓝渐变标题栏**：改为纯白色玻璃主题栏，与 Win11 设计风格一致；窗口按钮按 Win11 浅色规范实现。
- **侧栏导航数据驱动**：移除 v5.2.0 的 7 个硬编码按钮与 7 个 Click 处理器，`MainWindow.NavSpec` 静态配置 → `BuildNav()` 自动生成按钮 + 分组标题；新增 / 删除模块只需改 `ModuleRegistry.All`。
- **去 emoji 化**：所有模块图标不再使用 emoji，改为「标题首字徽标」—— 圆角强调色浅底 + 中文首字（如 `清/启/网/截/卸`）。命令面板与首页卡片统一改用首字显示。
- **首页重设计**：仅保留 19 张功能卡片 + 顶部轻量欢迎条（问候 + 上次优化 + 可清理统计 + 一键优化）；移除原「每日贴士卡」「英雄横幅」「系统状况状态条」等冗余装饰；卡片改为统一尺寸、实色白底、轻边框。
- **新增模块**：`duplicate` 重复文件查找（按文件名 + 大小分组 → SHA-256 校验 → 全部移入回收站 + 双重确认，常规 `FileSystem.DeleteFile` 不可逆风险彻底规避）。
- **删除模块**：`wizard` 故障向导（与 `issue` 问题解决功能重叠，删除其页与类）、`novice` 新手导览（内容并入 `help` 电脑帮助页）。`tutorial` AI 密钥教程保留为 Agent 内部跳转入口。
- **侧栏 `系统工具` 组**（v5.6.0）：clean / startup / system / net / issue / rescue / driver（7 项，最常用入口）；其余模块（重复文件、截图、便签、装机等）经首页卡片 / Ctrl+K 命令面板直达。

## UI 规范（v5.2.0 → v5.3.0 更新）

- **高危操作 5 连确认（v5.2.0 沿用）**：磁盘修复、防火墙重置、清空打印队列、文件粉碎、UAC 级别修改等
  「高危代码执行项」必须走 `RiskGuard.ConfirmHighRisk()`（默认 5 连确认，任一轮点「否」立即中止）；
  普通删除/覆盖类操作至少 1~2 次确认（`ConfirmTwice`）。禁止新增跳过确认的高危执行项。
- **术语解释**：统一走 `Glossary.cs` 词典（term → 一句话中英解释），`Glossary.Hint(raw)` 始终生效（面向新手，无专业模式）。
- **emoji 使用规则（v5.3.0 收紧）**：emoji 仅允许作为**模块/功能/分类图标**（如导航、命令面板中极少数语义符号）；
  **禁止**作为首页卡片图标 / 按钮 / 标题 / 提示行首的装饰前缀。新模块默认走「中文首字徽标」chip。
- **面向新手**：面向电脑新手用户，界面保持朴素简洁；操作前必须给通俗说明与安全确认。
- **界面风格（v5.1.0）**：整体简洁浅色设计，统一卡片圆角（10px）/间距（8px 网格）；命令输出区不使用纯黑控制台，
  采用浅色等宽面板 + 彩色状态徽章；具体视觉规范见 `GlassTheme.xaml`。

---

## 一、先建立心智模型（为什么代码"看起来没有固定元素"）

本项目是 WPF + .NET 10。**XAML 只是结构骨架，真正的视觉元素在运行时被注入**。理解这 5 层间接性，读代码就不会"迷路"：

1. **页面靠字典调度**：所有模块入口集中在 `MainWindow.xaml.cs` 的 `InitPages()`，用 `_titles[key]`（标题）和 `_factories[key]`（页面工厂）两个字典把字符串 key 映射到页面类。**页面是懒加载的**——只在点击导航时才 `new`，设计器里看不到。模块元数据（key/标题/图标/分组）集中在 `ModuleRegistry.cs` 的 `ModuleDefinition` 列表，`InitPages()` 遍历它自动填充字典。
2. **画刷不是写死的**：XAML 里全是 `{DynamicResource GlassCardBrush}` 这类引用（`GlassTheme.xaml` 里的只是兜底默认值）。真正的 `Brush` 实例由 `ThemeManager.ApplyGlass()` 在运行时 `new` 出来、再塞进 `Application.Current.Resources`（`ThemeManager.cs`）。
3. **按钮模板在 C# 里重建**：`ThemeManager.ApplyButtonTheme()` 用 `FrameworkElementFactory` 在代码里拼 `Button` 的 `ControlTemplate`，XAML 里看不到按钮内部结构。
4. **文字不是固定字符串**：`{loc:Loc 中文|英文}`（`LocExtension`）运行时按 `UiLanguage` 解析，XAML 里看到的是占位，不是最终显示的字。
5. **首页卡片是代码生成的**：`HomePage.BuildCards()` 遍历 `ModuleRegistry.All`，按 `HomeGroup` 把模块渲染成卡片（`BuildCard(m)`），`WrapCardContent()` 动态加星标/NEW 徽标。XAML 里只有空的 `WrapPanel` 壳。

**结论**：你"看着像没有固定元素"，是因为颜色、模板、文字、卡片都是运行时注入的。结构（XAML）+ 外观（ThemeManager/GlassTheme）+ 文字（LocExtension）+ 动态卡片（HomePage）被刻意解耦。这是「液态玻璃 + 多主题 + 中英双语」架构的必然结果，**不是代码丢失**。

---

## 二、模块总表（导航 key → 文件）

> 类型：`Page`=内嵌到主窗口右侧内容区；`Window`=独立窗体（注意：文件名叫 `WindowXxx` 的不一定是独立窗体，很多其实是内嵌 Page）。
> 依赖通用项：绝大多数模块依赖 `ThemeManager` 共享玻璃画刷（`GlassCardBrush` 等）+ `LocExtension` 多语言；按钮点击动画由 `GlassTheme.xaml` 的隐式 `ClickAnim` 全局提供。下表"依赖"只列**模块特有**的依赖。

| nav key | 页面类 | XAML 文件 | .cs 文件 | 类型 | 分组 | 职责 | 模块特有依赖 |
|---|---|---|---|---|---|---|---|
| `home` | HomePage | `HomePage.xaml` | `HomePage.xaml.cs` | Page | 系统工具 | 首页：分组功能入口 + 搜索筛选 + 收藏/NEW 徽标 | `ModuleRegistry.All` 驱动 `BuildCards()`；`WrapCardContent` 动态注入星标/NEW |
| `clean` | SystemCleanerPage | `SystemCleanerPage.xaml` | `SystemCleanerPage.xaml.cs` | Page | 系统工具 | 垃圾清理 + 磁盘占用分析（treemap） | `Cleaner` 库 |
| `startup` | StartupPage | `StartupPage.xaml` | `StartupPage.xaml.cs` | Page | 系统工具 | 开机自启项管理 | 注册表 |
| `net` | NetworkDiagnosticsPage | `NetworkDiagnosticsPage.xaml` | `NetworkDiagnosticsPage.xaml.cs` | Page | 系统工具 | 网络连通性检测 + 网速测试 | `System.Net.*` |
| `issue` | IssueSolverPage | `IssueSolverPage.xaml` | `IssueSolverPage.xaml.cs` | Page | 系统工具 | 问题解决：常见故障知识库（6 大类）+ 白名单命令一键修复（实时回显） | `IssueCatalog`（问题条目）、`CommandRunner`（白名单执行） |
| `system` | SystemStatusPage | `SystemStatusPage.xaml` | `SystemStatusPage.xaml.cs` | Page | 系统工具 | 设备检测 + 完整性检测 + 优化建议 | `HardwareInfo`、`HealthScoreService` |
| `driver` | DriverPage | `DriverPage.xaml` | `DriverPage.xaml.cs` | Page | 系统工具 | 驱动管理：健康检测（错误码≠0 → 白话建议）+ 关键设备版本 + 备份入口 + 官网直达（v5.6.0 新增） | `System.Management` WMI |
| `shred` | WindowShredder | `WindowShredder.xaml` | `WindowShredder.xaml.cs` | Page | 效率工具 | 文件安全擦除（不可恢复） | `System.Security.Cryptography` |
| `uninstall` | WindowUninstaller | `WindowUninstaller.xaml` | `WindowUninstaller.xaml.cs` | Page | 效率工具 | 卸载残留清理 | 注册表 |
| `duplicate` | DuplicateFilePage | `DuplicateFilePage.xaml` | `DuplicateFilePage.xaml.cs` | Page | 效率工具 | 重复文件查找：按文件名+大小分组 → SHA-256 校验 → 全部移入回收站（双重确认） | `Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(SendToRecycleBin)`、`RiskGuard.ConfirmTwice` |
| `tweak` | TweakPage | `TweakPage.xaml` | `TweakPage.xaml.cs` | Page | 效率工具 | Windows 个性化调校（任务栏/右键菜单/Hosts） | 注册表 |
| `checkup` | CheckupPage | `CheckupPage.xaml` | `CheckupPage.xaml.cs` | Page | 效率工具 | 一键体检：生成可导出的健康报告 | `Cleaner` 统计 |
| `wifi` | WifiPage | `WifiPage.xaml` | `WifiPage.xaml.cs` | Page | 效率工具 | WiFi 密码查看（netsh 只读查询 + 双重确认，v6.0.0 新增） | `RiskGuard`、`netsh.exe` |
| `tool` | WinHelperPage | `WinHelperPage.xaml` | `WinHelperPage.xaml.cs` | Page | 助手与信息 | WIN 助手：实用软件官方下载直通车 | — |
| `help` | PcHelpPage | `PcHelpPage.xaml` | `PcHelpPage.xaml.cs` | Page | 助手与信息 | 电脑帮助：系统工具与使用技巧 | — |
| `agent` | AgentAssistantPage | `AgentAssistantPage.xaml` | `AgentAssistantPage.xaml.cs` | Page | 助手与信息 | Agent 助手：接入 OpenAI 兼容 API 的 AI 对话（流式 SSE） | `AiClient`、`ToolRegistry`、`AgentSettingsManager` |
| `tutorial` | WindowTutorial | `WindowTutorial.xaml` | `WindowTutorial.xaml.cs` | Page | （内部跳转入口） | AI 密钥获取教程：引导申请各平台 API Key 并填入 | `AgentSettingsManager` |
| `bug` | BugReportPage | `BugReportPage.xaml` | `BugReportPage.xaml.cs` | Page | 助手与信息 | BUG 反馈（腾讯文档表单 / GitHub Issues / 崩溃日志） | `crash.log` |
| `settings` | SettingsPage | `SettingsPage.xaml` | `SettingsPage.xaml.cs` | Page | 设置类 | 软件设置（开机启动、语言等） | `SettingsManager` |
| `theme` | AppearancePage | `AppearancePage.xaml` | `AppearancePage.xaml.cs` | Page | 设置类 | 个性装扮：主题色 / 背景图 / 玻璃强度 / 字体 | `ThemeManager`（直接写 theme.json） |

---

## 三、独立窗体（不走导航字典，按需弹出）

| 窗体类 | XAML 文件 | .cs 文件 | 由谁启动 | 职责 |
|---|---|---|---|---|
| `SearchWindow` | `SearchWindow.xaml` | `SearchWindow.xaml.cs` | `MainWindow`（Ctrl+K） | 全局命令面板：跨模块 + 动作搜索直达（CommandItem 列表由 MainWindow 构建） |
| `SplashWindow` | `SplashWindow.xaml` | `SplashWindow.xaml.cs` | `App` 启动流程 | 启动动画（v5.6.0：雷达环 + 旋转弧 + 文案交错 + 流光进度，无 emoji），主窗口就绪后 `FadeOutAndClose` |

---

## 四、核心库类（Helper / Manager，无 UI）

这些类被各模块调用，理解它们能补全"完整功能"：

| 类 / 文件 | 职责 |
|---|---|
| `ThemeManager.cs` | 全局主题单例：共享玻璃画刷、主题色、字体、星空/极光背景；`ApplyGlass()`/`ApplyButtonTheme()` 运行时注入（v4.7.0 修：切星空不再清空自定义壁纸路径，切回自动恢复） |
| `GlassTheme.xaml` | 液态玻璃样式表：隐式 `Button`/`ScrollBar`/`ScrollViewer` 样式、`ClickAnim`、兜底画刷（被 `App.xaml` 合并） |
| `Cleaner.cs` | 系统清理核心逻辑（临时文件 / 回收站 / 浏览器缓存 / 更新缓存 / 大文件） |
| `HardwareInfo.cs` | WMI 硬件信息枚举（CPU / 显卡 / 主板等） |
| `HealthScoreService.cs` | 设备健康度评分 |
| `ModuleRegistry.cs` | 模块元数据单一来源：`ModuleDefinition` 列表 + `INavigationHost` 接口 + `CreatePage(key,host)` 工厂；`MainWindow.InitPages()`、`HomePage.BuildCards()`、`BuildCommandItems()` 共用 |
| `IssueCatalog.cs` | 问题解决模块数据：`IssueEntry`/`IssueCategory` + `Categories` 只读列表（6 大类共 40 条）；`EnsureRegistered()` 幂等注入 `CommandRunner` 白名单 |
| `CommandRunner.cs` | 命令安全执行：`RegisterAllowed`/`IsAllowed` 精确白名单 + 普通(管道流式)/提权(UAC+日志 tail 准流式)双路径 + `IProgress<string>` 实时回显 + 超时/取消；`RiskLevel` 枚举 |
| `ToolRegistry.cs` | AI 代操作系统沙盒：白名单工具 + 人工确认 + 只读优先 |
| `AiClient.cs` | OpenAI 兼容 API 客户端（流式 SSE） |
| `AgentSettingsManager.cs` / `AgentSettingsWindow`(无) | Agent 密钥/预设配置持久化 |
| `SettingsManager.cs` | 全局设置（开机启动、语言等） |
| `LocExtension.cs` / `UiLanguage.cs` | 多语言：`{loc:Loc 中文|英文}` 标记扩展 + 语言切换 |
| `ClickAnim.cs` | 按钮点击动画（缩放），全局隐式样式挂载 |
| `UpdateManager.cs` | 版本检测 / 更新 |
| `SchedulerManager.cs` | 定时任务（定时一键优化等） |
| `UpgradeTracker.cs` | 升级追踪（版本历史） |
| `App.xaml.cs` | 应用入口：启动 Splash → 异步加载主题/设置/托盘 → 显示 `MainWindow` |

---

## 五、主题与多语言机制（读 XAML 的正确姿势）

- **看颜色/背景**：别在 XAML 里找具体色值，它们是 `{DynamicResource GlassCardBrush}` 等；真实值来自 `ThemeManager.ApplyGlass()`。
- **看按钮外观**：`Button` 的 `ControlTemplate` 在 `ThemeManager.ApplyButtonTheme()` 用代码生成；XAML 里通常只有 `<Button Content="{loc:Loc ...}"/>`。
- **看文字**：`{loc:Loc 中文|英文}` 运行时按 `UiLanguage` 选语言；想看最终文案，改 `UiLanguage` 或直接在 `LocExtension` 调用处脑补。
- **改主题/字体/背景**：去 `AppearancePage`（nav key `theme`），它直接写 `ThemeManager` 与 `theme.json`。

---

## 六、VS 使用提示（解决"只能看到部分代码"）

1. **展开嵌套文件**：VS 默认把 `*.xaml.cs` 折叠在 `*.xaml` 下面。在解决方案资源管理器里点开每个 `.xaml` 左侧箭头，就能看到对应的 C# 代码。
2. **`obj/`、`bin/` 是生成目录**：里面有 `*.g.i.cs` 等自动生成的"影子代码"，**不要编辑**，它们只是给编译器用的。真正的源码都在项目根目录的 `.cs` / `.xaml` 里。
3. **所有源码都已被自动包含**：项目是 SDK 风格，`*.cs` 自动编译进工程，无需手动"包括在项目中"。如果你发现某文件不在列表里，通常是被折叠或你没展开对应节点。
4. **找模块两步法**：① 在 `MODULES.md` 本表按功能/key 查到 `XxxPage.xaml.cs`；② 在 VS 双击打开即可看到完整的 C# 代码（文件头已注明它对应的 nav key 与依赖）。
5. **加新模块两步走**：① 在 `ModuleRegistry.cs` 的 `All` 列表加一条 `ModuleDefinition`（含 key/标题/图标/`HomeGroup`/`CreatePage` 分支）；② 建对应 `XxxPage.xaml/.cs` 并在 `CreatePage` 的 switch 中 `new`。`InitPages()`/`BuildCards()`/`BuildCommandItems()` 会自动适配，无需手动改字典。
