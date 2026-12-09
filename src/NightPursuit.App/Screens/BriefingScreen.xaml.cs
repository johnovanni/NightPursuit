using System.Windows;
using System.Windows.Controls;
using NightPursuit.Core.Missions;
using NightPursuit.Core.Session;

namespace NightPursuit.App.Screens;

/// <summary>
/// The mission briefing: the mission's title and text, its boss with a portrait, what you start with and what the road
/// holds. Every fact is words (NFR-3). A mission without a boss says so instead of showing the boss lines.
/// </summary>
public partial class BriefingScreen : UserControl
{
    public BriefingScreen() => InitializeComponent();

    public void Update(ScreenFlow flow)
    {
        var game = flow.Game;
        if (game is null) return;
        var m = game.Mission;

        MissionText.Text = game.Practice ? "PRACTICE" : $"MISSION {game.MissionIndex + 1} OF {game.Missions.Count}";
        TitleText.Text = m.Title.ToUpperInvariant();
        BriefingText.Text = m.Briefing;

        if (m.Boss is { } boss)
        {
            BossPanel.Visibility = Visibility.Visible;
            NoBossText.Visibility = Visibility.Collapsed;
            Portrait.Look = boss.Look;
            Portrait.Name = boss.Name;
            BossNameText.Text = "BOSS: " + boss.Name.ToUpperInvariant();
            PhasesText.Text = $"{boss.Phases.Count} PHASES";
            string? missileLine = BriefingWords.MissileWarning(boss);
            MissileText.Text = missileLine ?? "";
            MissileText.Visibility = missileLine is not null ? Visibility.Visible : Visibility.Collapsed;
        }
        else
        {
            BossPanel.Visibility = Visibility.Collapsed;
            NoBossText.Visibility = Visibility.Visible;
            NoBossText.Text = "NO BOSS: REACH THE END OF THE ROAD";
        }

        LoadoutText.Text = BriefingWords.Loadout(m);
        RoadText.Text = BriefingWords.Road(m);
        TrafficText.Text = BriefingWords.TrafficLine(m);
        PoliceText.Text = BriefingWords.PoliceLine(m);
        ScoreText.Text = $"SCORE {game.Score:00000}   SPARE CARS {game.SpareCars}";

        NoticeText.Text = flow.Notice ?? "";
        NoticeText.Visibility = flow.Notice is null ? Visibility.Collapsed : Visibility.Visible;
    }
}
