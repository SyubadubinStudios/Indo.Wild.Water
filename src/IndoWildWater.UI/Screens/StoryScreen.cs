using Avalonia;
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

/// <summary>The campaign: six chapters, three stages each, in the order the story has them.</summary>
public sealed class StoryScreen : Screen
{
    private Chapter? _chapter;

    public override void Build()
    {
        _chapter ??= Campaign.Chapters.FirstOrDefault(c => c.Stages.Any(s => !Profile.Stages.Contains(s.Id))) ?? Campaign.Chapters[^1];
        StackPanel chapters = new() { Spacing = 4 };
        int number = 0;
        foreach (Chapter chapter in Campaign.Chapters)
        {
            number++;
            int done = chapter.Stages.Count(s => Profile.Stages.Contains(s.Id));
            TextBlock order = Text(number.ToString(System.Globalization.CultureInfo.InvariantCulture), "h1");
            order.Width = 44;
            order.Opacity = 0.9;
            TextBlock place = Text($"{chapter.Place} · {done}/{chapter.Stages.Count}", "small figure");
            place.Opacity = 0.75;
            Button row = Button(Columns("Auto,*", order, Column(0, Text(chapter.Name.ToString(), "h3"), place)), () => { _chapter = chapter; Build(); }, "row");
            if (chapter == _chapter)
            {
                row.Classes.Add("chosen");
            }

            chapters.Children.Add(row);
        }

        ArenaDefinition first = ArenaCatalog.Get(_chapter.Stages[^1].Arena);
        Megamendung cloud = new()
        {
            Picture = Brand.Picture(Shell.Platform.Assets, $"art/arenas/{first.Id}.jpg"), Shape = Megamendung.Bank, Count = 5, Step = 17, Fill = 0.86, Middle = new Point(0.52, 0.44), Unfolds = true, Height = 270,
        };
        TextBlock name = Text(_chapter.Name.ToString(), "title");
        (name.FontSize, name.LineHeight) = (40, 52);
        name.LetterSpacing = -1.5;
        TextBlock story = Text(_chapter.Story.ToString(), "lead");
        story.MaxWidth = 700;
        story.HorizontalAlignment = HorizontalAlignment.Left;

        Grid stages = Columns("*,16,*,16,*", [.. Enumerable.Range(0, 5).Select(i => i % 2 == 1 ? new Panel() : Card(_chapter.Stages[i / 2]))]);
        StackPanel body = Column(14, cloud, name, story, stages.Pad(0, 10, 0, 0));
        body.Margin = new Thickness(28, 0, 36, 26);
        Content = Columns("350,*", Rows("Auto,*", Heading(T("menu.story")).Pad(24, 22, 0, 14), Scroll(chapters.Pad(0, 0, 10, 0)).Pad(24, 0, 0, 0)), Scroll(body));
    }

    private Control Card(Stage stage)
    {
        bool done = Profile.Stages.Contains(stage.Id), open = Campaign.IsOpen(stage.Id, Profile.Stages);
        ArenaDefinition arena = ArenaCatalog.Get(stage.Arena);
        TextBlock where = Text($"{arena.Name} · {Strings.Mode(stage.Mode)}", "small soft");
        TextBlock brief = Text(stage.Brief.ToString());
        Control state = done ? Row(8, ArenaScreen.Medallion(Medal.Gold), Text(T("story.done"), "small h3"))
            : stage.Boss ? Text(T("story.boss"), "small h3") : Text(T("craft." + stage.Craft), "small soft");
        Button play = Button(T("story.play"), () => Shell.Play(Shell.Equip(new RunSetup { Arena = stage.Arena, Mode = stage.Mode, Craft = stage.Craft, RivalSkill = stage.RivalSkill }), stage.Id), open && !done ? "go" : "");
        play.IsEnabled = open;
        play.HorizontalAlignment = HorizontalAlignment.Stretch;
        if (!open)
        {
            TextBlock locked = Text(T("story.locked"), "small");
            locked.TextAlignment = TextAlignment.Center;
            play.Content = locked;
        }

        Grid content = Rows("*,Auto", Column(6, Text(stage.Name.ToString(), "h2"), where, brief.Pad(0, 6, 0, 0), state), play.Pad(0, 16, 0, 0));
        return new Border { Child = content, MinHeight = 220 }.Styled("card");
    }
}
