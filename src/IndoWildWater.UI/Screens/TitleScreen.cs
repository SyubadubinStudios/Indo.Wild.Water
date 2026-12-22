using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Localization;
using IndoWildWater.Core.Profile;
using IndoWildWater.UI.Controls;
using static IndoWildWater.UI.Ui;

namespace IndoWildWater.UI.Screens;

/// <summary>The front page: the name, the next thing to do, and everywhere else.</summary>
public sealed class TitleScreen : Screen
{
    private double _size;
    private double _line;

    public override void Build()
    {
        Megamendung cloud = new()
        {
            Picture = Brand.Picture(Shell.Platform.Assets, "art/keyart.jpg"), Shape = Megamendung.Billow, Count = 6, Step = 34, Fill = 0.70,
            Middle = new Point(0.70, 0.46), Breathes = true, Unfolds = true,
        };

        TextBlock name = Text("INDO\nWILD\nWATER", "title");
        TextBlock tagline = Text(T("menu.tagline"), "lead soft");
        tagline.MaxWidth = 400;
        tagline.HorizontalAlignment = HorizontalAlignment.Left;

        Stage? next = Campaign.Chapters.SelectMany(c => c.Stages).FirstOrDefault(s => !Profile.Stages.Contains(s.Id));
        Button story = Button(Way(T("menu.story"), next is null ? T("story.done") : $"{next.Name} · {ArenaCatalog.Get(next.Arena).Name}", true), () => Shell.Open(new StoryScreen()), "go");
        story.HorizontalAlignment = HorizontalAlignment.Stretch;
        story.HorizontalContentAlignment = HorizontalAlignment.Left;

        RunSetup today = ChallengeCode.Daily(DateOnly.FromDateTime(DateTime.Now));
        Button play = Button(Way(T("menu.play"), T("menu.arenas", ArenaCatalog.All.Count)), () => Shell.Open(new ArenaScreen()), "row");
        Button daily = Button(Way(T("menu.daily"), $"{ArenaCatalog.Get(today.Arena).Name} · {Strings.Mode(today.Mode)}"), () => Shell.Play(Shell.Equip(today)), "row");
        Button create = Button(Way(T("menu.create"), T("challenge.code")), () => Shell.Open(new ChallengeScreen()), "row");

        StackPanel ways = Column(4, story.Pad(0, 0, 0, 6), play, daily, create);
        ways.Width = 400;
        ways.HorizontalAlignment = HorizontalAlignment.Left;

        List<Control> rest =
        [
            Button(T("menu.character"), () => Shell.Open(new CharacterScreen(false))),
            Button(T("menu.garage"), () => Shell.Open(new GarageScreen())),
            Button(Profile.SkillPoints > 0 ? $"{T("menu.skills")} +{Profile.SkillPoints}" : T("menu.skills"), () => Shell.Open(new SkillScreen())),
            Button(T("menu.settings"), () => Shell.Open(new SettingsScreen())),
            Button(T("menu.credits"), () => Shell.Open(new CreditsScreen())),
        ];
        if (Shell.Platform.Quit is { } quit)
        {
            rest.Add(Button(T("menu.quit"), quit));
        }

        // Who is playing, where a surf report has its date line.
        ProgressBand level = new() { Width = 190, Height = 12, Value = Profile.LevelProgress };
        TextBlock player = Text(Profile.Name, "h2");
        TextBlock rank = Text($"{T("menu.level")} {Profile.Level}", "small soft figure");
        StackPanel who = Column(4, player, Row(10, rank, level.At(HorizontalAlignment.Left, VerticalAlignment.Center)));

        TextBlock credit = Text(Strings.Credit, "small soft");
        credit.TextWrapping = TextWrapping.NoWrap;

        StackPanel left = Column(22, name, tagline, ways);
        left.VerticalAlignment = VerticalAlignment.Center;
        Grid foot = Columns("Auto,*,Auto", who, new Panel(), Row(8, [.. rest]).At(HorizontalAlignment.Right, VerticalAlignment.Bottom));
        Grid page = Rows("*,Auto,Auto", left.Pad(0, 16, 0, 0), foot.Pad(0, 18, 0, 0), credit.Pad(0, 12, 0, 0));
        page.Margin = new Thickness(56, 20, 40, 18);
        Content = Layers(cloud, page);

        // On a phone held sideways the name goes on one line, so the ways into the game keep their room.
        void Fit(double height)
        {
            bool low = height is > 0 and < 690;
            string wanted = low ? "INDO WILD WATER" : "INDO\nWILD\nWATER";
            if (name.Text == wanted)
            {
                return;
            }

            name.Text = wanted;
            name.TextWrapping = TextWrapping.NoWrap;
            (name.FontSize, name.LineHeight) = low ? (40, 48) : (_size, _line);
            left.Spacing = low ? 12 : 22;
        }

        (_size, _line) = (name.FontSize, name.LineHeight);
        page.SizeChanged += (_, e) => Fit(e.NewSize.Height + 38);
        Fit(Bounds.Height);
    }

    private static StackPanel Way(string title, string detail, bool strong = false)
    {
        TextBlock first = Text(title, strong ? "h2" : "h3");
        TextBlock second = Text(detail, "small");
        second.Opacity = 0.78;
        second.TextTrimming = TextTrimming.CharacterEllipsis;
        second.TextWrapping = TextWrapping.NoWrap;
        return Column(0, first, second);
    }
}
