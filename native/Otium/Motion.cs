using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace Otium;

/// How things move. All of it is played by Windows' own compositor, so nothing here costs time on the app's thread or runs while nothing changes.
/// Whoever has animations switched off in Windows gets none.
public static class Motion
{
    static Visual V(UIElement el) { var v = ElementCompositionPreview.GetElementVisual(el); ElementCompositionPreview.SetIsTranslationEnabled(el, true); return v; }
    static CubicBezierEasingFunction Out(Compositor c) => c.CreateCubicBezierEasingFunction(new(0.16f, 1), new(0.3f, 1));

    /// Comes in from a little way off.
    public static void Enter(UIElement el, float x = 0, float y = 24, int delay = 0, int ms = 460)
    {
        if (!Look.Motion) return;
        var v = V(el); var c = v.Compositor; var ease = Out(c);
        var m = c.CreateVector3KeyFrameAnimation(); m.InsertKeyFrame(0, new(x, y, 0)); m.InsertKeyFrame(1, Vector3.Zero, ease); m.Duration = TimeSpan.FromMilliseconds(ms);
        var o = c.CreateScalarKeyFrameAnimation(); o.InsertKeyFrame(0, 0); o.InsertKeyFrame(1, 1, ease); o.Duration = TimeSpan.FromMilliseconds(ms * 0.7);
        m.DelayTime = o.DelayTime = TimeSpan.FromMilliseconds(delay); m.DelayBehavior = o.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        v.StartAnimation("Translation", m); v.StartAnimation("Opacity", o);
    }
    /// Goes, and says when it is gone.
    public static void Leave(UIElement el, float x, float y, Action then, int ms = 170)
    {
        if (!Look.Motion) { then(); return; }
        var v = V(el); var c = v.Compositor; var batch = c.CreateScopedBatch(CompositionBatchTypes.Animation); var ease = c.CreateCubicBezierEasingFunction(new(0.4f, 0), new(1, 1));
        var m = c.CreateVector3KeyFrameAnimation(); m.InsertKeyFrame(1, new(x, y, 0), ease); m.Duration = TimeSpan.FromMilliseconds(ms);
        var o = c.CreateScalarKeyFrameAnimation(); o.InsertKeyFrame(1, 0, ease); o.Duration = TimeSpan.FromMilliseconds(ms);
        v.StartAnimation("Translation", m); v.StartAnimation("Opacity", o); batch.End();
        batch.Completed += (_, _) => { then(); Rest(el); };
    }
    public static void Rest(UIElement el) { if (!Look.Motion) return; var v = V(el); v.StopAnimation("Translation"); v.StopAnimation("Opacity"); v.Opacity = 1; el.Translation = Vector3.Zero; v.Properties.InsertVector3("Translation", Vector3.Zero); }          // the element still reads zero while its picture stands where the animation stopped, so the picture is told too

