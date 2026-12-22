using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Craft;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Game;
using static IndoWildWater.UI.Ui;

namespace IndoWildWater.UI.Controls;

/// <summary>
/// What is worth knowing while riding, kept to the edges: the middle belongs to the water.
/// Texts are only touched when their value changes, so a steady frame lays nothing out again.
/// </summary>
public sealed class Hud : Panel
{
    private readonly GameSession _session;
    private readonly bool _touch;
    private readonly Pilot _pilot;
    private readonly TextBlock _score = Text("0", "h1 light figure");
    private readonly TextBlock _combo = Text("", "h3 light figure");
    private readonly ProgressBand _comboLeft = new() { Width = 170, Height = 7, Fill = Brand.Marigold, Ground = Brand.PlateLine };
    private readonly TextBlock _clock = Text("", "h2 light figure");
    private readonly TextBlock _clockLabel = Text("", "small light");
    private readonly TextBlock _count = Text("", "h3 light figure");
    private readonly StackPanel _standings = new() { Spacing = 1 };
    private readonly Border _standingsPlate;
    private readonly List<(TextBlock Place, TextBlock Name)> _rows = [];
    private readonly AdrenalineGauge _gauge = new();
    private readonly TextBlock _message = Text("", "h1 light");
    private readonly Border _messagePlate;
    private readonly TextBlock _prompt = Text("", "h3 light");
    private readonly TextBlock _promptKey = Text("", "small h3");
    private readonly Border _promptPlate;
    private readonly Border _promptCap;
    private readonly ArenaChart? _map;
    private readonly ProgressBand? _hull;
    private readonly ProgressBand? _stamina;
    private readonly TextBlock? _crew;
    private readonly ProgressBand? _flood;
    private float _messageLeft;
    private int _messageRank;
    private float _slow;
    private string _promptText = "";

    public Hud(GameSession session, Pilot pilot, bool touch)
    {
        (_session, _pilot, _touch) = (session, pilot, touch);
        IsHitTestVisible = false;
        Run run = session.Run;

        Border score = Plate(Column(2, _score, Row(10, _combo, _comboLeft.At(HorizontalAlignment.Left, VerticalAlignment.Center))));
        score.MinWidth = 196;
        Children.Add(score.At(HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(24, 22, 0, 0)));

        _standingsPlate = Plate(_standings);
        StackPanel right = Column(10, Plate(Column(0, _clockLabel, _clock, _count)), _standingsPlate);
        foreach (Control plate in right.Children)
        {
            plate.HorizontalAlignment = HorizontalAlignment.Right;
        }

        Children.Add(right.At(HorizontalAlignment.Right, VerticalAlignment.Top, new Thickness(0, 22, touch ? 164 : 24, 0)));
        _standingsPlate.IsVisible = false;

        // With thumbs in the lower corners the gauges move up beside the score.
        Children.Add(touch
            ? _gauge.At(HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(12, 96, 0, 0))
            : _gauge.At(HorizontalAlignment.Left, VerticalAlignment.Bottom, new Thickness(20, 0, 0, 14)));

        _message.TextAlignment = TextAlignment.Center;
        _messagePlate = new Border { Child = _message, Padding = new Thickness(28, 12), CornerRadius = new CornerRadius(32), Background = Brand.Plate, IsVisible = false };
        Children.Add(_messagePlate.At(HorizontalAlignment.Center, VerticalAlignment.Top, new Thickness(0, touch ? 150 : 118, 0, 0)));

        _promptCap = new Border { Background = Brand.White, CornerRadius = new CornerRadius(9), Padding = new Thickness(11, 3), Child = _promptKey, VerticalAlignment = VerticalAlignment.Center };
        _prompt.VerticalAlignment = VerticalAlignment.Center;
        _promptPlate = Plate(Row(12, _promptCap, _prompt));
        _promptPlate.IsVisible = false;
        Children.Add(_promptPlate.At(HorizontalAlignment.Center, VerticalAlignment.Bottom, new Thickness(0, 0, 0, 40)));

        if (run is RiverRun river)
        {
            _hull = new ProgressBand { Width = 150, Height = 9, Fill = Brand.Bands[2], Ground = Brand.PlateLine, Value = 1 };
            _stamina = new ProgressBand { Width = 150, Height = 9, Fill = Brand.Bands[1], Ground = Brand.PlateLine, Value = 1 };
            StackPanel state = Column(6, Gauge("run.hull", _hull), Gauge("skill", _stamina));
            if (river.Craft.Spec.Seats > 1)
            {
                _crew = Text("", "small light figure");
                state.Children.Add(Columns("70,*", Text(T("run.crew"), "small light"), _crew));
            }

            if (river.HasSurge)
            {
                _flood = new ProgressBand { Width = 150, Height = 9, Fill = Brand.Marigold, Ground = Brand.PlateLine };
                state.Children.Add(Gauge("run.flood", _flood));
            }

            _map = new ArenaChart { Width = 226, Height = 104, OnDark = true, Marker = 0f };
            _map.Show(run.Arena, run.Setup.Seed);
            StackPanel lower = Column(8, Plate(state), touch ? null : Plate(_map));
            foreach (Control plate in lower.Children)
            {
                plate.HorizontalAlignment = HorizontalAlignment.Right;
            }

            Children.Add(touch
                ? lower.At(HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(200, 122, 0, 0))
                : lower.At(HorizontalAlignment.Right, VerticalAlignment.Bottom, new Thickness(0, 0, 24, 22)));
        }

        Update(0f);
    }

