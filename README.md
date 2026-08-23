# 司南工具箱 (WINHELP)
先前公示：本软件使用AI技术进行开发，人工进行维护
![License](https://img.shields.io/badge/license-MIT-blue.svg)
![Platform](https://img.shields.io/badge/platform-Windows%20x64-lightgrey.svg)
![Version](https://img.shields.io/badge/version-6.0.1-brightgreen.svg)

> 一款完全免费、非盈利的 Windows 电脑辅助工具，专注于系统检测、清理优化、网络诊断与故障排查。
> 本地运行、操作安全，绝不自动删除你的个人文件。

---

## v6.0.1 更新内容

- **修复全局按钮点击无响应**：v5.9.1 引入的点击动画在预览抬起阶段提前释放鼠标捕获，
  导致 WPF ButtonBase 取消按压态、Click 事件不再触发；现改为在本轮输入处理完成后再释放捕获
- v6.0.0 的全部更新一并包含

---

## v6.0.0 更新内容

- **新增「WiFi 密码」模块**：一键列出本机已保存的无线网，查看 / 复制明文密码（netsh 只读查询，不修改任何设置；显示前双重确认）
- **模块精简**：移除「陪伴运行」小窗与「网站与官网」页（与 WIN 助手功能重复），聚焦新手修电脑核心场景
- 清理死代码（插件清单机制等），版本号进入 6.x

---

## 设计风格（v5.9.0 起为「印谱 · 隔页标签」视觉世界）

**v5.9.0 依据 impeccable 设计指引完成全新视觉世界重构**：

- **分区色板地面**：整个窗口的底色随功能分区变化——首页为司南靛、系统工具为氧化橙、设置为紫罗兰，凭颜色即知身处哪一节
- **左侧阶梯标签导轨**：导航项如说明书的隔页标签，激活项是"抽出的那页纸"（奶白阅读叶 + 强调色冲孔标记）
- **奶白醋酸酯阅读叶**：所有卡片与面板为暖白纸色 + 暖发丝边框 + 切口硬阴影，替代弥散玻璃影
- **印刷纪律**：小圆角（4–6px）、单一正文字号、数字一律等宽字体（Consolas）、朱红仅用于错误、琥珀仅用于警示
- **关怀模式**：保留整体缩放（85%–140%），单一字号体系天然适配大字需求
- 多套主题（默认/绿/橙/紫/粉/青/星空/极光）、背景壁纸、点击动画全部保留

### 增量更新（v5.9.0 新增）

应用内更新优先走**增量路径**：从 GitHub Releases 拉取官方文件清单（`manifest-v{版本}.json`），
仅下载匹配当前版本的差量补丁包（`patch-v{旧}_to-v{新}.zip`），逐文件 SHA-256 校验后暂存，
重启时由脚本原子应用（覆盖前自动备份，失败自动回滚）。安装目录无写权限或校验失败时，
自动回退完整安装包流程。发布工具链见 `tools/New-Release.ps1`。

## 功能特性

| 分类 | 功能 |
| --- | --- |
| 设备与健康 | 设备检测与硬件信息（CPU / 显卡 / 内存 / 主板 / 系统）、一键优化、健康度检测 |
| 系统维护 | 系统清理（仅清理临时文件）、启动项管理（禁用即可逆，不删除）、**驱动管理**（健康检测 / 版本查看 / 备份入口 / 官网直达） |
| 网络与排障 | 网络诊断（连通性 / 网卡 / DNS）、**WiFi 密码查看**（找回已保存的无线网密码）、问题解决知识库（常见故障一键修复） |
| 效率工具 | 重复文件查找（SHA-256 校验 + 回收站可恢复）、文件粉碎、卸载残留清理、个性化调校、一键体检 |
| 智能与帮助 | AI 智能助手（调用系统工具前需确认）、电脑帮助、WIN 助手（软件官网直通车）、BUG 反馈 |
| 个性化 | 多套主题（默认 / 绿 / 橙 / 紫 / 粉 / 青 / 星空 / 极光）、背景壁纸、点击动画、**关怀模式界面缩放** |

设计取向：极简、分区清晰、层级明确、操作安全、无花哨干扰元素。

## 技术栈

- **框架**：WPF + .NET 10（`net10.0-windows`），C# / XAML
- **发布形态**：自包含文件夹发布（`SelfContained` + `PublishReadyToRun`），复制整个 publish 目录到任意 Windows x64 电脑即可运行，无需安装 .NET 运行时
- **构建优化**：`PublishReadyToRun` 预编译以加快冷启动（文件夹发布，native 库如 `vcruntime140_cor3.dll` 常驻 exe 目录，退出加载稳定）
- **开发者**：YYRMM

> 注：项目曾用名「雅易帮 / WINHELP」，命名空间 `WINHELP` 与 `AppData` 数据目录均予以保留以兼容老用户设置。

## 快速开始

### 方式一：直接下载运行
从 [Releases](../../releases) 下载 `SinanToolbox_Setup_v6.0.1.exe`（安装包）或 `司南工具箱.exe`（绿色版），在 Windows 10/11 x64 上双击即可运行。

### 方式二：从源码构建
```bash
# 需要 .NET 10 SDK 与 Windows x64
git clone <你的仓库地址>
cd WINHELP
dotnet publish WINHELP.csproj -c Release -r win-x64
```
产物位于：
```
bin/Release/net10.0-windows/win-x64/publish/司南工具箱.exe
```
将其复制为 `dist/司南工具箱.exe` 即为交付用的绿色版。

### 打包安装程序（作者本地出包）
安装包脚本 `WINHELP_Installer.iss` 使用 Inno Setup 6，**其中写死了本机绝对路径**，
在其他机器上需先修改为你的路径，再用 `ISCC.exe` 编译：
```bash
"/c/Program Files (x86)/Inno Setup 6/ISCC.exe" /DAppVersion=6.0.1 "F:/new/WINHELP/WINHELP_Installer.iss"
```
产物：`dist/SinanToolbox_Setup_v6.0.1.exe`（GitHub Release 资产名会剥离中文字符，安装包统一用英文命名）

## 隐私与安全

- 软件在**本地运行**，不会在未经你明确允许的情况下上传任何个人文件或隐私数据。
- 内置 AI 助手在调用系统工具或发送截图前，会弹出确认框，由你决定是否允许。
- 清理类功能**仅删除临时文件**，绝不在未确认的情况下删除你的个人文件；启动项以「禁用」而非「删除」处理，操作可逆。
- 高危操作（磁盘修复、防火墙重置、文件粉碎等）需连续多次确认；重复文件删除一律移入回收站。
- 所检测的硬件信息、健康评分与优化建议仅供参考，不构成专业维修或诊断意见。

## 项目结构（精简）

```
WINHELP/
├─ WINHELP.csproj          # 主工程（net10.0-windows, 自包含文件夹发布）
├─ MainWindow.xaml(.cs)    # 主窗口：数据驱动侧栏导航 + 内容区
├─ ModuleRegistry.cs       # 模块元数据单一来源（key/标题/分组/工厂）
├─ HomePage / WifiPage / Window* …        # 各功能页
├─ Cleaner.cs / HardwareInfo.cs …        # 核心逻辑
├─ GlassTheme.xaml / ClickAnim.cs        # 主题样式与点击动画
├─ WINHELP_Installer.iss    # Inno Setup 安装脚本（含本机绝对路径）
├─ license.txt             # 许可协议（与根 LICENSE 内容一致）
├─ .github/                # Issue/PR 模板、贡献指南、CI 工作流
└─ dist/                   # 交付产物（已被 .gitignore 忽略）
```

## 贡献

欢迎 Issue 与 Pull Request！请参阅 [CONTRIBUTING.md](.github/CONTRIBUTING.md) 了解开发环境、构建步骤与代码约定。
提交缺陷报告或功能建议时，请使用仓库提供的 Issue 模板。

## 许可证

本软件以 **MIT 许可证** 发布。
你可以自由地使用、复制、修改和分发本软件，包括用于商业用途；
分发（无论原样还是修改版）时须保留版权声明与许可声明。本软件按“现状”提供，不含任何担保。
详见 [LICENSE](LICENSE) 与 [license.txt](license.txt)。

---

感谢你使用 司南工具箱，希望它能为你的电脑使用带来便利。
