using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Craft;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Localization;
using IndoWildWater.UI.Controls;
using static IndoWildWater.UI.Ui;

namespace IndoWildWater.UI.Screens;

/// <summary>Grow a course nobody has seen, and hand it to a friend as nine letters.</summary>
public sealed class ChallengeScreen : Screen
{
    private RunSetup _setup = new() { Arena = "citarik", Mode = GameMode.TimeAttack, Craft = "kayak", Seed = 1 + Random.Shared.Next(65000) };

    public override void Build()
    {
        ArenaDefinition arena = ArenaCatalog.Get(_setup.Arena);
        ComboBox places = new() { ItemsSource = ArenaCatalog.All.Select(a => a.Name.ToString()).ToArray(), SelectedIndex = ArenaCatalog.All.ToList().IndexOf(arena), HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 44, CornerRadius = new CornerRadius(18), FontWeight = FontWeight.Bold };
        places.SelectionChanged += (_, _) =>
        {
            ArenaDefinition other = ArenaCatalog.All[Math.Max(places.SelectedIndex, 0)];
            if (other.Id != _setup.Arena)
            {
                Change(_setup with { Arena = other.Id, Mode = other.Modes[0], Craft = other.DefaultCraft, Time = null, Weather = null });
            }
        };

        ArenaChart chart = new() { Height = 250 };
        chart.Show(arena, _setup.Seed);
        TextBlock code = Text(ChallengeCode.Encode(_setup), "title");
        code.FontSize = code.LineHeight = 44;
        code.LetterSpacing = 1;
        TextBox entry = new() { PlaceholderText = "ABCD-EFGHJ", MaxLength = 12, Width = 210 };
        entry.HorizontalAlignment = HorizontalAlignment.Left;

        StackPanel options = Column(16,
            Column(7, Text(T("challenge.course"), "small soft"), Columns("*,10,Auto", places, new Panel(), Button(T("challenge.reroll"), () => Change(_setup with { Seed = 1 + Random.Shared.Next(65000) })))),
            ArenaScreen.Choices(T("arena.mode"), arena.Modes.Select(m => (Control)Chip(Strings.Mode(m), m == _setup.Mode, () => Change(_setup with { Mode = m })))),
            ArenaScreen.Choices(T("arena.craft"), CraftCatalog.All.Where(c => ArenaCatalog.Suits(arena, c)).Select(c => (Control)Chip(T("craft." + c.Id), c.Id == _setup.Craft, () => Change(_setup with { Craft = c.Id })))),
            ArenaScreen.Choices(T("arena.time"), Enum.GetValues<TimeOfDay>().Select(t => (Control)Chip(T($"time.{t}"), (_setup.Time ?? arena.Time) == t, () => Change(_setup with { Time = t })))),
            ArenaScreen.Choices(T("arena.weather"), Enum.GetValues<Weather>().Select(w => (Control)Chip(T($"weather.{w}"), (_setup.Weather ?? arena.Weather) == w, () => Change(_setup with { Weather = w })))));

        StackPanel share = Column(12,
            chart,
            Text(T("challenge.code"), "small soft"),
            code,
            Text(T("challenge.note"), "small soft"),
            Row(10, Button(T("menu.start"), () => Shell.Play(Shell.Equip(_setup) with { Handling = _setup.Handling }), "go"), Button(T("challenge.copy"), Copy).At(HorizontalAlignment.Left, VerticalAlignment.Center)),
            Text(T("challenge.enter"), "h3").Pad(0, 18, 0, 0),
            Row(10, entry, Button(T("challenge.load"), () => Load(entry.Text))));

        Content = Rows("Auto,*", Heading(T("menu.create")).Pad(24, 22, 24, 14), Scroll(Columns("*,48,*", options, new Panel(), share).Pad(44, 0, 44, 24)));
    }

    private void Change(RunSetup setup)
    {
        _setup = setup with { Handling = Profile.Settings.Handling };
        Build();
    }

    private void Load(string? text)
    {
        if (ChallengeCode.Decode(text) is { } setup)
        {
            _setup = setup;
            Build();
        }
        else
        {
            Shell.Toast(T("challenge.bad"));
        }
    }

    private async void Copy()
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(ChallengeCode.Encode(_setup));
            Shell.Toast(T("challenge.copied"));
        }
    }
}
