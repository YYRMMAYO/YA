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
/// 松开时以弹性回弹放大再归位（“Pop”手感）；对可悬停元素（如首页卡片）还可设置 <see cref="HoverScale"/> 实现悬停微放大。
/// 仅修改元素的 RenderTransform（缩放），不与任何控件模板 / 背景冲突，可安全作用于全应用所有 Button 与可点击卡片。
/// <para>
/// v6.1.0 关键修复 —— <b>不再抢占鼠标捕获</b>。历史实现在预览按下阶段 <c>CaptureMouse()</c>，
/// 并在抬起后延迟到 <see cref="System.Windows.Threading.DispatcherPriority.Input"/> 才释放，后果有三：
/// <list type="number">
/// <item>按下与抬起之间元素若被移出可视树（分页切换、首页收藏重排、缓存页摘挂）或 UI 线程繁忙，
/// 抬起事件可能不再送达，释放逻辑随之丢失 —— 全局鼠标输入被永久路由到那个元素，
/// 其它按钮的 <c>Click</c> 永不触发（现象：页面很多地方点击不了，重启才好）。</item>
/// <item>回弹动画写在延迟回调里，UI 线程一忙就延后播放（现象：点击之后动画有延迟 / 卡半拍）。</item>
/// <item>按住即捕获会让元素被 WPF 视为「鼠标悬停」，从而触发 MouseEnter —— 悬停放大动画
/// （0.18s）会立刻覆盖按压缩小动画，首页卡片（HoverScale=1.02）按住时反而“变大”而非按下反馈。</item>
/// </list>
/// 缩放反馈本就不需要捕获：按下缩小、松开 / 移出元素 / 离树各自复位，交互语义完全等价，
/// 同时不再与 ScrollBar、TextBox、Slider 等自带捕获的控件争抢输入。
/// </para>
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

    // 时长刻意压短（v6.1.0）：按下 60ms 立刻有反馈，回弹 140ms 收干净，
    // 不再用 0.28s + Amplitude 2.4 的大幅过冲 —— 那是“点了半天才归位”的观感来源。
    private const double PressSeconds = 0.06;
    private const double ReleaseSeconds = 0.14;
    private const double HoverSeconds = 0.12;

    private static readonly CubicEase EaseOut = new() { EasingMode = EasingMode.EaseOut };
    private static readonly BackEase BackPop = new() { EasingMode = EasingMode.EaseOut, Amplitude = 1.15 };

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
        // 只做缩放反馈：不捕获鼠标（捕获会让后续输入全部灌给本元素，见类注释的 v6.1.0 说明）。
        if (sender is UIElement el) AnimateTo(el, GetPressScale(el), PressSeconds, EaseOut);
    }

    private static void OnPreviewUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is UIElement el)
            AnimateTo(el, el.IsMouseOver ? GetHoverScale(el) : 1.0, ReleaseSeconds, BackPop);
    }

    /// <summary>捕获被抢走（如弹出对话框 / 系统菜单 / ScrollBar 拖拽）时立即回弹，不留按压态。</summary>
    private static void OnLostCapture(object sender, MouseEventArgs e)
    {
        if (sender is UIElement el)
            AnimateTo(el, el.IsMouseOver ? GetHoverScale(el) : 1.0, HoverSeconds, EaseOut);
    }

    private static void OnEnter(object sender, MouseEventArgs e)
    {
        if (sender is UIElement el)
        {
            double hover = GetHoverScale(el);
            if (hover != 1.0) AnimateTo(el, hover, HoverSeconds, EaseOut);
        }
    }

    /// <summary>移出元素（含“按住后拖出”）时复位：无捕获也能在拖出瞬间回弹。</summary>
    private static void OnLeave(object sender, MouseEventArgs e)
    {
        if (sender is UIElement el && !el.IsMouseCaptured)
            AnimateTo(el, 1.0, HoverSeconds, EaseOut);
    }

    /// <summary>
    /// 元素离开可视树（如点击卡片跳转页面、首页收藏重排）时，动画时钟随之停摆，
    /// 变换会冻结在半程值——这里强制清空动画并复位到恒等缩放，杜绝“回来后残影”。
    /// </summary>
    private static void OnUnloadedReset(object sender, RoutedEventArgs e)
    {
        if (sender is not UIElement el) return;
        if (el.RenderTransform is not ScaleTransform s) return;
        // 先摘掉可能冻结在半程的动画时钟，再复位（顺序不能反，否则本地值会被动画遮蔽）
        s.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        s.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        s.ScaleX = 1;
        s.ScaleY = 1;
    }

    private static ScaleTransform GetScale(UIElement el)
    {
        if (el.RenderTransform is ScaleTransform st) return st;
        var ns = new ScaleTransform(1, 1);
        el.RenderTransform = ns;
        return ns;
    }

    /// <summary>
    /// 把缩放动画推到目标值。
    /// v6.1.0：改为「直写基础值 + <see cref="FillBehavior.Stop"/>」——
    /// 动画结束时属性自然回落到基础值（正是目标值），因此不再需要 Completed 回调去
    /// 摘动画 / 补终值（旧写法每次交互要多分配 4 个委托并两次改写动画时钟，是额外的卡顿来源）。
    /// 起点显式取当前实际值（含正在播放的动画值），保证连续按下 / 松开时动画顺滑接续。
    /// </summary>
    private static void AnimateTo(UIElement el, double to, double seconds, IEasingFunction ease)
    {
        var s = GetScale(el);
        var dur = new Duration(TimeSpan.FromSeconds(seconds));
        double fromX = s.ScaleX, fromY = s.ScaleY;
        // 基础值 = 终值：动画被替换或结束时都落到终值，不会残留半程缩放。
        s.ScaleX = to;
        s.ScaleY = to;
        s.BeginAnimation(ScaleTransform.ScaleXProperty,
            new DoubleAnimation(fromX, to, dur) { EasingFunction = ease, FillBehavior = FillBehavior.Stop });
        s.BeginAnimation(ScaleTransform.ScaleYProperty,
            new DoubleAnimation(fromY, to, dur) { EasingFunction = ease, FillBehavior = FillBehavior.Stop });
    }
}
