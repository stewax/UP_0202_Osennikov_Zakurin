using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Shapes;

namespace TeacherHiring.Wpf;

internal static class Controls
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr handle, int attribute, ref int value, int size);

    internal static void UseDarkCaption(Window window)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041) || SystemParameters.HighContrast) return;
        window.SourceInitialized += (_, _) =>
        {
            const int immersiveDarkMode = 20;
            int enabled = 1;
            DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, immersiveDarkMode, ref enabled, sizeof(int));
        };
    }

    internal static Brush Paint(string value) =>
        System.Windows.Application.Current.TryFindResource(value) as Brush ??
        (Brush)new BrushConverter().ConvertFromString(value)!;

    internal static TextBlock Text(string? text, double size = 14, string color = "Ink", bool bold = false) => new()
    {
        Text = text ?? "", FontSize = size, Foreground = Paint(color),
        FontWeight = bold ? (size >= 20 ? FontWeights.ExtraBold : FontWeights.SemiBold) : FontWeights.Normal,
        TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center
    };

    internal static StackPanel Stack(params UIElement[] elements)
    {
        var stack = new StackPanel();
        foreach (var element in elements) stack.Children.Add(element);
        return stack;
    }

    internal static StackPanel Horizontal(params UIElement[] elements)
    {
        var stack = Stack(elements);
        stack.Orientation = Orientation.Horizontal;
        stack.VerticalAlignment = VerticalAlignment.Center;
        return stack;
    }

    internal static T Space<T>(T element, double left = 0, double top = 0, double right = 0, double bottom = 0)
        where T : FrameworkElement
    {
        element.Margin = new Thickness(left, top, right, bottom);
        return element;
    }

    internal static Grid Columns(params (double width, UIElement element)[] cells)
    {
        var grid = new Grid();
        foreach (var (width, element) in cells)
        {
            Grid.SetColumn(element, grid.ColumnDefinitions.Count);
            var length = width > 0 ? new GridLength(width) :
                width == 0 ? GridLength.Auto : new GridLength(-width, GridUnitType.Star);
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = length });
            grid.Children.Add(element);
        }
        return grid;
    }

    internal static Viewbox Glyph(string key, string color = "Muted", double size = 19) => new()
    {
        Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center,
        Child = new Path
        {
            Data = (Geometry)System.Windows.Application.Current.FindResource(key),
            Stroke = Paint(color), StrokeThickness = 1.8, StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
        }
    };

    internal static Border Card(UIElement content, double padding = 20, string background = "Panel") => new Surface()
    {
        Background = Paint(background),
        CornerRadius = new CornerRadius(24), Padding = new Thickness(Math.Max(6, padding)), Child = content,
        VerticalAlignment = VerticalAlignment.Top
    };

    internal static Border Tile(UIElement content, string color, double size = 38, bool circle = false) => new Surface()
    {
        Background = Paint(color), Width = size, Height = size, Child = content,
        VerticalAlignment = VerticalAlignment.Center, CornerRadius = new CornerRadius(circle ? size : 10)
    };

    internal static Button Clickable(UIElement content, string name, Func<Task> command, string background = "Transparent")
    {
        var button = new Button
        {
            Background = Paint(background), Content = content, Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Stretch, FontWeight = FontWeights.Normal
        };
        if (background == "Transparent")
            button.SetResourceReference(FrameworkElement.StyleProperty, "Flat");
        AutomationProperties.SetName(button, name);
        button.Click += async (_, _) =>
        {
            var owner = Window.GetWindow(button);
            button.IsEnabled = false;
            try { await command(); }
            catch (Exception ex)
            {
                if (owner?.IsVisible == true)
                    MessageBox.Show(owner, ex.Message, "ПедКадры", MessageBoxButton.OK, MessageBoxImage.Information);
                if (ex is UnauthorizedAccessException && System.Windows.Application.Current.MainWindow is MainWindow main)
                    main.Logout();
            }
            finally { button.IsEnabled = true; }
        };
        return button;
    }

    internal static Button ActionButton(string name, Func<Task> action, string? icon = null, bool primary = false, bool plain = false)
    {
        var color = primary ? "OnMint" : plain ? "Muted" : "Mint";
        var body = Horizontal();
        if (icon != null) body.Children.Add(Space(Glyph(icon, color, 17), right: 9));
        body.Children.Add(Text(name, primary ? 16 : 14, color, true));
        var button = Clickable(body, name, action, primary ? "Mint" : plain ? "Transparent" : "Raised");
        button.HorizontalContentAlignment = HorizontalAlignment.Center;
        button.Padding = new Thickness(plain ? 8 : 19, 11, plain ? 8 : 19, 11);
        return button;
    }

    internal static Button Command(string name, Action action, string? icon = null, bool primary = false, bool plain = false) =>
        ActionButton(name, () => { action(); return Task.CompletedTask; }, icon, primary, plain);

    internal static Button IconButton(string name, string icon, Func<Task> handler)
    {
        var glyph = Glyph(icon, "Mint", 18);
        var button = Clickable(glyph, name, () =>
        {
            if (icon == "RefreshCw") Motion.Spin(glyph);
            return handler();
        }, "Raised");
        button.ToolTip = name;
        button.Padding = new Thickness(10);
        button.Width = button.Height = 40;
        return button;
    }

    internal static WrapPanel Buttons(params Button[] buttons)
    {
        var panel = new WrapPanel();
        foreach (var button in buttons) panel.Children.Add(Space(button, top: 8, right: 8));
        return panel;
    }

    internal static TextBox Field(Panel parent, string title, string? value = "", int lines = 1)
    {
        var input = new TextBox
        {
            Text = value ?? "", AcceptsReturn = lines > 1, MinLines = lines, MaxLines = Math.Max(lines, 9),
            TextWrapping = lines > 1 ? TextWrapping.Wrap : TextWrapping.NoWrap,
            VerticalScrollBarVisibility = lines > 1 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden
        };
        return Labelled(parent, title, input);
    }

    internal static T Labelled<T>(Panel parent, string title, T control) where T : Control
    {
        parent.Children.Add(Space(Text(title, 13, "Ink", true), top: 13, bottom: 5));
        AutomationProperties.SetName(control, title);
        parent.Children.Add(control);
        return control;
    }

    internal static ComboBox Select(Panel parent, string title, IEnumerable<string> values, string? selected = null)
    {
        var items = values.ToArray();
        var input = new ComboBox { ItemsSource = items, SelectedIndex = Math.Max(0, Array.IndexOf(items, selected)) };
        return Labelled(parent, title, input);
    }

    internal static void Detail(Panel panel, string title, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        panel.Children.Add(Space(Text(title, 13, "Muted", true), top: 14, bottom: 3));
        panel.Children.Add(Text(value));
    }

    internal static string Required(TextBox input)
    {
        if (!string.IsNullOrWhiteSpace(input.Text)) return input.Text.Trim();
        input.Focus();
        throw new InvalidOperationException($"Заполните поле «{AutomationProperties.GetName(input)}».");
    }
}

