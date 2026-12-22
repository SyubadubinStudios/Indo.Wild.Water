using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Localization;
using IndoWildWater.Core.Profile;
using static IndoWildWater.UI.Ui;

namespace IndoWildWater.UI.Screens;

public sealed class SettingsScreen : Screen
{
    public override void Build()
    {
        GameSettings settings = Profile.Settings;
        StackPanel left = Column(20,
            ArenaScreen.Choices(T("settings.language"),
            [
                Chip("Bahasa Indonesia", settings.Language == Language.Indonesian, () => Shell.ChangeLanguage(Language.Indonesian)),
                Chip("English", settings.Language == Language.English, () => Shell.ChangeLanguage(Language.English)),
            ]),
            Column(6, ArenaScreen.Choices(T("settings.handling"), Enum.GetValues<Handling>().Select(h => (Control)Chip(T($"handling.{h}"), settings.Handling == h, () => { settings.Handling = h; Keep(); }))),
                Text(T($"handling.{settings.Handling}.about"), "small soft")),
            ArenaScreen.Choices(T("settings.quality"), Enum.GetValues<QualityLevel>().Select(q => (Control)Chip(T($"quality.{q}"), settings.Quality == q, () => { Shell.ChangeQuality(q); Build(); }))),
            Column(4,
                Switch("settings.adaptive", settings.AdaptiveResolution, on => settings.AdaptiveResolution = on),
                Switch("settings.shake", settings.CameraShake, on => settings.CameraShake = on),
                Switch("settings.ghost", settings.ShowGhost, on => settings.ShowGhost = on),
                Switch("settings.slower", settings.SlowerPace, on => settings.SlowerPace = on),
                Switch("settings.fps", settings.ShowFps, on => settings.ShowFps = on),
                Shell.Platform.Fullscreen is { } fullscreen ? Switch("settings.fullscreen", settings.Fullscreen, on => { settings.Fullscreen = on; fullscreen(on); }) : null));

        Grid keys = new() { ColumnDefinitions = new ColumnDefinitions("*,16,Auto,16,Auto") };
        int row = 0;
        foreach ((string what, string key, string pad) in Controls)
        {
            keys.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Put(Text(T(what), "small"), 0);
            Put(Key(key), 2);
            Put(Key(pad), 4);
            row++;

            void Put(Control control, int column)
            {
                Grid.SetColumn(control, column);
                Grid.SetRow(control, row);
                control.Margin = new Thickness(0, 4);
                control.VerticalAlignment = VerticalAlignment.Center;
                keys.Children.Add(control);
            }
        }

        StackPanel right = Column(18,
            Volume("settings.master", settings.MasterVolume, v => settings.MasterVolume = v),
            Volume("settings.music", settings.MusicVolume, v => settings.MusicVolume = v),
            Volume("settings.effects", settings.EffectsVolume, v => settings.EffectsVolume = v),
            Shell.Audio.Problem is { } silent ? Text(silent, "small soft") : null,
            new Border { Child = Column(10, Text(T("settings.controls"), "h3"), keys) }.Styled("card"));
        Content = Rows("Auto,*", Heading(T("menu.settings")).Pad(24, 22, 24, 14), Scroll(Columns("*,56,*", left, new Panel(), right).Pad(44, 0, 44, 24)));

        void Keep()
        {
            Shell.Save();
            Build();
        }
    }

    internal static readonly (string What, string Key, string Pad)[] Controls =
    [
        ("control.steer", "A D", "L"),
        ("control.drive", "W S", "RT LT"),
        ("control.lean", "Q E", "R"),
        ("control.action", "Space", "A"),
        ("control.brace", "Shift", "B"),
        ("control.boost", "F", "X"),
        ("control.camera", "C", "Y"),
        ("control.photo", "P", "Select"),
        ("control.pause", "Esc", "Start"),
    ];

    internal static Border Key(string name) => new()
    {
        Background = Brand.Bands[0], CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 3), HorizontalAlignment = HorizontalAlignment.Left, Child = Text(name, "small h3"),
    };

    private Control Switch(string label, bool on, Action<bool> change) => CharacterScreen.Switch(T(label), on, value =>
    {
        change(value);
        Shell.Save();
    });

    private Control Volume(string label, float value, Action<float> change)
    {
        TextBlock number = Text($"{value * 100:0}", "small figure");
        number.Width = 32;
        Slider slider = new() { Minimum = 0, Maximum = 1, Value = value };
        slider.ValueChanged += (_, e) =>
        {
            change((float)e.NewValue);
            number.Text = $"{e.NewValue * 100:0}";
        };
        return Columns("90,*,Auto", Text(T(label), "small").At(HorizontalAlignment.Left, VerticalAlignment.Center), slider, number.At(HorizontalAlignment.Right, VerticalAlignment.Center, new Thickness(12, 0, 0, 0)));
    }

    public override void Leave() => Shell.Save();
}
