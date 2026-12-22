using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Craft;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Localization;
using IndoWildWater.Core.Profile;
using IndoWildWater.UI.Controls;
using static IndoWildWater.UI.Ui;

namespace IndoWildWater.UI.Screens;

/// <summary>All the water there is: a list on the left, a surf report on the right.</summary>
public sealed class ArenaScreen : Screen
{
    private static string _last = "uluwatu";
    private readonly Dictionary<string, Button> _rows = [];
    private readonly ContentControl _report = new();
    private ArenaDefinition _arena = ArenaCatalog.Get(_last);
    private GameMode _mode;
    private string _craft = "";
    private TimeOfDay? _time;
    private Weather? _weather;

    public override void Build()
    {
        _rows.Clear();
        StackPanel list = new() { Spacing = 2 };
        foreach ((string title, Func<ArenaDefinition, bool> belongs) in Sections)
        {
            list.Children.Add(Text(T(title), "small soft h3").Pad(16, 14, 0, 4));
            foreach (ArenaDefinition arena in ArenaCatalog.All.Where(belongs).OrderBy(a => a.Difficulty))
            {
                Button row = Button(Line(arena), () => Choose(arena), "row");
                AutomationProperties.SetName(row, arena.Name.ToString());
                _rows[arena.Id] = row;
                list.Children.Add(row);
            }
        }

        list.Margin = new Thickness(0, 0, 12, 24);
        Grid page = Columns("372,*", Rows("Auto,*", Heading(T("menu.play")).Pad(24, 22, 0, 6), Scroll(list).Pad(24, 0, 0, 0)), _report);
        Content = page;
        Choose(_arena);
    }

    private static readonly (string, Func<ArenaDefinition, bool>)[] Sections =
    [
        ("arena.surf", a => a.IsSurf),
        ("arena.river", a => a.River is { Bank: not BankKindLake } && !IsCity(a)),
        ("arena.city", IsCity),
        ("arena.lake", a => a.River is { Bank: BankKindLake }),
    ];

    private const Core.Water.BankKind BankKindLake = Core.Water.BankKind.Lake;

    private static bool IsCity(ArenaDefinition arena) => arena.River is { Bank: not BankKindLake }
        && arena.Scenery is Scenery.City or Scenery.FloodedCity or Scenery.PortTown or Scenery.FutureCity;

    private Control Line(ArenaDefinition arena)
    {
        Medal best = arena.Modes.Select(m => Profile.Best(arena.Id, m)?.Medal ?? Medal.None).Max();
        Border dot = new() { Width = 12, Height = 12, CornerRadius = new CornerRadius(6), Background = best == Medal.None ? Brushes.Transparent : Brand.Of(best) };
        TextBlock region = Text(arena.Region.ToString(), "small");
        region.Opacity = 0.75;
        return Columns("*,Auto", Column(0, Text(arena.Name.ToString(), "h3"), region), dot.At(HorizontalAlignment.Right, VerticalAlignment.Center));
    }

    private void Choose(ArenaDefinition arena)
    {
        if (_rows.TryGetValue(_arena.Id, out Button? before))
        {
            before.Classes.Remove("chosen");
        }

        bool other = _arena != arena || _craft.Length == 0;
        _arena = arena;
        _last = arena.Id;
        _rows[arena.Id].Classes.Add("chosen");
        if (other)
        {
            _mode = arena.Modes[0];
            string wished = Profile.LastCraft.GetValueOrDefault(arena.Id, arena.DefaultCraft);
            CraftSpec spec = CraftCatalog.Get(wished);
            _craft = Profile.Owns(spec) && ArenaCatalog.Suits(arena, spec) ? wished
                : CraftCatalog.All.First(c => ArenaCatalog.Suits(arena, c) && Profile.Owns(c)).Id;
            (_time, _weather) = (null, null);
        }

        Report();
    }