    /// Grows or shrinks like something on a spring.
    public static void Spring(UIElement el, float to, float damping = 0.6f, int period = 46)
    {
        if (!Look.Motion) return;
        var v = ElementCompositionPreview.GetElementVisual(el); v.CenterPoint = new(el.ActualSize.X / 2, el.ActualSize.Y / 2, 0);
        var a = v.Compositor.CreateSpringVector3Animation(); a.FinalValue = new(to, to, 1); a.DampingRatio = damping; a.Period = TimeSpan.FromMilliseconds(period); v.StartAnimation("Scale", a);
    }
    public static void Pop(UIElement el)
    {
        if (!Look.Motion) return;
        var v = ElementCompositionPreview.GetElementVisual(el); v.CenterPoint = new(el.ActualSize.X / 2, el.ActualSize.Y / 2, 0); v.Scale = new(0.55f, 0.55f, 1); Spring(el, 1, 0.42f, 52);
    }
    /// A picture can arrive after its screen was closed: then there is nothing left to fade.
    public static void FadeIn(UIElement? el, int ms = 260, int delay = 0)
    {
        if (el is null || !Look.Motion) return;
        Microsoft.UI.Composition.Visual v; try { v = ElementCompositionPreview.GetElementVisual(el); } catch (ArgumentException) { return; }        // Windows has already put it away
        var o = v.Compositor.CreateScalarKeyFrameAnimation(); o.InsertKeyFrame(0, 0); o.InsertKeyFrame(1, 1); o.Duration = TimeSpan.FromMilliseconds(ms); o.DelayTime = TimeSpan.FromMilliseconds(delay); o.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay; v.StartAnimation("Opacity", o);
    }
    public static void FadeOut(UIElement el, int ms) { if (!Look.Motion) return; var v = ElementCompositionPreview.GetElementVisual(el); var o = v.Compositor.CreateScalarKeyFrameAnimation(); o.InsertKeyFrame(1, 0); o.Duration = TimeSpan.FromMilliseconds(ms); v.StartAnimation("Opacity", o); }
    /// A bar that grows to its length, from the left or from the bottom.
    public static void Grow(FrameworkElement el, bool up = false, int delay = 0)
    {
        if (!Look.Motion) return;
        el.Loaded += (_, _) =>
        {
            var v = ElementCompositionPreview.GetElementVisual(el); v.CenterPoint = new(0, up ? (float)el.ActualHeight : 0, 0);
            var a = v.Compositor.CreateVector3KeyFrameAnimation(); a.InsertKeyFrame(0, up ? new(1, 0, 1) : new(0, 1, 1)); a.InsertKeyFrame(1, Vector3.One, Out(v.Compositor)); a.Duration = TimeSpan.FromMilliseconds(700); a.DelayTime = TimeSpan.FromMilliseconds(delay); a.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay; v.StartAnimation("Scale", a);
        };
    }
    /// A number that runs up to its value.
    public static void Count(TextBlock t, double to)
    {
        if (!Look.Motion || to < 5) return;
        var from = Environment.TickCount64; var clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) }; t.Text = "0";
        clock.Tick += (_, _) => { var x = Math.Min(1, (Environment.TickCount64 - from) / 900.0); t.Text = (to * (1 - Math.Pow(1 - x, 4))).ToString("N0"); if (x >= 1) clock.Stop(); }; clock.Start();
    }
    /// One move with everything in it: from there to where it stands (`into`), or from where it stands to there. A turn goes round the upright axis (`Depth` on what holds it), a spin like a wheel.
    public static void Move(FrameworkElement el, bool into, double x = 0, double y = 0, double scale = 1, double spin = 0, double turn = 0, bool fade = true, int delay = 0, int ms = 700, bool back = false, double cx = 0.5, double cy = 0.5, Action? then = null)
    {
        if (!Look.Motion) { then?.Invoke(); return; }
        var v = V(el); var c = v.Compositor; var batch = then is null ? null : c.CreateScopedBatch(CompositionBatchTypes.Animation);
        var ease = !into ? c.CreateCubicBezierEasingFunction(new(0.5f, 0), new(0.8f, 0.4f)) : back ? c.CreateCubicBezierEasingFunction(new(0.3f, 1.35f), new(0.5f, 1)) : Out(c);
        void Middle() => v.CenterPoint = new((float)(el.ActualWidth * cx), (float)(el.ActualHeight * cy), 0); if (el.ActualWidth > 0) Middle(); el.SizeChanged += (_, _) => Middle();
        void Play(string what, KeyFrameAnimation a, double share = 1) { a.Duration = TimeSpan.FromMilliseconds(ms * share); a.DelayTime = TimeSpan.FromMilliseconds(delay); if (into) a.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay; v.StartAnimation(what, a); }
        void Three(string what, Vector3 there, Vector3 here) { var a = c.CreateVector3KeyFrameAnimation(); if (into) a.InsertKeyFrame(0, there); a.InsertKeyFrame(1, into ? here : there, ease); Play(what, a); }
        void One(string what, float there, float here, double share = 1) { var a = c.CreateScalarKeyFrameAnimation(); if (into) a.InsertKeyFrame(0, there); a.InsertKeyFrame(1, into ? here : there, ease); Play(what, a, share); }
        if (x != 0 || y != 0) Three("Translation", new((float)x, (float)y, 0), Vector3.Zero); if (scale != 1) Three("Scale", new((float)scale, (float)scale, 1), Vector3.One);
        if (spin != 0 || turn != 0) { v.RotationAxis = turn != 0 ? Vector3.UnitY : Vector3.UnitZ; One("RotationAngleInDegrees", (float)(turn != 0 ? turn : spin), 0); }
        if (fade) One("Opacity", 0, 1, into ? 0.45 : 1); if (batch is not null) { batch.End(); batch.Completed += (_, _) => then!(); }
    }
    /// What turns inside this is seen from in front of its middle, not flat.
    public static void Depth(FrameworkElement el, float far = 1500)
    {
        if (!Look.Motion) return; var v = ElementCompositionPreview.GetElementVisual(el);
        el.SizeChanged += (_, e) => { float w = (float)e.NewSize.Width / 2, h = (float)e.NewSize.Height / 2; var see = Matrix4x4.Identity; see.M34 = -1 / far; v.TransformMatrix = Matrix4x4.CreateTranslation(-w, -h, 0) * see * Matrix4x4.CreateTranslation(w, h, 0); };
    }
    /// A slot: what moves in it is only seen inside it. A little room is left for the tails of letters.
    public static FrameworkElement Slot(FrameworkElement el, double room)
    {
        if (!Look.Motion) return el; var hold = new Grid { Children = { el } }; var v = ElementCompositionPreview.GetElementVisual(hold); var c = v.Compositor.CreateInsetClip(); c.TopInset = c.BottomInset = -(float)room; c.LeftInset = c.RightInset = -(float)room * 2; v.Clip = c; return hold;
    }
    /// A bar that goes back to where it grew from.
    public static void Sink(FrameworkElement el, bool up, int delay = 0)
    {
        if (!Look.Motion) return; var v = ElementCompositionPreview.GetElementVisual(el); v.CenterPoint = new(0, up ? (float)el.ActualHeight : 0, 0);
        var a = v.Compositor.CreateVector3KeyFrameAnimation(); a.InsertKeyFrame(1, up ? new(1, 0, 1) : new(0, 1, 1), v.Compositor.CreateCubicBezierEasingFunction(new(0.5f, 0), new(0.8f, 0.4f))); a.Duration = TimeSpan.FromMilliseconds(300); a.DelayTime = TimeSpan.FromMilliseconds(delay); v.StartAnimation("Scale", a);
    }
    /// On and on in one direction, as slowly as a cloud.
    public static void Drift(UIElement el, double x, double y, double seconds) { if (!Look.Motion) return; var v = V(el); var a = v.Compositor.CreateVector3KeyFrameAnimation(); a.InsertKeyFrame(0, Vector3.Zero); a.InsertKeyFrame(1, new((float)x, (float)y, 0), v.Compositor.CreateCubicBezierEasingFunction(new(0.2f, 0.2f), new(0.6f, 1))); a.Duration = TimeSpan.FromSeconds(seconds); v.StartAnimation("Translation", a); }
    /// One after the other.
    public static void Cascade(IEnumerable<UIElement> all, float x = 0, float y = 22, int step = 45, int from = 0) { var i = 0; foreach (var e in all) Enter(e, x, y, from + Math.Min(i++, 12) * step); }

    /// A new picture settles into place.
    public static void Settle(FrameworkElement el, float from = 1.07f)
    {
        if (!Look.Motion || el.ActualWidth < 1) return;
        var v = ElementCompositionPreview.GetElementVisual(el); v.CenterPoint = new((float)el.ActualWidth * 0.6f, (float)el.ActualHeight * 0.4f, 0);
        var a = v.Compositor.CreateVector3KeyFrameAnimation(); a.InsertKeyFrame(0, new(from, from, 1)); a.InsertKeyFrame(1, Vector3.One, v.Compositor.CreateCubicBezierEasingFunction(new(0.12f, 0.8f), new(0.2f, 1))); a.Duration = TimeSpan.FromMilliseconds(2400); v.StartAnimation("Scale", a);
    }
    /// The big picture moves slower than the page over it, and the words on it fade as they leave. Tied to the scroll position itself, so it cannot lag or run on.
    public static void Follow(ScrollViewer scroll, UIElement picture, UIElement words)
    {
        if (!Look.Motion) return;
        var at = ElementCompositionPreview.GetScrollViewerManipulationPropertySet(scroll); var p = V(picture); var c = p.Compositor;
        var slow = c.CreateExpressionAnimation("Vector3(0, -s.Translation.Y * 0.32, 0)"); slow.SetReferenceParameter("s", at); p.StartAnimation("Translation", slow);
        var fade = c.CreateExpressionAnimation("Clamp(1 + s.Translation.Y / 460, 0, 1)"); fade.SetReferenceParameter("s", at); ElementCompositionPreview.GetElementVisual(words).StartAnimation("Opacity", fade);
    }
    public static void Spin(UIElement el, bool on)
    {
        var v = ElementCompositionPreview.GetElementVisual(el); v.CenterPoint = new(el.ActualSize.X / 2, el.ActualSize.Y / 2, 0);
        if (!on || !Look.Motion) { v.StopAnimation("RotationAngleInDegrees"); return; }
        var a = v.Compositor.CreateScalarKeyFrameAnimation(); a.InsertKeyFrame(1, 360, v.Compositor.CreateLinearEasingFunction()); a.Duration = TimeSpan.FromSeconds(1.8); a.IterationBehavior = AnimationIterationBehavior.Forever; v.StartAnimation("RotationAngleInDegrees", a);
    }
    public static void Slide(UIElement el, float x, int ms = 520)
    {
        if (!Look.Motion) { el.Translation = new(x, 0, 0); return; }
        var v = V(el); var a = v.Compositor.CreateVector3KeyFrameAnimation(); a.InsertKeyFrame(1, new(x, 0, 0), Out(v.Compositor)); a.Duration = TimeSpan.FromMilliseconds(ms); v.StartAnimation("Translation", a);
    }

    /* ---- one picture that travels from the screen you leave to the one that opens */
    public static void Take(string name, UIElement? from) { if (Look.Motion && from is FrameworkElement { IsLoaded: true, ActualWidth: > 0 }) try { ConnectedAnimationService.GetForCurrentView().PrepareToAnimate(name, from).Configuration = new DirectConnectedAnimationConfiguration(); } catch { } }
    public static bool Give(string name, UIElement? to)
    {
        if (!Look.Motion) return false;
        try { var a = ConnectedAnimationService.GetForCurrentView().GetAnimation(name); if (a is null) return false; if (to is FrameworkElement { IsLoaded: true, ActualWidth: > 0 } && a.TryStart(to)) return true; a.Cancel(); } catch { }
        return false;
    }
    public static T? Up<T>(DependencyObject? from) where T : DependencyObject { for (; from is not null; from = VisualTreeHelper.GetParent(from)) if (from is T t) return t; return null; }
    public static T? Find<T>(DependencyObject? top) where T : DependencyObject
    {
        if (top is null) return null;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(top); i++) { var c = VisualTreeHelper.GetChild(top, i); if (c is T t) return t; if (Find<T>(c) is { } deep) return deep; }
        return null;
    }
}
