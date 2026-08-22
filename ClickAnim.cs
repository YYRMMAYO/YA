// 司南工具箱 (WINHELP)
// Copyright (c) 2025-2026 YYRMM
// 本软件以 MIT 许可证发布，详见 LICENSE。
// 你可以自由使用、复制、修改和分发本软件（含商业用途），
// 但须保留版权与许可声明；本软件按“现状”提供，不含任何担保。

using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace WINHELP;

/// <summary>
/// 通用点击 / 悬停动画行为。
/// 通过附加属性 <see cref="IsEnabled"/> 开启：开启后元素在鼠标按下时轻微缩小（按压感），
/// 松开时以弹性回弹放大再归位（"Pop" 手感）；对可悬停元素（如首页卡片）还可设置 <see cref="HoverScale"/> 实现悬停微放大。
/// 仅修改元素的 RenderTransform（缩放），不与任何控件模板 / 背景冲突，可安全作用于全应用所有 Button 与可点击卡片。
/// <para>v5.9.1 状态完备：按下即捕获鼠标（拖出元素松开也能收到抬起事件）、
/// 动画完成后清除并直写终值（消除 HoldEnd 残留）、元素 Unloaded 时重置变换
/// （点击跳页导致元素中途离树时不会冻结在半程缩放上）。</para>
/// </summary>
public static class ClickAnim
{
    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled", typeof(bool), typeof(ClickAnim),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static readonly DependencyProperty HoverScaleProperty =
        DependencyProperty.RegisterAttached(
            "HoverScale", typeof(double), typeof(ClickAnim),
            new PropertyMetadata(1.0));

    public static readonly DependencyProperty PressScaleProperty =
        DependencyProperty.RegisterAttached(
            "PressScale", typeof(double), typeof(ClickAnim),
            new PropertyMetadata(0.94));

    public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

    public static double GetHoverScale(DependencyObject obj) => (double)obj.GetValue(HoverScaleProperty);
    public static void SetHoverScale(DependencyObject obj, double value) => obj.SetValue(HoverScaleProperty, value);

    public static double GetPressScale(DependencyObject obj) => (double)obj.GetValue(PressScaleProperty);
    public static void SetPressScale(DependencyObject obj, double value) => obj.SetValue(PressScaleProperty, value);

    private static readonly CubicEase EaseOut = new() { EasingMode = EasingMode.EaseOut };
    private static readonly BackEase BackPop = new() { EasingMode = EasingMode.EaseOut, Amplitude = 2.4 };

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        // Unloaded 定义在 FrameworkElement 上；非 FrameworkElement 的 UIElement 不订阅离树重置
        if (d is not UIElement el) return;
        var fe = el as FrameworkElement;
        if ((bool)e.NewValue)
        {
            el.RenderTransformOrigin = new Point(0.5, 0.5);
            el.PreviewMouseLeftButtonDown += OnPreviewDown;
            el.PreviewMouseLeftButtonUp += OnPreviewUp;
            el.MouseEnter += OnEnter;
            el.MouseLeave += OnLeave;
            el.LostMouseCapture += OnLostCapture;
            if (fe != null) fe.Unloaded += OnUnloadedReset;
        }
        else
        {
            el.PreviewMouseLeftButtonDown -= OnPreviewDown;
            el.PreviewMouseLeftButtonUp -= OnPreviewUp;
            el.MouseEnter -= OnEnter;
            el.MouseLeave -= OnLeave;
            el.LostMouseCapture -= OnLostCapture;
            if (fe != null) fe.Unloaded -= OnUnloadedReset;
        }
    }

    private static void OnPreviewDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not UIElement el) return;
        // 捕获鼠标：即使按住后拖出元素范围，抬起事件仍会送达本元素，
        // 保证回弹动画必然执行（否则会永久停留在按压缩放态）。
        // 注意：必须在「抬起」时延迟释放（见 OnPreviewUp）——若在预览阶段立即释放，
        // ButtonBase 会因捕获丢失而取消按压态，导致 Click 永远不触发（v6.0.0 回归修复）。
        if (!el.IsMouseCaptured) el.CaptureMouse();
        AnimateTo(el, GetPressScale(el), 0.09, EaseOut);
    }

    private static void OnPreviewUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not UIElement el) return;
        AnimateTo(el, el.IsMouseOver ? GetHoverScale(el) : 1.0, 0.28, BackPop);
        // 延迟到本轮输入事件处理完（ButtonBase 的抬起处理已跑完、Click 已触发）再释放捕获。
        el.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (el.IsMouseCaptured) el.ReleaseMouseCapture();
        }), System.Windows.Threading.DispatcherPriority.Input);
    }

    /// <summary>捕获被抢走（如弹出对话框 / 系统菜单）时立即回弹，不留按压态。</summary>
    private static void OnLostCapture(object sender, MouseEventArgs e)
    {
        if (sender is UIElement el)
            AnimateTo(el, el.IsMouseOver ? GetHoverScale(el) : 1.0, 0.22, EaseOut);
    }

    private static void OnEnter(object sender, MouseEventArgs e)
    {
        if (sender is UIElement el)
        {
            double hover = GetHoverScale(el);
            if (hover != 1.0) AnimateTo(el, hover, 0.18, EaseOut);
        }
    }

    private static void OnLeave(object sender, MouseEventArgs e)
    {
        if (sender is UIElement el && !el.IsMouseCaptured)
            AnimateTo(el, 1.0, 0.22, EaseOut);
    }

    /// <summary>
    /// 元素离开可视树（如点击卡片跳转页面）时，动画时钟随之停摆，
    /// 变换会冻结在半程值——这里强制清空动画并复位到恒等缩放，杜绝"回来后残影"。
    /// </summary>
    private static void OnUnloadedReset(object sender, RoutedEventArgs e)
    {
        if (sender is not UIElement el) return;
        if (el.RenderTransform is ScaleTransform s)
        {
            s.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            s.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            s.ScaleX = 1;
            s.ScaleY = 1;
        }
    }

    private static ScaleTransform GetScale(UIElement el)
    {
        if (el.RenderTransform is ScaleTransform st) return st;
        var ns = new ScaleTransform(1, 1);
        el.RenderTransform = ns;
        return ns;
    }

    private static void AnimateTo(UIElement el, double to, double seconds, IEasingFunction ease)
    {
        var s = GetScale(el);
        var dur = new Duration(TimeSpan.FromSeconds(seconds));
        var ax = new DoubleAnimation(to, dur) { EasingFunction = ease };
        var ay = new DoubleAnimation(to, dur) { EasingFunction = ease };
        // 完成后移除动画并直写终值：DoubleAnimation 默认 FillBehavior.HoldEnd，
        // 不清除的话属性会一直处于"被动画持有"状态，后续本地值改动会被遮蔽。
        ax.Completed += (_, _) => { s.BeginAnimation(ScaleTransform.ScaleXProperty, null); s.ScaleX = to; };
        ay.Completed += (_, _) => { s.BeginAnimation(ScaleTransform.ScaleYProperty, null); s.ScaleY = to; };
        s.BeginAnimation(ScaleTransform.ScaleXProperty, ax);
        s.BeginAnimation(ScaleTransform.ScaleYProperty, ay);
    }
}
