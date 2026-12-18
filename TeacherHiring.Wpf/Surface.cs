using System.Windows.Input;
using System.Windows.Media.Animation;

namespace TeacherHiring.Wpf;

// Matte at rest. The edge is drawn inside the existing bounds without affecting layout or hit testing.
public sealed class Surface : Border
{
    private Pen? edge;
    private bool hovered;

    internal void Highlight(bool active)
    {
        if (active == hovered) return;
        hovered = active;
        if (!Motion.Enabled)
        {
            edge = null;
            InvalidateVisual();
            return;
        }
        if (active && edge == null)
        {
            var slide = new TranslateTransform();
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0), EndPoint = new Point(1, 1),
                SpreadMethod = GradientSpreadMethod.Repeat, RelativeTransform = slide,
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(28, 161, 240, 221), 0),
                    new GradientStop(Color.FromArgb(160, 161, 240, 221), .38),
                    new GradientStop(Color.FromArgb(36, 161, 240, 221), .7),
                    new GradientStop(Color.FromArgb(28, 161, 240, 221), 1)
                }
            };
            slide.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(0, 2, TimeSpan.FromSeconds(3)) { RepeatBehavior = RepeatBehavior.Forever });
            edge = new Pen(brush, 1.35);
            brush.Opacity = 0;
            InvalidateVisual();
        }
        if (edge == null) return;
        var ink = edge.Brush;
        var fade = new DoubleAnimation(ink.Opacity, active ? 1 : 0, TimeSpan.FromMilliseconds(180));
        if (!active)
            fade.Completed += (_, _) =>
            {
                if (hovered || edge?.Brush != ink) return;
                edge = null;
                InvalidateVisual();
            };
        ink.BeginAnimation(Brush.OpacityProperty, fade);
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        if (TemplatedParent is Control || !IsEnabled) return;
        Highlight(true);
        Motion.Float(this, true);
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (TemplatedParent is Control) return;
        Highlight(false);
        Motion.Float(this, false);
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (edge == null || ActualWidth < 4 || ActualHeight < 4) return;
        var bounds = new Rect(1, 1, ActualWidth - 2, ActualHeight - 2);
        var radius = Math.Max(0, CornerRadius.TopLeft - 1);
        dc.DrawRoundedRectangle(null, edge, bounds, radius, radius);
    }
}
