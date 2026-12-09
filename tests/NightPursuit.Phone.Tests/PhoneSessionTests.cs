using NightPursuit.Core.Control;
using NightPursuit.Core.Hazards;
using NightPursuit.Core.Missions;
using NightPursuit.Core.Session;
using NightPursuit.Core.Simulation;
using NightPursuit.Core.Vehicles;
using NightPursuit.Render;
using NightPursuit.Render.Drawing;

namespace NightPursuit.Phone.Tests;

public class PhoneSessionTests
{
    internal static string ProvingGroundJson => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "content", "missions", "proving-ground.json"));

    const double Frame60 = 1 / 60.0, W = 956, H = 440;

    static PhoneSession NewSession() => new(ProvingGroundJson, 1);

    static TiltReading Tilt(double steer = 0, double gas = 0, double brake = 0) => new(steer, gas, brake, 0, 0);

    static void Run(PhoneSession s, double seconds, TiltReading tilt, bool guns = false)
    {
        for (int i = 0; i < Math.Round(seconds / Frame60); i++) s.Frame(Frame60, tilt, guns, W, H);
    }

    /// <summary>Drives to the end of the approach so the boss is on the road (as the Core finale tests do).</summary>
    internal static BossCar ToBoss(PhoneSession s)
    {
        var run = s.Run;
        run.World.Player.Distance += run.Director.DistanceRemaining(run.World);
        run.World.Player.Speed = 40;
        run.Update(ControlFrame.Empty, World.Step);
        return run.Director.Boss!;
    }

    [Fact]
    public void Starts_Playing_WithProvingGroundLoadout()
    {
        var s = NewSession();
        Assert.Equal(PhoneState.Playing, s.State);
        var lo = s.Run.World.Loadout;
        Assert.Equal((5, 3, 3, 2, 1), (lo.Oil.Charges, lo.Smoke.Charges, lo.Caltrops.Charges, lo.Missiles.Charges, lo.Strike.Charges));
        Assert.Equal("OIL ×5", s.SwitchLabel);
        Assert.Equal("DROP OIL", s.FireLabel);
        Assert.True(s.FireReady);
        Assert.Equal(0, s.GunHeat);
        Assert.False(s.GunsLocked);
        Assert.Equal("", s.ResultTitle);
        Assert.Empty(s.ResultLines);
    }

    [Fact]
    public void GasTilt_MovesCar()
    {
        var s = NewSession();
        Run(s, 3, Tilt(gas: 1));
        Assert.True(s.Run.World.Player.Speed > 20, $"{s.Run.World.Player.Speed} m/s");
    }

    [Fact]
    public void SteerTilt_TurnsNose()
    {
        var s = NewSession();
        Run(s, 2, Tilt(gas: 1));
        Run(s, 0.5, Tilt(steer: 1, gas: 1));
        Assert.True(s.Run.World.Player.Heading > 0.01, $"heading {s.Run.World.Player.Heading}");   // +1 = right, a positive heading
        var t = NewSession();
        Run(t, 2, Tilt(gas: 1));
        Run(t, 0.5, Tilt(steer: -1, gas: 1));
        Assert.True(t.Run.World.Player.Heading < -0.01, $"heading {t.Run.World.Player.Heading}");
    }

    [Fact]
    public void Guns_FireTracers()
    {
        var s = NewSession();
        Run(s, 0.3, Tilt(), guns: true);
        Assert.Contains(s.Run.World.Tracers, t => !t.Hostile);
        Assert.True(s.GunHeat > 0);
    }

    [Fact]
    public void Guns_HeldLong_Lock()
    {
        var s = NewSession();
        for (int i = 0; i < 60 * 10 && !s.GunsLocked; i++) s.Frame(Frame60, Tilt(), true, W, H);
        Assert.True(s.GunsLocked);
        Assert.Equal(1, s.GunHeat);
    }

    [Fact]
    public void FireSelected_DropsOil()
    {
        var s = NewSession();
        s.Frame(Frame60, Tilt(), false, W, H);
        s.FireSelected();
        Assert.Single(s.Run.World.Hazards.OfType<OilSlick>());
        Assert.Equal(4, s.Run.World.Loadout.Oil.Charges);
        Assert.Equal("OIL ×4", s.SwitchLabel);
    }

    [Fact]
    public void FireSelected_WhileCoolingDown_DoesNothing()
    {
        var s = NewSession();
        s.Frame(Frame60, Tilt(), false, W, H);
        s.FireSelected();
        Assert.False(s.FireReady);   // the oil's cooldown
        s.FireSelected();
        Assert.Single(s.Run.World.Hazards.OfType<OilSlick>());
        Assert.DoesNotContain(s.Run.World.RecentMessages.OfType<Message>(), m => m.Text.Contains("NOT READY"));
    }

    [Fact]
    public void Switch_ThenFire_FiresMissile()
    {
        var s = NewSession();
        s.Frame(Frame60, Tilt(), false, W, H);
        s.Switch();
        Assert.Equal("SMOKE ×3", s.SwitchLabel);
        s.Switch();
        s.Switch();
        Assert.Equal("MISSILE ×2", s.SwitchLabel);
        Assert.Equal("FIRE MISSILE", s.FireLabel);
        s.FireSelected();
        Assert.Single(s.Run.World.Missiles);
        Assert.Equal(1, s.Run.World.Loadout.Missiles.Charges);
    }

    [Fact]
    public void Pause_StopsTime()
    {
        var s = NewSession();
        Run(s, 1, Tilt(gas: 1));
        s.Pause();
        Assert.Equal(PhoneState.Paused, s.State);
        double t = s.Run.World.Time, d = s.Run.World.Player.Distance;
        Run(s, 1, Tilt(gas: 1), guns: true);
        Assert.Equal(t, s.Run.World.Time);
        Assert.Equal(d, s.Run.World.Player.Distance);
        s.FireSelected();
        Assert.Empty(s.Run.World.Hazards.OfType<OilSlick>());
    }

    [Fact]
    public void Resume()
    {
        var s = NewSession();
        Run(s, 1, Tilt(gas: 1));
        s.Pause();
        Run(s, 0.5, Tilt(gas: 1));
        s.Resume();
        Assert.Equal(PhoneState.Playing, s.State);
        double t = s.Run.World.Time;
        Run(s, 0.5, Tilt(gas: 1));
        Assert.True(s.Run.World.Time > t);
    }

    [Fact]
    public void Pause_WhileRespawning_HoldsTheRespawn()
    {
        var s = NewSession();
        s.Frame(Frame60, Tilt(), false, W, H);
        s.Run.ForceStateForDiagnostics(RunState.Respawning, 3);
        s.Pause();
        Assert.Equal(PhoneState.Paused, s.State);
        Run(s, 1, Tilt());
        Assert.Equal(3, s.Run.StateTimer);
        s.Resume();
        Assert.Equal(PhoneState.Respawning, s.State);
        Run(s, 0.5, Tilt());
        Assert.True(s.Run.StateTimer < 3);
    }

    [Fact]
    public void Restart_FromPause_ResetsRun()
    {
        var s = NewSession();
        Run(s, 2, Tilt(gas: 1));
        s.Switch();
        s.FireSelected();
        var oldWorld = s.Run.World;
        s.Pause();
        s.Restart();
        Assert.Equal(PhoneState.Playing, s.State);
        Assert.NotSame(oldWorld, s.Run.World);
        Assert.Equal(0, s.Run.World.Time);
        Assert.Equal(0, s.Run.World.Player.Speed);
        Assert.Equal("OIL ×5", s.SwitchLabel);   // the weapon buttons start over too
        Assert.Equal(3, s.Run.World.Loadout.Smoke.Charges);
    }

    [Fact]
    public void Restart_WhilePlaying_IsIgnored()
    {
        var s = NewSession();
        Run(s, 1, Tilt(gas: 1));
        var world = s.Run.World;
        s.Restart();
        Assert.Same(world, s.Run.World);
        Assert.DoesNotContain(s.Run.World.RecentMessages.OfType<Message>(), m => m.Text.Contains("RESTART"));   // no keyboard hint on the phone
    }

    [Fact]
    public void Frame_LongStall_IsCapped()
    {
        var s = NewSession();
        s.Frame(30, Tilt(gas: 1), false, W, H);
        Assert.InRange(s.Run.World.Time, 0.25 - World.Step / 2, 0.25 + 1e-9);   // a quarter of a second, no more
    }

    [Fact]
    public void Frame_BadSeconds_AreTreatedAsNone()
    {
        var s = NewSession();
        s.Frame(double.NaN, Tilt(gas: 1), false, W, H);
        s.Frame(-1, Tilt(gas: 1), false, W, H);
        Assert.Equal(0, s.Run.World.Time);
        Run(s, 0.5, Tilt(gas: 1));
        Assert.True(s.Run.World.Time > 0.4);
    }

    [Fact]
    public void Frame_RecordsCommands()
    {
        var s = NewSession();
        s.Frame(Frame60, Tilt(), false, W, H);
        Assert.NotEmpty(s.Commands);
        Assert.NotEmpty(s.Strings);
        var log = CanvasReplay.Run(s.Commands, s.Strings);
        Assert.Contains(log, l => l.StartsWith("fillText"));
        Assert.Contains("fillText \"PAUSE: TOP RIGHT\"", string.Join("\n", log));   // the phone's help is on until the first gas
        Assert.True(s.LastUpdateMs >= 0);
        Assert.True(s.LastDrawMs > 0);
    }

    [Fact]
    public void CommandBuffer_IsTheFrameWithoutACopy()
    {
        var s = NewSession();
        s.Frame(Frame60, Tilt(gas: 1), false, W, H);
        var buffer = s.CommandBuffer;
        Assert.True(buffer.Length > 0);
        Assert.Equal(s.Commands, buffer.ToArray());
        Assert.True(buffer == s.CommandBuffer);                  // the same memory each time it is asked for, not a copy
    }

    [Fact]
    public void StringsChanged_OnlyWhenTheTableDiffers()
    {
        var s = NewSession();
        s.Frame(Frame60, Tilt(), false, W, H);
        Assert.True(s.StringsChanged);                           // the first frame with text
        s.Frame(0, Tilt(), false, W, H);
        Assert.False(s.StringsChanged);                          // nothing moved: the same words
        s.Frame(0, Tilt(gas: 1), false, W, H);
        Assert.True(s.StringsChanged);                           // the help went away at the first gas
        Assert.DoesNotContain("PAUSE: TOP RIGHT", s.Strings);
        s.Frame(0, Tilt(gas: 1), false, W, H);
        Assert.False(s.StringsChanged);
    }

    [Fact]
    public void LabelsVersion_GoesUpWhenALabelChanges()
    {
        var s = NewSession();
        s.Frame(Frame60, Tilt(), false, W, H);
        int v = s.LabelsVersion;
        Assert.True(v > 0);
        s.Frame(Frame60, Tilt(), false, W, H);
        Assert.Equal(v, s.LabelsVersion);
        s.Switch();                                               // OIL ×5 → SMOKE ×3
        Assert.Equal(v, s.LabelsVersion);                         // counted at the next frame
        s.Frame(Frame60, Tilt(), false, W, H);
        Assert.Equal(v + 1, s.LabelsVersion);
        Assert.Equal("SMOKE ×3", s.SwitchLabel);
    }

    [Fact]
    public void FrameReport_HasTheFramesNumbers()
    {
        var s = NewSession();
        var tilt = new TiltReading(0.5, 0.25, 0, 12, 8);
        s.Frame(Frame60, tilt, false, W, H);
        var report = new double[FrameReport.Length];
        FrameReport.Write(s, tilt, report);
        Assert.Equal((int)PhoneState.Playing, report[FrameReport.State]);
        Assert.Equal(12, report[FrameReport.WheelDeg]);
        Assert.Equal(8, report[FrameReport.PitchDeg]);
        Assert.Equal(0.5, report[FrameReport.Steer]);
        Assert.Equal(0.25, report[FrameReport.Gas]);
        Assert.Equal(0, report[FrameReport.Brake]);
        Assert.Equal(1, report[FrameReport.FireReady]);
        Assert.Equal(s.GunHeat, report[FrameReport.GunHeat]);
        Assert.Equal(0, report[FrameReport.GunsLocked]);
        Assert.Equal(s.LastUpdateMs, report[FrameReport.UpdateMs]);
        Assert.Equal(s.LastDrawMs, report[FrameReport.DrawMs]);
        Assert.Equal(s.LabelsVersion, report[FrameReport.LabelsVersion]);

        s.Pause();
        s.Frame(Frame60, tilt, false, W, H);
        FrameReport.Write(s, tilt, report);
        Assert.Equal((int)PhoneState.Paused, report[FrameReport.State]);
        Assert.Throws<ArgumentException>(() => FrameReport.Write(s, tilt, new double[FrameReport.Length - 1]));
    }

    [Fact]
    public void Help_HidesAtFirstGas()
    {
        var s = NewSession();
        s.Frame(Frame60, Tilt(gas: 0.15), false, W, H);
        Assert.Contains("PAUSE: TOP RIGHT", s.Strings);
        s.Frame(Frame60, Tilt(gas: 0.25), false, W, H);
        Assert.DoesNotContain("PAUSE: TOP RIGHT", s.Strings);
        s.Frame(Frame60, Tilt(), false, W, H);
        Assert.DoesNotContain("PAUSE: TOP RIGHT", s.Strings);
    }

    [Fact]
    public void PhoneLabels_AreThePhonesWords()
    {
        var l = PhoneLabels.Labels;
        Assert.Null(l.HudHint);
        Assert.Null(l.WeaponHint);
        Assert.Equal("TAP TO SKIP", l.FinaleSkipHint);
        Assert.Equal(["CONTROL  TILT", "TILT AWAY: GAS    TILT BACK: BRAKE", "TURN THE PHONE TO STEER"], l.ControlLines);
        Assert.Equal(
        [
            "TURN THE PHONE TO STEER", "TILT AWAY: GAS    TILT BACK: BRAKE", "GUNS: HOLD THE MIDDLE BUTTON",
            "SWITCH CHOOSES A WEAPON, FIRE USES IT", "PAUSE: TOP RIGHT", "Tilt away to start.",
        ], l.HelpLines);
    }

    [Fact]
    public void Hud_NamesNoKeys()
    {
        var s = NewSession();
        s.Frame(Frame60, Tilt(gas: 1), false, W, H);   // help gone: only the HUD's own words are left
        Assert.Contains("CONTROL  TILT", s.Strings);
        Assert.Contains("TILT AWAY: GAS    TILT BACK: BRAKE", s.Strings);
        Assert.DoesNotContain(s.Strings, t => t.Contains("RAMP PEDAL") || t.Contains("Up/W") || t.Contains("Down/S") || t.Contains("C: cruise"));
    }

    [Fact]
    public void Guns_AfterResume_WaitForARelease()
    {
        var s = NewSession();
        s.Frame(Frame60, Tilt(), false, W, H);
        s.Pause();
        s.Frame(Frame60, Tilt(), true, W, H);
        s.Resume();
        Run(s, 0.3, Tilt(), guns: true);   // still held from tapping RESUME: no shots
        Assert.DoesNotContain(s.Run.World.Tracers, t => !t.Hostile);
        Assert.Equal(0, s.GunHeat);
        s.Frame(Frame60, Tilt(), false, W, H);   // let go
        Run(s, 0.3, Tilt(), guns: true);
        Assert.Contains(s.Run.World.Tracers, t => !t.Hostile);
    }

    [Fact]
    public void Guns_AfterRestart_WaitForARelease()
    {
        var s = NewSession();
        s.Frame(Frame60, Tilt(), false, W, H);
        s.Pause();
        s.Restart();
        Run(s, 0.3, Tilt(), guns: true);
        Assert.DoesNotContain(s.Run.World.Tracers, t => !t.Hostile);
        s.Frame(Frame60, Tilt(), false, W, H);
        Run(s, 0.3, Tilt(), guns: true);
        Assert.Contains(s.Run.World.Tracers, t => !t.Hostile);
    }

    [Fact]
    public void Guns_HeldThroughARespawn_WaitForARelease()
    {
        var s = NewSession();
        s.Frame(Frame60, Tilt(), false, W, H);
        s.Run.ForceStateForDiagnostics(RunState.Respawning, 0.1);
        for (int i = 0; i < 60 && s.State != PhoneState.Playing; i++) s.Frame(Frame60, Tilt(), true, W, H);
        Assert.Equal(PhoneState.Playing, s.State);
        Run(s, 0.3, Tilt(), guns: true);   // the new car does not start firing by itself
        Assert.DoesNotContain(s.Run.World.Tracers, t => !t.Hostile);
        s.Frame(Frame60, Tilt(), false, W, H);
        Run(s, 0.3, Tilt(), guns: true);
        Assert.Contains(s.Run.World.Tracers, t => !t.Hostile);
    }

    [Fact]
    public void Guns_HeldFromTheStart_Fire()
    {
        var s = NewSession();
        Run(s, 0.3, Tilt(), guns: true);   // no latch at the start of a session
        Assert.Contains(s.Run.World.Tracers, t => !t.Hostile);
    }

    [Fact]
    public void CanRestart_OnlyWhenPausedOrOver()
    {
        var s = NewSession();
        s.Frame(Frame60, Tilt(), false, W, H);
        Assert.False(s.CanRestart);   // driving
        s.Pause();
        Assert.True(s.CanRestart);
        s.Resume();
        s.Run.ForceStateForDiagnostics(RunState.Respawning, 3);
        s.Pause();
        Assert.False(s.CanRestart);   // paused during a respawn: wait for the new car
        s.Resume();
        s.Run.ForceStateForDiagnostics(RunState.GameOver);
        Assert.True(s.CanRestart);
    }

    [Fact]
    public void HudRects_NoWeaponPanel()
    {
        var s = NewSession();
        Assert.Empty(s.HudRects);   // nothing laid out before the first frame
        s.Frame(Frame60, Tilt(), false, W, H);
        var names = s.HudRects.Select(r => r.Name).ToList();
        Assert.DoesNotContain("weapon panel", names);
        Assert.Contains("radar", names);
        Assert.Contains("mirror", names);
        Assert.Contains("readouts", names);
        Assert.Contains("help", names);
        s.Frame(Frame60, Tilt(gas: 1), false, W, H);
        Assert.DoesNotContain("help", s.HudRects.Select(r => r.Name));
    }

    [Fact]
    public void TextScale_AtIphone18ProMax_Gives12px()
    {
        var s = NewSession();
        s.Frame(Frame60, Tilt(), false, 956, 440);
        // "SPARE CARS" is HUD text at the usual 13 units; the canvas draws it at the Consolas size x 0.5498 / 0.6.
        var log = CanvasReplay.Run(s.Commands, s.Strings);
        int at = log.FindIndex(l => l.StartsWith("fillText \"SPARE CARS\""));
        Assert.True(at > 0);
        string font = log.Take(at).Last(l => l.StartsWith("font "));
        double drawn = double.Parse(font.Split(' ').Last().Replace("px", ""), System.Globalization.CultureInfo.InvariantCulture);
        double nominal = drawn / MonoFont.DrawSize(1);
        Assert.True(nominal >= 12 - 1e-4, $"{nominal} px");
        Assert.Equal(12, nominal, 3);   // exactly the 12 px the formula aims for
    }

    [Fact]
    public void TextScale_Formula()
    {
        foreach (var (w, h) in new[] { (956.0, 440.0), (932.0, 430.0), (844.0, 390.0), (568.0, 320.0), (800.0, 360.0), (1280.0, 720.0), (2560.0, 1440.0) })
        {
            double k = HudLayout.ScaleFor(w, h);
            Assert.Equal(Math.Clamp(12 / (13 * k), 1, 2), PhoneLayout.TextScale(w, h), 12);
        }
        Assert.Equal(2, PhoneLayout.TextScale(568, 320));     // capped: the text there is 11.6 px
        Assert.Equal(1, PhoneLayout.TextScale(2560, 1440));   // never smaller than Windows' normal
    }

    [Fact]
    public void SkipFinale_InFinale_EndsIt()
    {
        var s = NewSession();
        s.Frame(Frame60, Tilt(gas: 1), false, W, H);
        var boss = ToBoss(s);
        s.Run.World.Destroy(boss, KillCause.Missile);
        s.Frame(Frame60, Tilt(), false, W, H);
        Assert.Equal(PhoneState.Finale, s.State);
        Run(s, 1.2, Tilt());   // skipping works after the finale's first second
        Assert.Contains("TAP TO SKIP", s.Strings);
        s.SkipFinale();
        Assert.Equal(PhoneState.Completed, s.State);
        Assert.Equal("MISSION COMPLETE", s.ResultTitle);
        Assert.Contains("GLASS WASP DESTROYED", s.ResultLines);
        Assert.Contains(s.ResultLines, l => l.StartsWith("SCORE "));
        Assert.Contains(s.ResultLines, l => l.StartsWith("ARMOR LEFT "));
    }

    [Fact]
    public void SkipFinale_OutsideTheFinale_DoesNothing()
    {
        var s = NewSession();
        s.Frame(Frame60, Tilt(), false, W, H);
        s.SkipFinale();
        Assert.Equal(PhoneState.Playing, s.State);
    }

    [Fact]
    public void Results_GameOverAndEscaped()
    {
        var s = NewSession();
        s.Frame(Frame60, Tilt(), false, W, H);
        s.Run.World.Score = 1234;
        s.Run.ForceStateForDiagnostics(RunState.GameOver);
        Assert.Equal(PhoneState.GameOver, s.State);
        Assert.Equal("GAME OVER", s.ResultTitle);
        Assert.Contains("FINAL SCORE 01234", s.ResultLines);
        s.Restart();   // PLAY AGAIN
        Assert.Equal(PhoneState.Playing, s.State);

        s.Run.ForceStateForDiagnostics(RunState.Escaped);
        Assert.Equal(PhoneState.Escaped, s.State);
        Assert.Equal("MISSION FAILED", s.ResultTitle);
        Assert.Contains("THE BOSS ESCAPED", s.ResultLines);
    }

    [Fact]
    public void Glow_Light_RecordsFewerStrokes()
    {
        int Strokes(GlowQuality glow)
        {
            var s = NewSession();
            s.Glow = glow;
            Assert.Equal(glow, s.Glow);
            s.Frame(Frame60, Tilt(), false, W, H);
            return CanvasReplay.Run(s.Commands, s.Strings).Count(l => l == "stroke");
        }
        try
        {
            int full = Strokes(GlowQuality.Full), light = Strokes(GlowQuality.Light);
            Assert.True(light < full, $"{light} < {full}");
        }
        finally { LineArt.Quality = GlowQuality.Full; }
    }

    // ---- a session on a Game (stage 2) ----

    static Game CampaignGame(int missionIndex = 0)
    {
        var missions = PhoneFlowTests.Missions.Campaign;
        var g = Game.ContinueAt(missions, new FeelSettings(), new GameSettings(), missionIndex, 0, 3);
        g.StartMission();
        return g;
    }

    [Fact]
    public void OnGame_PlaysItsRun_FrameCallsGameUpdate()
    {
        var g = CampaignGame();
        var s = new PhoneSession(g);
        Assert.Same(g, s.Game);
        Assert.Same(g.Run, s.Run);
        Run(s, 1, Tilt(gas: 1));
        Assert.True(g.Run!.World.Time > 0.9);
        s.Run.ForceStateForDiagnostics(RunState.Completed);
        s.Frame(Frame60, Tilt(), false, W, H);
        Assert.Equal(GameStage.MissionComplete, g.Stage);   // Game.Update saw the end
    }

    [Fact]
    public void OnGame_NotStarted_Throws()
    {
        var g = Game.ContinueAt(PhoneFlowTests.Missions.Campaign, new FeelSettings(), new GameSettings(), 0, 0, 3);
        Assert.Throws<ArgumentException>(() => new PhoneSession(g));
    }

    [Fact]
    public void OnGame_HelpInMission1AndPractice_Only()
    {
        Assert.True(new PhoneSession(CampaignGame(0)).ShowHelp);
        Assert.False(new PhoneSession(CampaignGame(1)).ShowHelp);
        Assert.True(NewSession().ShowHelp);   // practice
        var s = new PhoneSession(CampaignGame(1));
        s.Frame(Frame60, Tilt(), false, W, H);
        Assert.DoesNotContain("PAUSE: TOP RIGHT", s.Strings);
    }

    [Fact]
    public void OnGame_Campaign_RestartDoesNothing()
    {
        var s = new PhoneSession(CampaignGame());
        Run(s, 1, Tilt(gas: 1));
        var world = s.Run.World;
        s.Pause();
        Assert.False(s.CanRestart);
        s.Restart();
        Assert.Same(world, s.Run.World);
        Assert.Equal(PhoneState.Paused, s.State);
    }

    [Fact]
    public void Shake_ReachesTheFrame()
    {
        var s = NewSession();
        Assert.True(s.Shake);
        s.Shake = false;
        Assert.False(s.Shake);
    }

    [Fact]
    public void StageOneConstructor_IsAPracticeGameWithThatSeed()
    {
        var s = new PhoneSession(ProvingGroundJson, 5);
        Assert.True(s.Game.Practice);
        Assert.Single(s.Game.Missions);
        Assert.Equal("proving-ground", s.Game.Mission.Id);
        var t = new PhoneSession(ProvingGroundJson, 5);
        Run(s, 2, Tilt(gas: 1));
        Run(t, 2, Tilt(gas: 1));
        Assert.Equal(s.Run.World.Agents.Select(a => a.Distance), t.Run.World.Agents.Select(a => a.Distance));
    }
}
