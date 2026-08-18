// 司南工具箱 (WINHELP)
// Copyright (c) 2025-2026 YYRMM
// 本软件以 MIT 许可证发布，详见 LICENSE。

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace WINHELP
{
    /// <summary>
    /// 忙碌状态按钮助手（v5.8.0，impeccable 状态完备检查）。
    /// 为「一键优化」等长耗时操作提供完整的 loading 反馈：
    /// 按钮内容切换为「转圈 + 文案」，同时禁用按钮并降低透明度，
    /// 避免重复点击堆叠任务、也避免用户误以为程序无响应。
    /// </summary>
    public static class BusyButton
    {
        /// <summary>
        /// 切换按钮为忙碌（转圈 + 忙碌文案 + 禁用）或空闲（恢复原文案）。
        /// 忙碌态通过「内容已是 StackPanel」判重，重复调用不重建内容。
        /// </summary>
        public static void SetBusy(Button button, bool busy,
                                   string idleZh, string idleEn,
                                   string busyZh, string busyEn,
                                   Color spinnerColor)
        {
            if (button == null) return;

            if (busy)
            {
                if (button.Content is string) // 防重入：已处于忙碌态则跳过
                {
                    button.Content = BuildBusyContent(busyZh, busyEn, spinnerColor);
                }
                button.IsEnabled = false;
            }
            else
            {
                button.Content = UiLanguage.L(idleZh, idleEn);
                button.IsEnabled = true;
            }
        }

        /// <summary>构建「转圈 + 文案」的按钮内容（转圈 Stroke 按前景色传入）。</summary>
        private static StackPanel BuildBusyContent(string busyZh, string busyEn, Color spinnerColor)
        {
            var spinner = new Path
            {
                Style = (Style)Application.Current.FindResource("SpinnerRing"),
                Stroke = new SolidColorBrush(spinnerColor),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 7, 0),
            };
            var text = new TextBlock
            {
                Text = UiLanguage.L(busyZh, busyEn),
                VerticalAlignment = VerticalAlignment.Center,
                // Foreground 继承按钮前景色（白字按钮→白字；强调字按钮→强调色）
            };
            var sp = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            sp.Children.Add(spinner);
            sp.Children.Add(text);
            return sp;
        }
    }
}
