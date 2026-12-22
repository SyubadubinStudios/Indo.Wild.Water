using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using IndoWildWater.Core.Localization;

namespace IndoWildWater.UI;

/// <summary>Small helpers, so a screen reads as its layout.</summary>
internal static class Ui
{
    public static string T(string key) => Strings.Get(key);

    public static string T(string key, object value) => Strings.Get(key, value);

    public static TextBlock Text(string text, string classes = "body")
    {
        TextBlock block = new() { Text = text };
        return block.Styled(classes);
    }

    public static T Styled<T>(this T control, string classes)
        where T : StyledElement
    {
        foreach (string name in classes.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            control.Classes.Add(name);
        }

        return control;
    }

    public static Button Button(object content, Action click, string classes = "")
    {
        Button button = new() { Content = content };
        button.Click += (_, _) =>
        {
            Shell.Current?.Audio.Play(Game.Audio.Sound.Select, 0.5f);
            click();
        };
        return button.Styled(classes);
    }

    /// <summary>One of several: the chosen one is filled.</summary>
    public static ToggleButton Chip(object content, bool chosen, Action choose, string? name = null)
    {
        ToggleButton chip = new() { Content = content, IsChecked = chosen };
        chip.Click += (_, _) =>
        {
            chip.IsChecked = true;
            Shell.Current?.Audio.Play(Game.Audio.Sound.Tap, 0.5f);
            choose();
        };
        if (name is not null)
        {
            AutomationProperties.SetName(chip, name);
            ToolTip.SetTip(chip, name);
        }

        return chip.Styled("chip");
    }

    public static StackPanel Column(double gap, params Control?[] children) => Stack(Orientation.Vertical, gap, children);

    public static StackPanel Row(double gap, params Control?[] children) => Stack(Orientation.Horizontal, gap, children);

    private static StackPanel Stack(Orientation orientation, double gap, Control?[] children)
    {
        StackPanel panel = new() { Orientation = orientation, Spacing = gap };
        foreach (Control? child in children)
        {
            if (child is not null)
            {
                panel.Children.Add(child);
            }
        }

        return panel;
    }

    public static WrapPanel Wrap(double gap, IEnumerable<Control> children)
    {
        WrapPanel panel = new() { ItemSpacing = gap, LineSpacing = gap };
        panel.Children.AddRange(children);
        return panel;
    }

    /// <summary>Columns or rows in the notation of a grid: "320,*" or "Auto,*,Auto".</summary>
    public static Grid Columns(string definition, params Control[] children)
    {
        Grid grid = new() { ColumnDefinitions = new ColumnDefinitions(definition) };
        for (int i = 0; i < children.Length; i++)
        {
            Grid.SetColumn(children[i], i);
            grid.Children.Add(children[i]);
        }

        return grid;
    }

    public static Grid Rows(string definition, params Control[] children)
    {
        Grid grid = new() { RowDefinitions = new RowDefinitions(definition) };
        for (int i = 0; i < children.Length; i++)
        {
            Grid.SetRow(children[i], i);
            grid.Children.Add(children[i]);
        }

        return grid;
    }

    public static Grid Layers(params Control[] children)
    {
        Grid grid = new();
        grid.Children.AddRange(children);
        return grid;
    }

    public static T At<T>(this T control, HorizontalAlignment horizontal, VerticalAlignment vertical, Thickness margin = default)
        where T : Layoutable
    {
        control.HorizontalAlignment = horizontal;
        control.VerticalAlignment = vertical;
        control.Margin = margin;
        return control;
    }

    public static T Pad<T>(this T control, double left, double top, double right, double bottom)
        where T : Layoutable
    {
        control.Margin = new Thickness(left, top, right, bottom);
        return control;
    }

    public static ScrollViewer Scroll(Control content) => new()
    {
        Content = content, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
    };

    /// <summary>The heading every screen but the title shares: a way back, and where you are.</summary>
    public static Control Heading(string title, Control? aside = null)
    {
        Button back = Button("←", () => Shell.Current?.Back(), "round");
        AutomationProperties.SetName(back, T("menu.back"));
        ToolTip.SetTip(back, T("menu.back"));
        TextBlock name = Text(title, "h1");
        name.VerticalAlignment = VerticalAlignment.Center;
        name.TextWrapping = TextWrapping.NoWrap;
        Grid heading = Columns("Auto,*,Auto", back, name.Pad(16, 0, 16, 0), aside ?? new Panel());
        return heading;
    }

    public static string Clock(float seconds)
    {
        seconds = MathF.Max(seconds, 0f);
        int minutes = (int)(seconds / 60f);
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{minutes}:{seconds - (minutes * 60):00.0}");
    }

    /// <summary>12.345 in Indonesian, 12,345 in English.</summary>
    public static string Number(int value) =>
        value.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', Strings.Language == Language.Indonesian ? '.' : ',');

    public static IBrush Fade(IBrush brush, double opacity) =>
        brush is ISolidColorBrush solid ? new Avalonia.Media.Immutable.ImmutableSolidColorBrush(solid.Color, opacity) : brush;
}
