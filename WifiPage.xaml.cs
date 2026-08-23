// 司南工具箱 (WINHELP)
// Copyright (c) 2025-2026 YYRMM
// 本软件以 MIT 许可证发布，详见 LICENSE。
// 你可以自由使用、复制、修改和分发本软件（含商业用途），
// 但须保留版权与许可声明；本软件按“现状”提供，不含任何担保。

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WINHELP
{
    /// <summary>
    /// WifiPage.xaml 交互逻辑 — WiFi 密码查看（导航 key="wifi"）
    /// 通过 netsh wlan 只读查询本机已保存的 WLAN 配置文件与明文密码；
    /// 不写入 / 修改任何系统设置。显示密码前需通过 RiskGuard.ConfirmTwice 双重确认。
    /// </summary>
    public partial class WifiPage : UserControl
    {
        static WifiPage()
        {
            // netsh 输出为 OEM 代码页（中文系统 GBK），需注册代码页提供程序
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }

        public WifiPage()
        {
            InitializeComponent();
            RootGrid.Background = Brushes.Transparent;

            LstProfiles.SelectionChanged += (_, _) => ClearPassword();
            Loaded += (_, _) => _ = RefreshProfilesAsync();
        }

        private void ClearPassword()
        {
            TxtPassword.Text = "";
            SetStatus("");
        }

        private void SetStatus(string text) => TxtStatus.Text = text;

        // ===== netsh 查询 =====

        [DllImport("kernel32.dll")]
        private static extern uint GetOEMCP();

        /// <summary>运行只读 netsh wlan 命令并返回 OEM 编码输出。</summary>
        private static async Task<string> RunNetshAsync(string args)
        {
            return await Task.Run(() =>
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "netsh.exe",
                    Arguments = args,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                try
                {
                    psi.StandardOutputEncoding = Encoding.GetEncoding((int)GetOEMCP());
                    psi.StandardErrorEncoding = psi.StandardOutputEncoding;
                }
                catch { /* 编码不可用时回落默认 */ }

                using var p = Process.Start(psi)!;
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit(15000);
                if (!p.HasExited) { try { p.Kill(); } catch { } }
                return output + p.StandardError.ReadToEnd();
            });
        }

        /// <summary>解析 netsh 输出中「所有用户配置文件 / All User Profile」行 → 配置文件名列表。</summary>
        private static List<string> ParseProfiles(string output)
        {
            var names = new List<string>();
            foreach (var raw in output.Split('\n'))
            {
                var line = raw.TrimEnd();
                bool hit = line.Contains("所有用户配置文件") || line.Contains("All User Profile");
                if (!hit) continue;
                int idx = line.LastIndexOf(':');
                if (idx < 0 || idx == line.Length - 1) continue;
                var name = line[(idx + 1)..].Trim();
                if (name.Length > 0 && !names.Contains(name)) names.Add(name);
            }
            return names;
        }

        /// <summary>解析 netsh 输出中「关键内容 / Key Content」行 → 明文密码。</summary>
        private static string? ParsePassword(string output)
        {
            foreach (var raw in output.Split('\n'))
            {
                var line = raw.TrimEnd();
                if (!(line.Contains("关键内容") || line.Contains("Key Content"))) continue;
                int idx = line.LastIndexOf(':');
                if (idx < 0 || idx == line.Length - 1) continue;
                var pwd = line[(idx + 1)..].Trim();
                return pwd.Length > 0 ? pwd : null;
            }
            return null;
        }

        private async Task RefreshProfilesAsync()
        {
            BtnReveal.IsEnabled = false;
            BtnCopy.IsEnabled = false;
            TxtSsid.Text = "";
            TxtPassword.Text = "";
            SetStatus(UiLanguage.L("正在读取已保存的 WiFi 列表…", "Reading saved Wi-Fi list…"));

            try
            {
                string output = await RunNetshAsync("wlan show profiles");
                var profiles = ParseProfiles(output);

                LstProfiles.Items.Clear();
                if (profiles.Count == 0)
                {
                    SetStatus(UiLanguage.L(
                        "未找到已保存的 WiFi。可能是本机没有无线网卡（台式机常见），或从未连接过 WiFi。",
                        "No saved Wi-Fi found. This PC may have no wireless adapter (common on desktops) or has never connected to Wi-Fi."));
                    return;
                }

                foreach (var name in profiles)
                    LstProfiles.Items.Add(name);
                SetStatus(UiLanguage.L(
                    $"共找到 {profiles.Count} 个已保存的 WiFi。选择一个后点击「显示密码」。",
                    $"Found {profiles.Count} saved network(s). Select one and click Show password."));

                if (LstProfiles.Items.Count > 0) LstProfiles.SelectedIndex = 0;
                BtnReveal.IsEnabled = true;
            }
            catch (Exception ex)
            {
                App.LogCrash(ex, "WifiPage.RefreshProfiles");
                SetStatus(UiLanguage.L("读取失败：", "Failed to read: ") + ex.Message);
            }
        }

        private async void Btn_Refresh_Click(object sender, RoutedEventArgs e) => await RefreshProfilesAsync();

        private async void Btn_Reveal_Click(object sender, RoutedEventArgs e)
        {
            if (LstProfiles.SelectedItem is not string profile)
            {
                SetStatus(UiLanguage.L("请先在左侧选择一个 WiFi。", "Select a Wi-Fi network on the left first."));
                return;
            }

            // 显示明文密码属敏感信息：双重确认（面向新手的安全约定）
            if (!RiskGuard.ConfirmTwice(
                    UiLanguage.L("显示 WiFi 密码", "Show Wi-Fi password"),
                    UiLanguage.L($"即将以明文显示「{profile}」的连接密码，屏幕上可直接看到。确定继续吗？",
                                 $"The password of \"{profile}\" will be shown in plain text on screen. Continue?")))
            {
                return;
            }

            BtnReveal.IsEnabled = false;
            TxtPassword.Text = "";
            SetStatus(UiLanguage.L("正在查询密码…", "Querying password…"));
            try
            {
                string output = await RunNetshAsync($"wlan show profiles name=\"{profile.Replace("\"", "")}\" key=clear");
                var pwd = ParsePassword(output);
                TxtSsid.Text = profile;
                if (pwd != null)
                {
                    TxtPassword.Text = pwd;
                    BtnCopy.IsEnabled = true;
                    SetStatus(UiLanguage.L("查询成功。密码仅在本机显示，不会上传。",
                        "Done. The password is shown locally only and never uploaded."));
                }
                else
                {
                    SetStatus(UiLanguage.L("未能读到密码：该网络可能使用企业级认证（如 802.1X）或配置文件不完整。",
                        "Could not read a password: this network may use enterprise auth (e.g. 802.1X) or the profile is incomplete."));
                }
            }
            catch (Exception ex)
            {
                App.LogCrash(ex, "WifiPage.Reveal");
                SetStatus(UiLanguage.L("查询失败：", "Query failed: ") + ex.Message);
            }
            finally
            {
                BtnReveal.IsEnabled = true;
            }
        }

        private void Btn_Copy_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(TxtPassword.Text))
            {
                SetStatus(UiLanguage.L("还没有可复制的密码，请先点击「显示密码」。",
                    "Nothing to copy yet — click Show password first."));
                return;
            }
            try
            {
                Clipboard.SetText(TxtPassword.Text);
                SetStatus(UiLanguage.L("密码已复制到剪贴板，可直接粘贴给手机等设备连接 WiFi。",
                    "Password copied to clipboard — paste it on your phone to connect."));
            }
            catch (Exception ex)
            {
                App.LogCrash(ex, "WifiPage.Copy");
                SetStatus(UiLanguage.L("复制失败：", "Copy failed: ") + ex.Message);
            }
        }
    }
}
