using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using IndoWildWater.Core.Craft;
using IndoWildWater.UI.Controls;
using static IndoWildWater.UI.Ui;

namespace IndoWildWater.UI.Screens;

/// <summary>Every board and boat, what it is good at, and what can be traded for what.</summary>
public sealed class GarageScreen : ShowroomScreen
{
    private CraftSpec _craft = CraftCatalog.All[0];

    public override void Enter() => Shell.Showroom?.Show(_craft, Profile.Look);

    public override void Build()
    {
        string fitted = Profile.Fitted.GetValueOrDefault(_craft.Id, "none");
        CraftStats change = CraftCatalog.GetUpgrade(fitted).Change;
        StackPanel stats = new() { Spacing = 9 };
        for (int i = 0; i < 8; i++)
        {
            TextBlock value = Text($"{_craft.Stats[i] + change[i]:0}", "small figure");
            value.Width = 26;
            value.TextAlignment = TextAlignment.Right;
            stats.Children.Add(Columns("120,*,Auto", Text(T($"stat.{i}"), "small"),
                new StatBar { Base = _craft.Stats[i], Change = change[i], Height = 14, VerticalAlignment = VerticalAlignment.Center }, value));
        }

        StackPanel fields = Column(18,
            Wrap(7, CraftCatalog.All.Select(c =>
            {
                Avalonia.Controls.Primitives.ToggleButton chip = Chip(T("craft." + c.Id), c == _craft, () => { _craft = c; Build(); Enter(); }, Profile.Owns(c) ? null : T("arena.locked", c.Level));
                chip.Opacity = Profile.Owns(c) ? 1 : 0.6;
                return (Control)chip;
            })),
            Column(4, Text(T("craft." + _craft.Id), "h1"), Profile.Owns(_craft) ? null : Text(T("arena.locked", _craft.Level), "small soft h3")),
            stats,
            Column(7, Text(T("garage.fitted"), "small soft"), Wrap(7, CraftCatalog.Upgrades.Select(u => (Control)Chip(T("upgrade." + u.Id), u.Id == fitted, () =>
            {
                Profile.Fitted[_craft.Id] = u.Id;
                Shell.Save();
                Build();
            })))),
            Text(T("garage.rule"), "small soft"));
        fields.Margin = new Thickness(44, 0, 26, 24);
        Compose(Rows("Auto,*", Heading(T("menu.garage")).Pad(24, 22, 20, 14), Scroll(fields)), 560);
    }
}
