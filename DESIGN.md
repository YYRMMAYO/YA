# Design System — 司南工具箱

<!-- impeccable:design-schema 1 -->

## World

「印谱 · 隔页标签」(Manual Tab Board)。软件是一本摊开的盒装说明书：功能分区是全强度色板隔页，内容是悬浮其上的奶白醋酸酯阅读叶。seed key 79e98b8e，form rw-manual-acetate-tab-board，mode operate。v5.9.0 起生效。

## Platform

Windows 桌面（WPF, net10.0-windows）。样式集中在 `GlassTheme.xaml` + `ThemeManager.cs`；所有画刷为共享单例，经 DynamicResource 实时刷新。

## Color Strategy

Restrained（修订版）：整窗为暖纸底，分区色板只出现在强调面（激活标签/横幅/印章），奶白叶承载内容。

### 地面与内容

- 页面地面：暖纸 `#F2EEE5`（壁纸/星空模式下让位）
- 阅读叶卡片：`#FAF7F1`（alpha F2），暖发丝边 `#E7E0D2`

### 分区强调色（激活标签 / 欢迎横幅 / 徽标）

| 分区 | 色 | 值 |
|---|---|---|
| 首页/品牌 | 司南靛 | `#34558B` |
| 系统工具 | 氧化橙 | `#B85C2D` |
| 设置 | 紫罗兰 | `#5E4B8B` |
| 其余内页 | 墨青 | `#2F4858` |

映射在 `MainWindow.SectionAccentColor`。

### 文字

- 墨字：主 `#2A2520` / 次 `#6E655A` / 弱 `#98897A` / 图标 `#5C5348`（绘制在阅读叶上）
- NavTextBrush（导轨/标题栏结构文字）：纸上墨色；壁纸薄纱/星空下奶白 `#F7F3EA`
- HeaderTextBrush（页头/分组标题）：星空下奶白，其余墨色
- TextOnDarkBrush：强调面（激活标签/横幅）上的文字，恒定奶白
- 朱红仅错误（关闭钮 hover `#C42B1C`）；琥珀仅警示（更新条 `#FFF8E7/#E2B84E`）；成功 `#1E9E5A`

## Typography

单一正文字号体系（微软雅黑，可经个性装扮更换）：正文 13–13.5、标题 SemiBold 14–18、辅助 11–12。
数字一律 Consolas 等宽（版本号、CodePanel 输出）——测量纪律（示波器捐献）。

## Form & Material

- 圆角 4–6px（印刷品，不气泡）
- 切口硬阴影：BlurRadius 7 / ShadowDepth 3 / Direction 270 / Opacity 0.18（裁切纸页投影，非弥散玻璃影）
- 卡片 = GlassCard 样式（奶白叶 + 发丝边 + 硬阴影）；面板 = GlassPanel
- 主操作按钮 = PrintedLabelButton（奶白底墨字发丝边，如贴在色板上的印刷标签）
- 导航项 = 阶梯标签：激活为奶白叶 + 左缘强调色冲孔方点；未激活为地面奶白文字
- 徽标 = 首字印章式方角块（中文首字 / 英文首字母）

## Motion

克制、短促：滑块缩放 90ms；ClickAnim 按压缩放回弹；无长缓动、无弥散发光。（折纸捐献的步骤纪律体现在修复流程编号，非动效。）

## States

- 悬停：导轨/标题栏按钮白色薄纱叠加（`#22FFFFFF`–`#40FFFFFF`）
- 激活：奶白阅读叶 + 冲孔标记
- 禁用：整体 Opacity 0.6
- 忙碌：BusyButton 内嵌 SpinnerRing
- 键盘焦点：FocusVisualStyle 外扩蓝色环（ThemeManager.ApplyFocusVisual）

## Themes

八套预设（default/green/orange/purple/pink/teal/starry/aurora）经 ThemeManager 共享画刷单例实时切换；
星空/极光为深色渐变背景；自定义壁纸下导轨自动切换深色薄纱（railAlpha B4）保证对比度。
关怀模式 UiScale 0.85–1.4 全量缩放。

## Update UX

更新提示条 = 琥珀警示条（唯一琥珀场景）；「下载并安装」走增量优先流程（IncrementalUpdateManager），
进度文字实时百分比；增量就绪后确认重启应用。

## Non-negotiables

- 严禁 UIElement.Opacity 改透明度（会把子元素变虚）
- 画刷必须重建实例再注册（冻结后改 .Color 会崩溃）
- 下载 URL 域名白名单 + SHA-256 校验不可绕过
