// 司南工具箱 (WINHELP)
// Copyright (c) 2025-2026 YYRMM
// 本软件以 MIT 许可证发布，详见 LICENSE。
// 你可以自由使用、复制、修改和分发本软件（含商业用途），
// 但须保留版权与许可声明；本软件按“现状”提供，不含任何担保。
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Threading;

namespace WINHELP
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : System.Windows.Application
    {
        private NotifyIcon? _notifyIcon;
        private MainWindow? _mainWindow;

        /// <summary>
        /// 单实例互斥锁。与 Inno Setup 脚本的 AppMutex=YayuToolboxMutex 同名，
        /// 安装程序升级时也能检测到运行中的实例并自动关闭（配合 CloseApplications）。
        /// </summary>
        private Mutex? _singleInstanceMutex;
        private bool _ownsSingleInstance;

        protected override void OnStartup(StartupEventArgs e)
        {
            // 安装全局异常捕获：任何线程上的未处理异常都会被记录到 crash.log，
            // UI 线程异常还会被标记为已处理并弹出提示，避免“闪退”（直接关闭、无任何信息）。
            InstallGlobalExceptionHandlers();

            // v5.2.0 单实例保护：双击图标、快捷方式或误触多次启动时，
            // 检测到已有一个实例在运行 → 不创建新进程窗口，激活已有窗口后立即退出。
            // 修复“多次启动出现多个进程/多个窗口”的问题。
            try
            {
                _singleInstanceMutex = new Mutex(true, "YayuToolboxMutex", out bool createdNew);
                _ownsSingleInstance = createdNew;
                if (!createdNew)
                {
                    ActivateExistingInstance();
                    Shutdown();
                    return;
                }
            }
            catch (AbandonedMutexException)
            {
                // 上一个实例异常退出导致互斥锁被遗弃：本实例可安全接管
                _ownsSingleInstance = true;
            }
            catch
            {
                // 互斥锁创建失败（极少见）：不阻塞正常启动，退回多实例行为
                _ownsSingleInstance = false;
            }

            // base.OnStartup 必须调用一次（处理命令行、触发 Startup 事件等），且使用真实参数 e。
            base.OnStartup(e);

            // 1. 第一时间展示启动动画：点击软件优先播放动画，后台继续启动软件。
            //    这样即使后续初始化略有耗时，用户也能立刻获得"程序已启动"的反馈，
            //    主观上显著改善"启动响应慢"的体感。
            var splash = new SplashWindow();
            splash.Show();

            // 2. 将后续较重的初始化移到后台异步流程，避免阻塞启动动画的首帧渲染。
            _ = StartupCoreAsync(splash);
        }

        /// <summary>
        /// 启动核心流程（在启动动画呈现后于后台继续）。
        /// 逻辑与原 OnStartup 的同步流程一致，仅改为 async 以不阻塞启动动画。
        /// </summary>
        private async Task StartupCoreAsync(SplashWindow splash)
        {
            // 让启动动画先播放约 0.5s，给用户明确的"已启动"反馈，再继续后台启动。
            await Task.Delay(500);

            try
            {
                // 1. 加载主题配置
                ThemeManager.Load();
                // 1.0 应用已保存的全局界面字体（在首个窗口显示前生效）
                ThemeManager.ApplyFont();

            // 1.05 注册玻璃共享画刷到 Application.Resources
            //      （必须在首个窗口 Show 之前调用，DynamicResource 才能解析）
            ThemeManager.RegisterGlassResources();

            // 1.06 若开启「跟随系统深浅色」，订阅系统主题变化（P1-7）
            ThemeManager.InitFollowSystem();

            // 1.1 加载 UI 语言（中文 / 英文）
            UiLanguage.Load();

            // 2. 加载应用设置
            SettingsManager.Load();

            // 2.05 加载插件清单（New B：轻量扩展机制，无插件时静默跳过）
            PluginLoader.Load();

            // 2.1 加载陪伴运行（小窗模式）设置
            CompanionSettingsManager.Load();

            // 2.2 加载 Agent 助手（自定义 API）设置
            AgentSettingsManager.Load();

            // 3. 应用开机自动启动（同步注册表与设置）
            SettingsManager.SetAutoStart(SettingsManager.Current.AutoStart);

            // 4. 从 SiteFinderPage "软件版本"文字模块初始化版本号（版本检测的检测路径）
            //    实际解析（构造隐藏的 SiteFinderPage 实例）开销较大，推迟到首帧渲染后执行。

            // 5. 创建系统托盘图标（v4.9.1：推迟到主窗口首帧渲染后执行 ——
            //    Icon.ExtractAssociatedIcon 需从 193MB 单文件 exe 提取图标，排在 Show 前会拖慢主窗口出现；
            //    延迟到 Loaded 之后用 Background 优先级执行，不阻塞首屏）
            // SetupTrayIcon();

            // 6. 创建并显示主窗口
            _mainWindow = new MainWindow();
            _mainWindow.Show();

            // 6.x 主窗口首帧渲染完成即淡出启动动画（不再固定等 250ms，减少无谓等待；
            //    用 ContentRendered 信号替代，首帧稳定就切换，最多兜底等 3s 防止事件缺失）
            var firstFrame = new System.Threading.Tasks.TaskCompletionSource<bool>();
            void OnRendered(object? s, EventArgs e)
            {
                if (_mainWindow != null) _mainWindow.ContentRendered -= OnRendered;
                firstFrame.TrySetResult(true);
            }
            _mainWindow.ContentRendered += OnRendered;
            await Task.WhenAny(firstFrame.Task, Task.Delay(3000));
            splash?.FadeOutAndClose();

            // 6.x 启动后的非关键初始化：推迟到首帧渲染（Loaded）之后执行，
            //      避免阻塞主窗口首次呈现，显著提升启动响应速度。
            //      注：Dispatcher.BeginInvoke 返回可 await 的 DispatcherOperation，
            //      此处为刻意"即发即弃"，用 _ = 丢弃返回值以消除 CS4014 警告。
            _ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
            {
                try
                {
                    // 5. 创建系统托盘图标（推迟到主窗口首帧后，见上文注释）
                    SetupTrayIcon();

                    // 4. 解析软件版本号
                    SiteFinderPage.EnsureVersionInitialized();

                    // 4.1 记录/补齐版本历史
                    UpgradeTracker.Initialize();

                    // 6.1 注册全局热键 Ctrl+Alt+C，可从托盘一键切换陪伴运行小窗
                    var helper = new System.Windows.Interop.WindowInteropHelper(_mainWindow);
                    CompanionManager.RegisterGlobalHotkey(helper.Handle);

                    // 6.3 启动定时自动优化计划（N5）：按 SettingsManager 中的计划设置，
                    //     在运行期每分钟检查一次并在命中时间时执行一键优化。
                    SchedulerManager.Start();

                    // 7. 如果开启了自动检查更新，启动后自动检测
                    if (SettingsManager.Current.AutoCheckUpdate)
                        _ = UpdateManager.CheckAsync();

                    // 8. 用实际注册成功的全局热键更新主窗口导航提示
                    var hk = CompanionManager.HotkeyLabel;
                    if (!string.IsNullOrEmpty(hk) && _mainWindow != null)
                        _mainWindow.NavCompanion.ToolTip = $"陪伴运行小窗（{hk} 或 F11）";

                    // 9. 冒烟测试钩子：WINHELP_HOTKEY_DEBUG=1 → 写入热键注册 marker 文件
                    if (Environment.GetEnvironmentVariable("WINHELP_HOTKEY_DEBUG") == "1")
                    {
                        try
                        {
                            var marker = Path.Combine(Path.GetTempPath(), "winhelp_hotkey_debug.txt");
                            File.WriteAllText(marker, CompanionManager.HotkeyLabel ?? "registered");
                        }
                        catch { }
                    }

                    // 10. 冒烟测试钩子：WINHELP_COMPANION_AUTO=enter-exit → 自动进入陪伴模式数秒后退出
                    if (Environment.GetEnvironmentVariable("WINHELP_COMPANION_AUTO") == "enter-exit")
                    {
                        Dispatcher.BeginInvoke(DispatcherPriority.Background, async () =>
                        {
                            try
                            {
                                await Task.Delay(800);
                                CompanionManager.Enter();
                                await Task.Delay(4500);
                                CompanionManager.Exit();
                            }
                            catch { }
                        });
                    }

                }
                catch (Exception ex)
                {
                    LogCrash(ex, "App.OnStartup.Deferred");
                }
            });
            }
            catch (Exception ex)
            {
                // 启动期致命异常：记录到 crash.log 并提示用户，避免“闪退”无信息。
                LogCrash(ex, "App.OnStartup");
                try
                {
                    splash?.Close();
                    System.Windows.MessageBox.Show(
                        "程序启动时发生错误，详情已记录到日志文件。\n\n" + ex.Message,
                        "司南工具箱启动失败", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                catch { }
                Shutdown();
            }
        }

        // ===== 全局异常捕获 =====

        /// <summary>
        /// 找到已运行的实例并把它的主窗口带到前台（最小化/隐藏时恢复显示）。
        /// 找不到则静默退出，避免弹出无意义错误。
        /// </summary>
        private static void ActivateExistingInstance()
        {
            try
            {
                var self = Process.GetCurrentProcess();
                foreach (var p in Process.GetProcessesByName(self.ProcessName))
                {
                    if (p.Id == self.Id) continue;
                    IntPtr h = p.MainWindowHandle;
                    if (h == IntPtr.Zero)
                    {
                        // 主窗口句柄可能尚未创建（启动中），稍作等待再查一次
                        p.Refresh();
                        h = p.MainWindowHandle;
                    }
                    if (h == IntPtr.Zero) continue;
                    ShowWindow(h, 9);        // SW_RESTORE：从最小化/隐藏恢复
                    SetForegroundWindow(h);  // 置顶并聚焦
                    break;
                }
            }
            catch { /* 激活失败不影响本实例退出 */ }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        private static string CrashLogDir
            => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WINHELP");

        /// <summary>
        /// 安装三层异常捕获：
        /// - Dispatcher.UnhandledException：UI 线程未处理异常 → 标记已处理 + 弹提示，不让程序“闪退”。
        /// - AppDomain.CurrentDomain.UnhandledException：非 UI 线程（如定时器/后台线程）未处理异常 → 记录日志。
        /// - TaskScheduler.UnobservedTaskException：Fire-and-forget 任务异常 → 记录并标记为已观察，避免进程被终止。
        /// 任何异常都会写入 %LOCALAPPDATA%/WINHELP/crash.log（含时间、类型、消息、完整堆栈）。
        /// </summary>
        private void InstallGlobalExceptionHandlers()
        {
            Dispatcher.UnhandledException += (_, args) =>
            {
                // UI 线程异常：记录并“吞掉”，使程序继续运行而非直接关闭。
                LogCrash(args.Exception, "Dispatcher.UnhandledException");
                args.Handled = true;
                try
                {
                    System.Windows.MessageBox.Show(
                        "发生了一个界面错误，已记录到日志；程序将继续运行。\n如频繁出现，请反馈此问题。\n\n" + args.Exception.Message,
                        "司南工具箱运行提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                catch { /* 弹窗失败也不能再抛出 */ }
            };

            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            {
                var ex = args.ExceptionObject as Exception ?? new Exception("Unknown non-UI exception");
                LogCrash(ex, "AppDomain.CurrentDomain.UnhandledException" +
                    (args.IsTerminating ? " (terminating)" : ""));
                // 非 UI 线程致命异常无法恢复，但已记录；若尚未终止，弹出一个提示。
                if (!args.IsTerminating)
                {
                    try
                    {
                        Dispatcher.Invoke(() => System.Windows.MessageBox.Show(
                            "发生了一个后台错误，已记录到日志。\n\n" + ex.Message,
                            "司南工具箱运行提示", MessageBoxButton.OK, MessageBoxImage.Warning));
                    }
                    catch { }
                }
            };

            TaskScheduler.UnobservedTaskException += (_, args) =>
            {
                // Fire-and-forget 的 Task 异常：记录并标记为已观察，防止进程被终止。
                LogCrash(args.Exception, "TaskScheduler.UnobservedTaskException");
                args.SetObserved();
            };
        }

        /// <summary>把异常信息追加写入 crash.log（文件锁保护，避免多进程并发写入冲突）。</summary>
        internal static void LogCrash(Exception ex, string context)
        {
            try
            {
                Directory.CreateDirectory(CrashLogDir);
                var path = Path.Combine(CrashLogDir, "crash.log");

                // v5.4.0：日志轮转——超 1MB 时把旧日志改名 .old（保留最近一份），
                // 防止长期运行无限增长拖垮 BugReportPage 的全量读取
                try
                {
                    if (new FileInfo(path).Length > 1_000_000)
                    {
                        var old = path + ".old";
                        try { if (File.Exists(old)) File.Delete(old); } catch { }
                        try { File.Move(path, old); } catch { }
                    }
                }
                catch { }

                var sb = new System.Text.StringBuilder();
                sb.AppendLine("========== " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ==========");
                sb.AppendLine("Context : " + context);
                sb.AppendLine("Type    : " + ex.GetType().FullName);
                // v5.4.0：消息与堆栈脱敏（用户名 / 个人目录），防反馈渠道被动收集隐私（安全审计 P3）
                sb.AppendLine("Message : " + SanitizeCrashText(ex.Message));
                sb.AppendLine("Stack   : " + SanitizeCrashText(ex.StackTrace));
                if (ex.InnerException != null)
                {
                    sb.AppendLine("Inner   : " + ex.InnerException.GetType().FullName + " | " + SanitizeCrashText(ex.InnerException.Message));
                    sb.AppendLine("InnerStk: " + SanitizeCrashText(ex.InnerException.StackTrace));
                }
                sb.AppendLine();
                // 用 FileShare.ReadWrite 让另一个实例也能写入，不互相阻塞。
                using var fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                using var sw = new StreamWriter(fs);
                sw.Write(sb.ToString());
                sw.Flush();
            }
            catch { /* 日志写入失败不应引发二次异常 */ }
        }

        /// <summary>crash.log 隐私脱敏：用户名与个人目录路径替换为占位符。</summary>
        internal static string SanitizeCrashText(string? text)
        {
            if (string.IsNullOrEmpty(text)) return text ?? "";
            try
            {
                var s = text;
                var user = Environment.UserName;
                if (!string.IsNullOrEmpty(user)) s = s.Replace(user, "<user>", StringComparison.OrdinalIgnoreCase);
                var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!string.IsNullOrEmpty(home)) s = s.Replace(home, "<userprofile>", StringComparison.OrdinalIgnoreCase);
                var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (!string.IsNullOrEmpty(local)) s = s.Replace(local, "<localappdata>", StringComparison.OrdinalIgnoreCase);
                var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                if (!string.IsNullOrEmpty(appData)) s = s.Replace(appData, "<appdata>", StringComparison.OrdinalIgnoreCase);
                return s;
            }
            catch { return text ?? ""; }
        }

        /// <summary>创建系统托盘图标</summary>
        private void SetupTrayIcon()
        {
            _notifyIcon = new NotifyIcon
            {
                Text = UpdateManager.FullVersion,
                Visible = true
            };

            // 尝试从程序集提取图标
            try
            {
                var exePath = Environment.ProcessPath
                    ?? Path.Combine(AppContext.BaseDirectory, AppDomain.CurrentDomain.FriendlyName);
                _notifyIcon.Icon = Icon.ExtractAssociatedIcon(exePath);
            }
            catch
            {
                // 使用默认图标
                _notifyIcon.Icon = SystemIcons.Application;
            }

            // 双击托盘图标恢复窗口
            _notifyIcon.DoubleClick += (s, e) =>
            {
                if (CompanionManager.IsInCompanionMode)
                    CompanionManager.Exit();        // 陪伴模式下双击托盘 → 返回正常程序
                else
                    _mainWindow?.RestoreFromTray();
            };

            // 右键菜单
            var contextMenu = new ContextMenuStrip();

            var showItem = new ToolStripMenuItem("显示主窗口");
            showItem.Click += (s, e) =>
            {
                if (CompanionManager.IsInCompanionMode)
                    CompanionManager.Exit();
                else
                    _mainWindow?.RestoreFromTray();
            };
            contextMenu.Items.Add(showItem);

            var companionItem = new ToolStripMenuItem("陪伴运行（小窗）");
            companionItem.Click += (s, e) => CompanionManager.Toggle();
            contextMenu.Items.Add(companionItem);

            contextMenu.Items.Add(new ToolStripSeparator());

            var exitItem = new ToolStripMenuItem("退出司南工具箱");
            exitItem.Click += (s, e) => ExitApplication();
            contextMenu.Items.Add(exitItem);

            _notifyIcon.ContextMenuStrip = contextMenu;
        }

        /// <summary>退出应用程序</summary>
        private void ExitApplication()
        {
            _notifyIcon?.Dispose();
            _notifyIcon = null;

            // 使用 ForceClose 跳过托盘隐藏逻辑
            _mainWindow?.ForceClose();
            _mainWindow = null;

            Shutdown();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            // 停止定时自动优化计划（System.Timers.Timer 需显式释放，否则句柄残留到进程退出）
            try { SchedulerManager.Stop(); } catch { }
            // v5.4.0：退出前立即写盘设置（防抖保存的挂起数据不丢失）
            try { SettingsManager.SaveNow(); } catch { }

            // 释放单实例互斥锁（仅当本实例真正持有它）
            try
            {
                if (_ownsSingleInstance && _singleInstanceMutex != null)
                    _singleInstanceMutex.ReleaseMutex();
                _singleInstanceMutex?.Dispose();
            }
            catch { /* 释放失败无碍，进程退出时系统会自动回收 */ }
            _singleInstanceMutex = null;

            // 注销全局热键
            CompanionManager.UnregisterGlobalHotkey();
            _notifyIcon?.Dispose();
            _notifyIcon = null;
            base.OnExit(e);
        }
    }
}
