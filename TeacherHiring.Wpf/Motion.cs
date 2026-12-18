using System.Windows.Controls.Primitives;
using System.Windows.Media.Animation;

namespace TeacherHiring.Wpf;

public static class Motion
{
    private static readonly IEasingFunction Ease = new CubicEase { EasingMode = EasingMode.EaseOut };
    internal static bool Enabled => SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;
    private static DoubleAnimation Tween(double from, double to, int ms, int delay = 0) => new()
    {
        From = from, To = to, Duration = TimeSpan.FromMilliseconds(ms), EasingFunction = Ease,
        BeginTime = TimeSpan.FromMilliseconds(delay), FillBehavior = FillBehavior.Stop
    };

    // Never hold the last frame: repeated switches and interrupted transitions return to layout values.
    internal static void Reveal(UIElement target, int delay = 0, double dy = 12, double dx = 0)
    {
        if (!Enabled) return;
        var move = new TranslateTransform();
        SetTransform(target, move);
        if (delay > 0)
        {
            var frames = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            frames.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, TimeSpan.Zero));
            frames.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, TimeSpan.FromMilliseconds(delay)));
            frames.KeyFrames.Add(new EasingDoubleKeyFrame(1, TimeSpan.FromMilliseconds(delay + 245), Ease));
            target.BeginAnimation(UIElement.OpacityProperty, frames);
        }
        else target.BeginAnimation(UIElement.OpacityProperty, Tween(0, 1, 245));
        if (dy != 0) move.BeginAnimation(TranslateTransform.YProperty, Tween(dy, 0, 320, delay));
        if (dx != 0) move.BeginAnimation(TranslateTransform.XProperty, Tween(dx, 0, 300, delay));
    }

    internal static void Spin(UIElement icon)
    {
        if (!Enabled) return;
        var turn = new RotateTransform();
        icon.RenderTransformOrigin = new Point(.5, .5);
        SetTransform(icon, turn);
        turn.BeginAnimation(RotateTransform.AngleProperty, Tween(0, 360, 670));
    }

    internal static void Ring(UIElement icon)
    {
        if (!Enabled) return;
        var turn = new RotateTransform();
        icon.RenderTransformOrigin = new Point(.5, .1);
        SetTransform(icon, turn);
        var swing = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        int i = 0;
        foreach (var angle in new[] { 0, -16, 13, -9, 6, -3, 0 })
            swing.KeyFrames.Add(new LinearDoubleKeyFrame(angle, TimeSpan.FromMilliseconds(300 + i++ * 75)));
        turn.BeginAnimation(RotateTransform.AngleProperty, swing);
    }

    private static void Sweep(Control control)
    {
        if (!Enabled || control.Template?.FindName("Shine", control) is not Border shine) return;
        var slide = new TranslateTransform { X = 1 };
        var gloss = new LinearGradientBrush
        {
            StartPoint = new Point(.25, .45), EndPoint = new Point(.75, .55), RelativeTransform = slide,
            GradientStops =
            {
                new GradientStop(Colors.Transparent, 0),
                new GradientStop(Color.FromArgb(49, 255, 255, 255), .5),
                new GradientStop(Colors.Transparent, 1)
            }
        };
        shine.Background = gloss;
        var sweep = Tween(-1, 1, 530);
        sweep.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
        slide.BeginAnimation(TranslateTransform.XProperty, sweep);
    }

    internal static void Shake(UIElement target)
    {
        if (!Enabled) return;
        var move = new TranslateTransform();
        SetTransform(target, move);
        var frames = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        int i = 0;
        foreach (var x in new[] { -5, 5, -3, 3, 0 })
            frames.KeyFrames.Add(new LinearDoubleKeyFrame(x, TimeSpan.FromMilliseconds(++i * 48)));
        move.BeginAnimation(TranslateTransform.XProperty, frames);
    }

    // Expand about the centre, keeping the original hit area inside the raised surface.
    // Reuse a single transform and keep any entrance or icon rotation animation intact.
    private static readonly DependencyProperty ScaleProperty =
        DependencyProperty.RegisterAttached("Scale", typeof(ScaleTransform), typeof(Motion));

    private static void SetTransform(UIElement element, Transform transform)
    {
        element.RenderTransform = element.GetValue(ScaleProperty) is ScaleTransform zoom
            ? new TransformGroup { Children = { transform, zoom } }
            : transform;
    }

    internal static void Float(FrameworkElement element, bool over)
    {
        if (element.GetValue(ScaleProperty) is not ScaleTransform zoom)
        {
            if (!over || !Enabled) return;
            zoom = new ScaleTransform();
            var transform = element.RenderTransform;
            element.RenderTransformOrigin = new Point(.5, .5);
            element.RenderTransform = transform == Transform.Identity ? zoom :
                new TransformGroup { Children = { transform, zoom } };
            element.SetValue(ScaleProperty, zoom);
        }
        var width = Math.Max(1, element.ActualWidth);
        var height = Math.Max(1, element.ActualHeight);
        var limit = element is TextBlock ? .035 : element is Viewbox ? .13 : .065;
        var amount = !over || !Enabled ? 0 : element is TextBlock ? 2 : 4;
        Animate(ScaleTransform.ScaleXProperty, 1 + Math.Min(limit, amount / width));
        Animate(ScaleTransform.ScaleYProperty, 1 + Math.Min(limit, amount / height));

        void Animate(DependencyProperty property, double value)
        {
            var from = (double)zoom.GetValue(property);
            zoom.SetValue(property, value);
            if (Enabled) zoom.BeginAnimation(property, Tween(from, value, over ? 185 : 240));
        }
    }

    public static readonly DependencyProperty InteractiveProperty = DependencyProperty.RegisterAttached(
        "Interactive", typeof(bool), typeof(Motion), new PropertyMetadata(false, InteractiveChanged));
    public static bool GetInteractive(DependencyObject d) => (bool)d.GetValue(InteractiveProperty);
    public static void SetInteractive(DependencyObject d, bool value) => d.SetValue(InteractiveProperty, value);

    private static void InteractiveChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is not FrameworkElement element) return;
        element.MouseEnter -= Feedback;
        element.MouseLeave -= Feedback;
        if ((bool)args.NewValue)
        {
            element.MouseEnter += Feedback;
            element.MouseLeave += Feedback;
        }
        if (element is not Control control) return;
        if (control is ToggleButton toggle)
        {
            toggle.Checked -= Select;
            if ((bool)args.NewValue) toggle.Checked += Select;
        }
        control.PreviewMouseLeftButtonDown -= Feedback;
        control.PreviewMouseLeftButtonUp -= Feedback;
        control.LostMouseCapture -= Feedback;
        control.IsKeyboardFocusWithinChanged -= Focus;
        if (!(bool)args.NewValue) return;
        control.PreviewMouseLeftButtonDown += Feedback;
        control.PreviewMouseLeftButtonUp += Feedback;
        control.LostMouseCapture += Feedback;
        control.IsKeyboardFocusWithinChanged += Focus;
    }

    private static void Select(object sender, RoutedEventArgs args)
    {
        if (sender is ToggleButton { IsLoaded: true } button &&
            button.Template?.FindName("Segment", button) is UIElement selected)
            Reveal(selected, dy: 4);
    }

    private static void Focus(object sender, DependencyPropertyChangedEventArgs e) => Highlight((Control)sender, false);
    private static void Feedback(object sender, System.Windows.Input.MouseEventArgs e)
    {
        var element = (FrameworkElement)sender;
        var enter = e.RoutedEvent == UIElement.MouseEnterEvent;
        var leave = e.RoutedEvent == UIElement.MouseLeaveEvent;
        if (element is not Control control || element is ComboBoxItem)
        {
            if (enter || leave) Float(element, enter);
            return;
        }
        if (enter) Sweep(control);
        Highlight(control, e.RoutedEvent == UIElement.PreviewMouseLeftButtonDownEvent,
            enter ? true : leave ? false : null);
    }

    private static void Highlight(Control control, bool pressed, bool? over = null)
    {
        if (control.Template == null || VisualTreeHelper.GetChildrenCount(control) == 0) return;
        var hovered = over ?? control.IsMouseOver;
        bool active = hovered || control.IsKeyboardFocusWithin;
        if (control.Template.FindName("Lens", control) is Surface lens)
        {
            lens.Highlight(hovered);
            if (control is not ButtonBase) Float(lens, hovered);
        }
        if (control.Template.FindName("Light", control) is FrameworkElement light)
        {
            double from = light.Opacity;
            double to = pressed ? .85 : active ? .52 : 0;
            light.Opacity = to;
            if (Enabled) light.BeginAnimation(UIElement.OpacityProperty, Tween(from, to, pressed ? 85 : 200));
        }
        if (control is not ButtonBase || control.Template.FindName("Face", control) is not Grid face) return;
        var move = face.RenderTransform as TranslateTransform;
        if (move == null || move.IsFrozen) face.RenderTransform = move = new TranslateTransform();
        var y = Enabled ? (pressed ? 1 : hovered ? -2.5 : 0) : 0;
        var previous = move.Y;
        move.Y = y;
        if (Enabled) move.BeginAnimation(TranslateTransform.YProperty, Tween(previous, y, pressed ? 80 : 185));
    }
}
