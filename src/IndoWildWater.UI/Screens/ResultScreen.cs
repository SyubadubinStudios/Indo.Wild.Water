using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Profile;
using IndoWildWater.Game;
using IndoWildWater.UI.Controls;
using static IndoWildWater.UI.Ui;

namespace IndoWildWater.UI.Screens;

/// <summary>How it went, what it was worth, and one more go.</summary>
public sealed class ResultScreen : Screen
{
    private RunResult? _result;
    private Reward? _reward;
    private Recording? _recording;
    private IReadOnlyList<Standing> _standings = [];

    public override Backdrop Backdrop => Backdrop.Run;

    public override void Build()
    {
        GameSession session = Shell.Session!;
        if (_result is null)
        {
            // Booked once, however often the screen is rebuilt.
            _result = session.Run.Result();
            _standings = session.Run.Standings;
            _recording = session.Recording;
            _reward = Profile.Apply(_result, Shell.StageId);
            if (_reward.NewRecord && ArenaScreen.Timed(_result.Setup.Mode))
            {
                Shell.Store.SaveGhost(PlayerProfile.Key(_result.Setup.Arena, _result.Setup.Mode), session.Track);
            }

            Shell.Save();
        }

        RunResult result = _result;
        Reward reward = _reward!;
        Megamendung medal = new()
        {
            Shape = Megamendung.Puff, Count = 5, Step = 13, Fill = 0.62, Core = result.Completed ? Brand.Of(result.Medal) : Brand.Bands[5], Unfolds = true, Width = 300, Height = 250, Middle = new Point(0.5, 0.52),
        };
        TextBlock place = Text(result.Place > 0 && _standings.Count > 0 ? result.Place.ToString(System.Globalization.CultureInfo.InvariantCulture) : "", "title");
        place.FontSize = place.LineHeight = 60;
        place.Foreground = result.Medal == Medal.None || !result.Completed ? Brand.White : Brand.Ink;
        Control badge = Layers(medal, place.At(HorizontalAlignment.Center, VerticalAlignment.Center));

        TextBlock title = Text(T(result.Completed ? "result.done" : "result.failed"), "title");
        (title.FontSize, title.LineHeight) = (40, 50);
        title.LetterSpacing = -1.5;
        StackPanel verdict = Column(6, title, Text($"{session.Run.Arena.Name} · {Core.Localization.Strings.Mode(result.Setup.Mode)}", "soft"));
        if (result.Reason is { } reason)
        {
            verdict.Children.Add(Text(T(reason)));
        }

        if (Shell.StageId is not null)
        {
            verdict.Children.Add(Text(T(reward.StageCleared || Campaign.Find(Shell.StageId)!.IsMetBy(result) ? "result.stage" : "result.stagefailed"), "h3"));
        }

        if (reward.NewRecord)
        {
            verdict.Children.Add(new Border { Background = Brand.Marigold, CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 4), HorizontalAlignment = HorizontalAlignment.Left, Child = Text(T("result.record"), "small h3") });
        }

        List<Control> facts =
        [
            ArenaScreen.Fact(T("result.score"), Large(Number(result.Score))),
            ArenaScreen.Fact(T("run.time"), Large(Clock(result.Time))),
            ArenaScreen.Fact(T("result.combo"), Large(Number(result.BestCombo))),
            ArenaScreen.Fact(T("result.tricks"), Large(Number(result.Tricks))),
        ];
        if (result.Rescued > 0)
        {
            facts.Add(ArenaScreen.Fact(T("run.people"), Large(Number(result.Rescued))));
        }

        if (result.Trash > 0)
        {
            facts.Add(ArenaScreen.Fact(T("run.trash"), Large(Number(result.Trash))));
        }

        if (result.Photos > 0)
        {
            facts.Add(ArenaScreen.Fact(T("run.photos"), Large(Number(result.Photos))));
        }

        StackPanel table = new() { Spacing = 2 };
        for (int i = 0; i < _standings.Count; i++)
        {
            Standing row = _standings[i];
            TextBlock name = Text($"{i + 1}  {(row.IsPlayer ? Profile.Name : row.Name)}", row.IsPlayer ? "small h3 figure" : "small figure");
            TextBlock value = Text(row.Value > 90000f ? Clock(100000f - row.Value) : ArenaCatalog.Get(result.Setup.Arena).IsSurf ? Number((int)row.Value) : $"{row.Value:0} m", row.IsPlayer ? "small h3 figure" : "small figure");
            table.Children.Add(Columns("*,Auto", name, value));
        }

        StackPanel growth = Column(6,
            Columns("*,Auto", Text($"{T("menu.level")} {Profile.Level}", "h3"), Text($"+{Number(reward.Experience)} {T("result.xp").ToLowerInvariant()}", "small soft figure")),
            new ProgressBand { Height = 14, Value = Profile.LevelProgress });
        if (reward.LevelAfter > reward.LevelBefore)
        {
            growth.Children.Add(Text(T("result.level", reward.LevelAfter), "h3"));
        }

        foreach (string unlocked in reward.Unlocked)
        {
            growth.Children.Add(Text(T("result.unlocked", T(unlocked)), "small"));
        }

        Button again = Button(T("run.again"), () => Shell.Play(result.Setup, Shell.StageId), "go");
        StackPanel ways = Row(10, again, Button(T("run.replay"), () => Shell.Watch(_recording!)).At(HorizontalAlignment.Left, VerticalAlignment.Center), Button(T("run.continue"), Shell.EndSession).At(HorizontalAlignment.Left, VerticalAlignment.Center));

        StackPanel right = Column(20, verdict, Wrap(26, facts), _standings.Count > 0 ? table : null, growth, ways);
        Grid inside = Columns("300,28,*", badge.At(HorizontalAlignment.Center, VerticalAlignment.Center), new Panel(), right);
        Border card = new() { Child = Scroll(inside), Background = Brand.Foam, CornerRadius = new CornerRadius(40), Padding = new Thickness(26, 30, 40, 30), MaxWidth = 960 };
        Border rim = new() { Child = card, Background = Brand.Bands[2], CornerRadius = new CornerRadius(52), Padding = new Thickness(12) };
        Border outer = new() { Child = rim, Background = Brand.Bands[4], CornerRadius = new CornerRadius(64), Padding = new Thickness(12) };
        Content = Layers(outer.At(HorizontalAlignment.Center, VerticalAlignment.Center, new Thickness(40, 24, 40, 24)));
    }

    private static TextBlock Large(string text)
    {
        TextBlock block = ArenaScreen.Figure(text);
        block.FontSize = 23;
        block.LineHeight = 29;
        return block;
    }

    public override bool Handle(Command command)
    {
        if (command == Command.Back)
        {
            Shell.EndSession();
            return true;
        }

        if (TopLevel.GetTopLevel(this)?.FocusManager is not { } focus)
        {
            return true;
        }

        NavigationDirection? way = command switch
        {
            Command.Left or Command.Up => NavigationDirection.Left,
            Command.Right or Command.Down => NavigationDirection.Right,
            _ => null,
        };
        if (way is { } direction)
        {
            focus.FindNextElement(direction, new FindNextElementOptions { SearchRoot = this })?.Focus(NavigationMethod.Directional);
        }
        else if (command == Command.Accept)
        {
            (focus.GetFocusedElement() as Button)?.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        }

        return true;
    }

    public override void Enter() => Shell.Session!.Stage.Mode = CameraMode.Cinematic;
}