internal sealed class Editor : Window
{
    public StackPanel Body { get; } = new();
    public WrapPanel Footer { get; } = new() { HorizontalAlignment = HorizontalAlignment.Right };

    public Editor(Window owner, string title)
    {
        UseDarkCaption(this);
        Owner = owner;
        Title = title;
        Width = 590;
        MinWidth = 420;
        MaxHeight = Math.Min(830, SystemParameters.WorkArea.Height - 36);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SizeToContent = SizeToContent.Height;
        FontFamily = owner.FontFamily;
        UseLayoutRounding = true;
        FontSize = 14;
        Language = owner.Language;
        Background = Paint("Page");
        Foreground = Paint("Ink");
        var dock = new DockPanel { Margin = new Thickness(8, 1, 6, 6) };
        var heading = Space(Text(title, 22, "Ink", true), bottom: 10);
        DockPanel.SetDock(heading, Dock.Top);
        dock.Children.Add(heading);
        DockPanel.SetDock(Footer, Dock.Bottom);
        Footer.Margin = new Thickness(0, 20, 0, 0);
        dock.Children.Add(Footer);
        dock.Children.Add(new ScrollViewer
        {
            Content = Body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 8, 0)
        });
        var panel = Space(Card(dock, 16), 12, 12, 12, 17);
        panel.VerticalAlignment = VerticalAlignment.Stretch;
        Content = new Grid { Background = Background, Children = { panel } };
        Loaded += (_, _) => Motion.Reveal(panel);
        var close = Command("Закрыть", Close, plain: true);
        close.IsCancel = true;
        Footer.Children.Add(close);
    }

    public void Submit(string title, Func<Task> save)
    {
        Footer.Children.Add(Space(ActionButton(title, async () =>
        {
            IsEnabled = false;
            try
            {
                await save();
                if (IsVisible) DialogResult = true;
            }
            finally { IsEnabled = true; }
        }, primary: true), left: 10));
    }
}