    private void Report()
    {
        Megamendung cloud = new()
        {
            Picture = Brand.Picture(Shell.Platform.Assets, $"art/arenas/{_arena.Id}.jpg"), Shape = Megamendung.Bank, Count = 5, Step = 13, Fill = 0.88,
            Middle = new Point(0.52, 0.42), Unfolds = true, Height = 236,
        };

        TextBlock name = Text(_arena.Name.ToString(), "title");
        name.FontSize = _arena.Name.ToString().Length > 14 ? 32 : 44;
        name.LineHeight = name.FontSize * 1.24;
        name.LetterSpacing = -1.5;

        List<Control> facts = [Fact(T("arena.difficulty"), Dots(_arena.Difficulty))];
        if (_arena.Surf is { } surf)
        {
            facts.Add(Fact(T("arena.waveheight"), Figure($"{Decimal(surf.Height)} m")));
            facts.Add(Fact(T("arena.ride"), Figure($"{surf.RideTime:0} s")));
        }
        else if (_arena.River is { } river)
        {
            facts.Add(Fact(T("arena.length"), Figure($"{Number((int)river.Length)} m")));
            facts.Add(Fact(T("arena.current"), Figure($"{Decimal(river.Current)} m/s")));
            if (river.Drops > 0)
            {
                facts.Add(Fact(T("arena.drops"), Figure($"{river.Drops} × {Decimal(river.DropHeight)} m")));
            }
        }

        Record? best = Profile.Best(_arena.Id, _mode);
        facts.Add(Fact(T("arena.best"), best is null ? Text(T("arena.none"), "small soft") : Row(8, Figure(Timed(_mode) ? Clock(best.Time) : Number(best.Score)), Medallion(best.Medal))));

        ArenaChart chart = new() { Height = 136 };
        chart.Show(_arena, 0);

        StackPanel about = Column(8, name, Row(10, Text(_arena.Region.ToString(), "h3"), _arena.Fictional ? Text(T("arena.fictional"), "small soft h3").At(HorizontalAlignment.Left, VerticalAlignment.Center) : null), Text(_arena.About.ToString()));
        about.VerticalAlignment = VerticalAlignment.Top;

        TextBlock modeAbout = Text(T($"mode.{_mode}.about"), "small soft");
        Control modes = Choices(T("arena.mode"), _arena.Modes.Select(m => (Control)Chip(Strings.Mode(m), m == _mode, () => { _mode = m; Report(); })));
        Control crafts = Choices(T("arena.craft"), CraftCatalog.All.Where(c => ArenaCatalog.Suits(_arena, c)).Select(c =>
        {
            bool owned = Profile.Owns(c);
            Avalonia.Controls.Primitives.ToggleButton chip = Chip(T("craft." + c.Id), c.Id == _craft, () => { _craft = c.Id; Report(); }, owned ? null : T("arena.locked", c.Level));
            if (!owned)
            {
                chip.IsEnabled = false;
                chip.Content = $"{T("craft." + c.Id)} · {T("menu.level").ToLowerInvariant()} {c.Level}";
            }

            return (Control)chip;
        }));
        Control weather = Choices(T("arena.weather"),
            Enum.GetValues<Weather>().Select(w => (Control)Chip(T($"weather.{w}"), (_weather ?? _arena.Weather) == w, () => { _weather = w == _arena.Weather ? null : w; Report(); })));
        Control time = Choices(T("arena.time"),
            Enum.GetValues<TimeOfDay>().Select(t => (Control)Chip(T($"time.{t}"), (_time ?? _arena.Time) == t, () => { _time = t == _arena.Time ? null : t; Report(); })));

        Button go = Button(T("menu.start"), Start, "go");
        go.HorizontalAlignment = HorizontalAlignment.Right;

        Grid middle = Columns("*,30,*", about, new Panel(), Column(10, chart, Wrap(22, facts)));
        StackPanel body = Column(13, cloud, middle, Column(6, modes, modeAbout), crafts, Columns("*,24,*", time, new Panel(), weather));
        body.Margin = new Thickness(28, 0, 36, 16);
        _report.Content = Rows("*,Auto", Scroll(body), go.Pad(0, 8, 36, 20));
    }

    private void Start()
    {
        Profile.LastCraft[_arena.Id] = _craft;
        Shell.Save();
        Shell.Play(Shell.Equip(new RunSetup { Arena = _arena.Id, Mode = _mode, Craft = _craft, Time = _time, Weather = _weather }));
    }

    internal static bool Timed(GameMode mode) => mode is GameMode.TimeAttack or GameMode.RiverRace or GameMode.FloodRush;

    internal static string Decimal(float value) => value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', Strings.Language == Language.Indonesian ? ',' : '.');

    internal static TextBlock Figure(string text)
    {
        TextBlock block = Text(text, "h3 figure");
        block.FontSize = 18;
        return block;
    }

    internal static Control Fact(string label, Control value) => Column(1, Text(label, "small soft"), value);

    internal static Control Choices(string label, IEnumerable<Control> chips) => Column(7, Text(label, "small soft"), Wrap(7, chips));

    internal static Control Medallion(Medal medal) => new Border
    {
        Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = Brand.Of(medal), VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>One to five, as drops.</summary>
    internal static Control Dots(int level)
    {
        StackPanel row = Row(4);
        for (int i = 1; i <= 5; i++)
        {
            row.Children.Add(new Border { Width = 13, Height = 13, CornerRadius = new CornerRadius(7), Background = i <= level ? Brand.Bands[Math.Min(i + 1, 6)] : Brand.Bands[0], VerticalAlignment = VerticalAlignment.Center });
        }

        row.Height = 24;
        return row;
    }
}