    private static Grid Gauge(string label, ProgressBand band) =>
        Columns("70,*", Text(label == "skill" ? Core.Profile.SkillBook.All.First(s => s.Id == "stamina").Name.ToString() : T(label), "small light"), band.At(HorizontalAlignment.Left, VerticalAlignment.Center));

    private static Border Plate(Control content) => new Border { Child = content }.Styled("plate");

    private static void Set(TextBlock block, string text)
    {
        if (!string.Equals(block.Text, text, StringComparison.Ordinal))
        {
            block.Text = text;
        }
    }

    public void Update(float dt)
    {
        Run run = _session.Run;
        ScoreBoard board = run.Score;
        Set(_score, Number(board.Total));
        bool combo = board.Pending > 0;
        Set(_combo, combo ? $"+{Number(board.Pending)} ×{Math.Max(board.Multiplier - 1, 1)}" : "");
        _comboLeft.Opacity = combo ? 1 : 0;
        _comboLeft.Value = board.ComboLeft;
        _gauge.Show(board.Adrenaline, run.PlayerSpeed, run.Boosting);

        foreach (GameEvent item in _session.Events)
        {
            Announce(item);
        }

        Message(run, dt);
        Prompt(run);

        // The slower half of the display: ten times a second is plenty.
        _slow -= dt;
        if (_slow > 0f)
        {
            return;
        }

        _slow = 0.1f;
        Set(_clockLabel, T(run.TimeLeft is null ? "run.time" : "run.left"));
        Set(_clock, Clock(run.TimeLeft ?? run.Time));
        _clock.Foreground = run.TimeLeft < 10f ? Brand.Marigold : Brand.White;
        if (run is RiverRun river)
        {
            Set(_count, run.Setup.Mode switch
            {
                GameMode.Rescue or GameMode.Tsunami => $"{T("run.people")} {river.Rescued}/{river.PeopleTotal}",
                GameMode.CleanRiver => $"{T("run.trash")} {river.Trash}/{river.TrashTotal}",
                GameMode.Expedition => $"{T("run.photos")} {river.Photos}",
                _ => $"{run.Progress * 100f:0}%",
            });
            _hull!.Value = river.Craft.Durability;
            _hull.Fill = river.Craft.Durability < 0.3f ? Brand.Soga : Brand.Bands[2];
            _stamina!.Value = river.Craft.Stamina;
            if (_crew is not null)
            {
                Set(_crew, $"{river.Craft.Crew}/{river.Craft.Spec.Seats}");
            }

            if (_flood is not null)
            {
                _flood.Value = 1f - ((river.Craft.Spot.S - river.Surge) / 90f);
            }

            if (_map is not null && MathF.Abs(_map.Marker - run.Progress) > 0.006f)
            {
                _map.Marker = run.Progress;
                _map.InvalidateVisual();
            }
        }
        else if (run is SurfRun surf)
        {
            Set(_count, surf.WavesLeft >= 0 ? $"{T("run.wave")} {Math.Min(surf.WavesRidden + 1, surf.WavesRidden + surf.WavesLeft)}/{surf.WavesRidden + surf.WavesLeft}" : $"{T("run.wave")} {surf.WavesRidden + 1}");
        }

        Rank(run);
    }

