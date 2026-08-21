# Product

<!-- impeccable:product-schema 1 -->

## Platform

windows（WPF 桌面应用，net10.0-windows，x64）。注：impeccable 内置原生参考仅覆盖 ios/android；本项目按"原生桌面"对待，检测器不适用。

## Stack

既有代码库：WPF + .NET 10（C#/XAML），自包含文件夹发布（SelfContained + PublishReadyToRun），Inno Setup 打包安装版。架构保持不变。

## Users

- 主要用户：Windows 10/11 普通个人电脑用户，包括老人/低视力人群（关怀模式可缩放 85%–140%）。
- 使用场景：电脑变慢、磁盘告急、网络故障、开机慢时，打开软件做一键体检、清理、优化与排障。
- （以下为从 README 与代码推断，已由用户在访谈中默认确认）非专业用户为主，需要"安全、看得懂、不敢点坏"的工具。

## Product Purpose

司南工具箱（WINHELP）：完全免费、非盈利的 Windows 辅助工具，覆盖系统检测、清理优化、启动项管理、驱动管理、网络诊断、故障修复知识库、效率工具（重复文件查找/文件粉碎/截图标注等）与 AI 助手。成功 = 用户一次点击就能安全完成原本需要专业知识才能做的系统维护。

## Positioning

本地运行、操作安全、绝不自动删除个人文件：所有破坏性操作（清理、禁用、粉碎）均可逆或需确认。这是同类"全家桶"工具无法如实复制的立场。

## Operating Context

- 单机 Windows 桌面环境，无需安装 .NET 运行时（自包含发布）。
- 更新通过 GitHub Releases 分发（主源），蓝奏云为备源；应用内检查更新（GitHub Tags API）。
- 中文为主要界面语言（UiLanguage.cs 本地化体系）。

## Capabilities and Constraints

- 功能分区：设备与健康 / 系统维护 / 网络与排障 / 效率工具 / 智能与帮助 / 个性化。
- 多主题（默认/绿/橙/紫/粉/青/星空/极光）、背景壁纸、点击动画、关怀模式缩放——新视觉世界必须保留主题切换能力（ThemeManager 共享画刷单例机制）。
- 技术约束：WPF 架构不变；样式集中在 GlassTheme.xaml + ThemeManager.cs（DynamicResource 实时刷新）；严禁 UIElement.Opacity 做透明度（会把子元素变虚）。
- 安全约束：下载 URL 域名白名单（SafeUrl）、SHA-256 校验、DPAPI 保护密钥。
- 未决事实：无。

## Brand Commitments

- 名称「司南工具箱」、命名空间 WINHELP、AppData 数据目录均保留以兼容老用户。
- MIT 许可证；界面不使用 emoji 装饰；模块用「中文首字徽标」体系（如 清、启、网）。
- 开发者 YYRMM；AI 辅助开发、人工维护。

## Evidence on Hand

- README.md、MODULES.md、多份中文说明文档；AppIcon.ico；历史 Release 资产（GitHub YYRMMAYO/WINhelper）。
- 无真实用户证言/评测数据，不得虚构。

## Product Principles

1. 安全先于强大：任何操作可预期、可逆、有确认。
2. 一眼可懂：非专业用户不需要说明书就能完成核心任务。
3. 克制表达：信息密度服务于扫读，装饰不抢功能。
4. 本地优先：能力在本地完成，网络只用于更新与明确授权的 AI/诊断。
5. 兼容老用户：数据目录、设置、命名习惯跨版本稳定。
