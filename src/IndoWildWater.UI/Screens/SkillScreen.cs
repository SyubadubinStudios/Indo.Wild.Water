using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using IndoWildWater.Core.Profile;
using IndoWildWater.UI.Controls;
using static IndoWildWater.UI.Ui;

namespace IndoWildWater.UI.Screens;

/// <summary>Four trees, three steps a skill.</summary>
public sealed class SkillScreen : Screen
{
    public override void Build()
    {
        Control[] columns = new Control[7];
        int at = 0;
        foreach (SkillTree tree in Enum.GetValues<SkillTree>())
        {
            StackPanel column = Column(12, Text(T($"tree.{tree}"), "h2").Pad(4, 0, 0, 0));
            foreach (Skill skill in SkillBook.All.Where(s => s.Tree == tree))
            {
                column.Children.Add(Card(skill));
            }

            columns[at++] = column;
            if (at < columns.Length)
            {
                columns[at++] = new Panel();
            }
        }

        TextBlock points = Text(Profile.SkillPoints.ToString(System.Globalization.CultureInfo.InvariantCulture), "h1");
        Control purse = Row(10, Text(T("skills.points"), "small soft").At(HorizontalAlignment.Right, VerticalAlignment.Center), points);
        Content = Rows("Auto,Auto,*", Heading(T("menu.skills"), purse).Pad(24, 22, 44, 6), Text(T("skills.note"), "soft").Pad(86, 0, 44, 16),
            Scroll(Columns("*,16,*,16,*,16,*", columns).Pad(44, 0, 44, 24)));
    }

    private Border Card(Skill skill)
    {
        int level = Profile.Skills.GetValueOrDefault(skill.Id);
        StackPanel pips = Row(5);
        for (int i = 0; i < Skill.MaxLevel; i++)
        {
            pips.Children.Add(new Border { Width = 26, Height = 10, CornerRadius = new CornerRadius(5), Background = i < level ? Brand.Bands[3 + i] : Brand.Bands[0] });
        }

        bool full = level >= Skill.MaxLevel;
        Button learn = Button(T("skills.learn"), () =>
        {
            if (Profile.Learn(skill.Id))
            {
                Shell.Audio.Play(Game.Audio.Sound.Token, 0.6f);
                Shell.Save();
                Build();
            }
        });
        learn.HorizontalAlignment = HorizontalAlignment.Stretch;
        // With nothing to spend, a wall of dead buttons says less than none.
        Control? action = Profile.SkillPoints > 0 && !full ? learn.Pad(0, 4, 0, 0) : full ? Text(T("skills.full"), "small h3") : null;
        return new Border { Child = Column(8, Text(skill.Name.ToString(), "h3"), Text(skill.About.ToString(), "small soft"), pips, action) }.Styled("card");
    }
}