    private void Rank(Run run)
    {
        IReadOnlyList<Standing> all = run.Standings;
        _standingsPlate.IsVisible = all.Count > 0;
        if (all.Count == 0)
        {
            return;
        }

        int count = Math.Min(all.Count, _touch ? 4 : 6);
        while (_rows.Count < count)
        {
            TextBlock place = Text("", "small light figure"), name = Text("", "small light");
            place.Width = 22;
            _rows.Add((place, name));
            _standings.Children.Add(Row(4, place, name));
        }

        // Always with the player in it, whoever else has to leave the list.
        int mine = 0;
        while (mine < all.Count - 1 && !all[mine].IsPlayer)
        {
            mine++;
        }

        for (int i = 0; i < count; i++)
        {
            int at = i == count - 1 && mine >= count ? mine : i;
            (TextBlock place, TextBlock name) = _rows[i];
            Set(place, (at + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
            Set(name, all[at].IsPlayer ? T("run.you") : all[at].Name);
            IBrush brush = all[at].IsPlayer ? Brand.Marigold : Brand.White;
            name.Foreground = place.Foreground = brush;
            name.FontWeight = all[at].IsPlayer ? FontWeight.ExtraBold : FontWeight.Medium;
        }
    }

    private void Announce(in GameEvent item)
    {
        if (item.Text is not { } key || item.Kind == EventKind.Fail)
        {
            return;
        }

        // Something big must not be hidden by something small that follows it.
        int rank = item.Kind switch
        {
            EventKind.Wipeout or EventKind.Capsize or EventKind.CrewLost => 4,
            EventKind.Rescue or EventKind.Pickup or EventKind.Photo => 3,
            EventKind.Warning or EventKind.WaveComing => 3,
            EventKind.Trick => item.Points >= 1000 ? 3 : 2,
            _ => 1,
        };
        if (_messageLeft > 0.7f && rank < _messageRank)
        {
            return;
        }

        bool worth = item.Points > 0 && item.Kind != EventKind.TakeOff;
        Say(worth ? $"{T(key)}  +{Number(item.Points)}" : T(key), rank, rank >= 3 ? 2.1f : 1.4f, item.Kind is EventKind.Wipeout or EventKind.Capsize or EventKind.Warning or EventKind.CrewLost);
    }

    private void Say(string text, int rank, float seconds, bool alarm = false)
    {
        Set(_message, text);
        _message.FontSize = rank >= 3 ? 30 : 22;
        _message.LineHeight = _message.FontSize * 1.25;
        _messagePlate.Background = alarm ? Brand.Soga : Brand.Plate;
        _messagePlate.IsVisible = true;
        _messagePlate.Opacity = 1;
        (_messageLeft, _messageRank) = (seconds, rank);
    }

    private void Message(Run run, float dt)
    {
        if (run.Phase == RunPhase.Countdown)
        {
            int left = (int)MathF.Ceiling(run.Countdown);
            if (left is > 0 and <= 3)
            {
                Say(left.ToString(System.Globalization.CultureInfo.InvariantCulture), 9, 0.3f);
            }

            return;
        }

        if (_messageRank == 9)
        {
            Say(T("run.go"), 3, 0.9f);
        }

        if (_messageLeft > 0f)
        {
            _messageLeft -= dt;
            _messagePlate.Opacity = Math.Clamp(_messageLeft * 4f, 0f, 1f);
            _messagePlate.IsVisible = _messageLeft > 0f;
        }
    }

    private void Prompt(Run run)
    {
        string text = "", key = "", pad = "";
        if (run.Phase == RunPhase.Running)
        {
            if (run is SurfRun surf)
            {
                switch (surf.Rider.State)
                {
                    case RideState.Waiting:
                        text = "run.wait";
                        break;
                    case RideState.Paddling when surf.Rider.TakeOffWindow > 0.55f:
                        (text, key, pad) = ("run.stand", "Space", "A");
                        break;
                    case RideState.Paddling:
                        text = "run.ready";
                        break;
                }
            }
            else if (run is RiverRun river)
            {
                if (river.Craft.Capsized)
                {
                    (text, key, pad) = ("run.roll", "Shift", "B");
                }
                else if (river.CanThrowRope)
                {
                    (text, key, pad) = ("run.rope", "Space", "A");
                }
            }
        }

        string shown = text + key + _pilot.UsesPad;
        if (shown == _promptText)
        {
            return;
        }

        _promptText = shown;
        _promptPlate.IsVisible = text.Length > 0;
        if (text.Length > 0)
        {
            _prompt.Text = T(text);
            _promptCap.IsVisible = key.Length > 0;
            _promptKey.Text = _touch ? text == "run.roll" ? "▼" : "▲" : _pilot.UsesPad ? pad : key;
        }
    }
}
