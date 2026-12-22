using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using IndoWildWater.Core.Profile;
using static IndoWildWater.UI.Ui;

namespace IndoWildWater.UI.Screens;

/// <summary>Who goes in. The same choices for everybody, and none of them changes a number.</summary>
public sealed class CharacterScreen(bool first) : ShowroomScreen
{
    private bool _gear;
    private bool _near;

    public override void Enter()
    {
        Dress();
        Approach(_near);
    }

    public override void Build()
    {
        PlayerLook look = Profile.Look;
        TextBox name = new() { Text = Profile.Name, MaxLength = 16 };
        name.TextChanged += (_, _) => Profile.Name = string.IsNullOrWhiteSpace(name.Text) ? (look.Female ? "Nadia" : "Bima") : name.Text.Trim();

        Control body = Wrap(8,
        [
            Chip(T("look.female"), look.Female, () => Preset(true)),
            Chip(T("look.male"), !look.Female, () => Preset(false)),
        ]);

        StackPanel fields = Column(15,
            Column(7, body),
            Column(7, Text(T("look.name"), "small soft"), name),
            Swatches("look.skin", LookOptions.Skins, look.Skin, i => look with { Skin = i }),
            ArenaScreen.Choices(T("look.hair"), LookOptions.HairStyles.Select(h => (Control)Chip(T("hair." + h), look.Hair == h, () => Change(Profile.Look with { Hair = h })))),
            Swatches(look.Hair == "hijab" ? "look.accent" : "look.haircolor", look.Hair == "hijab" ? LookOptions.Fabrics : LookOptions.HairColors, look.Hair == "hijab" ? look.TopAccent : look.HairColor,
                i => look.Hair == "hijab" ? Profile.Look with { TopAccent = i } : Profile.Look with { HairColor = i }),
            Swatches("look.eyes", LookOptions.EyeColors, look.EyeColor, i => Profile.Look with { EyeColor = i }),
            Swatches("look.top", LookOptions.Fabrics, look.Top, i => Profile.Look with { Top = i }),
            look.Hair == "hijab" ? null : Swatches("look.accent", LookOptions.Fabrics, look.TopAccent, i => Profile.Look with { TopAccent = i }),
            Swatches("look.bottom", LookOptions.Fabrics, look.Bottom, i => Profile.Look with { Bottom = i }),
            Swatches("look.vest", LookOptions.Fabrics, look.Vest, i => Profile.Look with { Vest = i }, true),
            Swatches("look.helmet", LookOptions.Fabrics, look.Helmet, i => Profile.Look with { Helmet = i }, true),
            Slide("look.height", 0.92, 1.08, look.Height, v => Profile.Look with { Height = v }),
            Slide("look.build", 0.90, 1.10, look.Build, v => Profile.Look with { Build = v }),
            Switch(T("look.helmetonwaves"), look.HelmetOnWaves, on => Quiet(Profile.Look with { HelmetOnWaves = on })),
            Text(T("look.note"), "small soft"));
        fields.Margin = new Thickness(44, 0, 26, 24);

        Control heading;
        if (first)
        {
            TextBlock title = Text(T("look.welcome"), "h1");
            heading = title.Pad(44, 30, 20, 16);
        }
        else
        {
            heading = Heading(T("menu.character")).Pad(24, 22, 20, 14);
        }

        Button done = Button(first ? T("menu.start") : T("menu.save"), Done, "go");
        done.HorizontalAlignment = HorizontalAlignment.Stretch;
        Compose(Rows("Auto,*,Auto", heading, Scroll(fields), done.Pad(44, 10, 32, 24)), 520,
            Wrap(8, [Chip(T("look.top"), !_gear, () => { _gear = false; Build(); Dress(); }), Chip(T("look.vest"), _gear, () => { _gear = true; Build(); Dress(); }),
                Chip(T("look.near"), _near, () => { Approach(!_near); Build(); })]));
    }

    private void Approach(bool near)
    {
        _near = near;
        if (Shell.Showroom is { } room)
        {
            room.Near = near ? 1f : 0f;
        }
    }

    private void Preset(bool female)
    {
        if (Profile.Look.Female == female)
        {
            return;
        }

        PlayerLook preset = female ? PlayerLook.Nadia : PlayerLook.Bima;
        bool untouched = Profile.Look == PlayerLook.Bima || Profile.Look == PlayerLook.Nadia;
        if (Profile.Name is "Bima" or "Nadia")
        {
            Profile.Name = female ? "Nadia" : "Bima";
        }

        // Somebody who already chose clothes keeps them.
        Change(untouched ? preset : Profile.Look with { Female = female });
    }

    private Control Swatches(string label, IReadOnlyList<Swatch> colors, int chosen, Func<int, PlayerLook> pick, bool gear = false) =>
        ArenaScreen.Choices(T(label), colors.Select((swatch, i) =>
        {
            bool owned = Profile.Owns(swatch);
            string hint = swatch.Level > Profile.Level ? T("look.level", swatch.Level) : swatch.Eco > Profile.EcoPoints ? T("look.eco", swatch.Eco) : swatch.Id;
            Avalonia.Controls.Primitives.ToggleButton chip = Chip(new Border { Background = Brand.Of(swatch), CornerRadius = new CornerRadius(17) }, i == chosen, () =>
            {
                _gear = gear;
                Change(pick(i));
            }, hint);
            chip.Classes.Remove("chip");
            chip.IsEnabled = owned;
            return (Control)chip.Styled("swatch");
        }));

    private Control Slide(string label, double from, double to, double value, Func<float, PlayerLook> change)
    {
        Slider slider = new() { Minimum = from, Maximum = to, Value = value };
        slider.ValueChanged += (_, e) => Quiet(change((float)e.NewValue));
        return Column(0, Text(T(label), "small soft"), slider);
    }

    internal static Control Switch(string label, bool on, Action<bool> change)
    {
        ToggleSwitch toggle = new() { IsChecked = on, MinWidth = 0 };
        AutomationProperties.SetName(toggle, label);
        toggle.IsCheckedChanged += (_, _) => change(toggle.IsChecked == true);
        return Columns("*,Auto", Text(label).At(HorizontalAlignment.Left, VerticalAlignment.Center), toggle.At(HorizontalAlignment.Right, VerticalAlignment.Center));
    }

    private void Change(PlayerLook look)
    {
        Quiet(look);
        Build();
    }

    private void Quiet(PlayerLook look)
    {
        Profile.Look = look;
        Dress();
    }

    private void Dress() => Shell.Showroom?.Show(Profile.Look, _gear, _gear);

    private void Done()
    {
        Profile.Welcomed = true;
        Shell.Save();
        Shell.Back();
    }

    public override void Leave()
    {
        Approach(false);
        Shell.Save();
    }

    public override bool Handle(Command command)
    {
        // The first time, the way on is through the button: there is nothing behind this screen yet.
        return first && !Profile.Welcomed && command == Command.Back;
    }
}
