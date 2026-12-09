using NightPursuit.Core.Audio;
using NightPursuit.Core.Missions;
using NightPursuit.Core.Simulation;
using static NightPursuit.Phone.Tests.PhoneFlowTests;

namespace NightPursuit.Phone.Tests;

public class PhoneSoundTests
{
    static PhoneFlow Playing(string? practice = null)
    {
        var f = NewFlow(practice: practice);
        if (practice is null) f.Tap("start");
        ToPlay(f);
        return f;
    }

    static PhoneMusic MusicOn(PhoneFlow f, PhoneSound s)
    {
        s.Update(f, 1 / 60.0);
        return s.Music;
    }

    static void PauseIt(PhoneFlow f)
    {
        f.Session!.Pause();
        Step(f);
        Assert.Equal(PhoneScreen.Pause, f.Current);
    }

    [Fact]
    public void Music_ThemeInPlay_BossFromAppearance_NoneOnTitleBriefingResult()
    {
        var f = NewFlow();
        var s = new PhoneSound();
        Assert.Equal(PhoneMusic.None, MusicOn(f, s));          // title
        f.Tap("start");
        Assert.Equal(PhoneMusic.None, MusicOn(f, s));          // briefing
        f.Tap("drive");
        Assert.Equal(PhoneMusic.Theme, MusicOn(f, s));         // hold
        f.Tap("hold");
        Step(f);                                               // play (events are read once per World time, as in the game)
        f.Session!.Run.World.Publish(new BossAppeared(f.Session.Run.World.Time, "X"));
        Assert.Equal(PhoneMusic.Boss, MusicOn(f, s));
        Step(f);
        Assert.Equal(PhoneMusic.Boss, MusicOn(f, s));          // stays boss once seen
        PauseIt(f);
        Assert.Equal(PhoneMusic.Boss, MusicOn(f, s));          // and under the pause menu
        f.Tap("quit");
        f.Tap("yes");
        Assert.Equal(PhoneScreen.Result, f.Current);
        Assert.Equal(PhoneMusic.None, MusicOn(f, s));
    }

    [Fact]
    public void Music_PauseLevel()
    {
        var f = Playing();
        var s = new PhoneSound();
        s.Update(f, 1 / 60.0);
        Assert.Equal(1, s.MusicLevel);
        PauseIt(f);
        s.Update(f, 1 / 60.0);
        Assert.Equal(MusicSlots.PauseLevel, s.MusicLevel);
        f.Tap("settings");
        s.Update(f, 1 / 60.0);
        Assert.Equal(PhoneMusic.Theme, s.Music);
        Assert.Equal(MusicSlots.PauseLevel, s.MusicLevel);
        f.Tap("back");
        f.Tap("quit");
        Assert.Equal(PhoneScreen.QuitCheck, f.Current);
        s.Update(f, 1 / 60.0);
        Assert.Equal(PhoneMusic.Theme, s.Music);
        Assert.Equal(MusicSlots.PauseLevel, s.MusicLevel);
        f.Tap("no");
        f.Tap("resume");
        s.Update(f, 1 / 60.0);
        Assert.Equal(1, s.MusicLevel);
    }

    [Fact]
    public void Music_NoneOnSettingsFromTitleAndQuitCheckFromBriefing()
    {
        var f = NewFlow();
        var s = new PhoneSound();
        f.Tap("settings");
        Assert.Equal(PhoneMusic.None, MusicOn(f, s));
        f.Tap("back");
        f.Tap("start");
        f.Tap("quit");
        Assert.Equal(PhoneScreen.QuitCheck, f.Current);
        Assert.Equal(PhoneMusic.None, MusicOn(f, s));
    }

    [Fact]
    public void Music_GenerationUp_OnRestartAndNextMission()
    {
        var f = Playing("proving-ground");
        var s = new PhoneSound();
        s.Update(f, 1 / 60.0);
        int g = s.MusicGeneration;
        s.Update(f, 1 / 60.0);
        Assert.Equal(g, s.MusicGeneration);                    // steady while playing
        Assert.True(g > 0);                                    // the hold screen counted this mission
        PauseIt(f);
        f.Tap("restart");
        Step(f);
        s.Update(f, 1 / 60.0);
        Assert.Equal(g + 1, s.MusicGeneration);

        var c = Playing();
        var t = new PhoneSound();
        t.Update(c, 1 / 60.0);
        int first = t.MusicGeneration;
        Finish(c, RunState.Completed);
        Assert.Equal(PhoneScreen.Result, c.Current);
        t.Update(c, 1 / 60.0);
        c.Tap("next");
        c.Tap("drive");
        c.Tap("hold");
        Step(c);
        t.Update(c, 1 / 60.0);
        Assert.True(t.MusicGeneration > first);
        int second = t.MusicGeneration;
        t.Update(c, 1 / 60.0);
        Assert.Equal(second, t.MusicGeneration);
    }

    [Fact]
    public void Sound_Off_NoCuesNoLive()
    {
        var f = Playing();
        f.Settings.Game.SoundOn = false;
        var s = new PhoneSound();
        f.Tap("settings");   // not on this screen: ignored, so the menu cue list stays empty
        for (int i = 0; i < 30; i++) { f.Frame(1 / 60.0, new TiltReading(0, 1, 0, 0, 0), true, 956, 440); s.Update(f, 1 / 60.0); }
        Assert.Empty(s.Cues);
        Assert.Same(LiveState.Silent, s.Live);
        Assert.Empty(s.CueNumbers());
        Assert.Equal(PhoneMusic.Theme, s.Music);   // decided anyway; the page plays it only when SOUND is on
    }

    [Fact]
    public void Sound_On_GunsGiveGunPlayer()
    {
        var f = Playing();
        f.Settings.Game.SoundOn = true;
        var s = new PhoneSound();
        bool heard = false, live = false;
        for (int i = 0; i < 60; i++)
        {
            f.Frame(1 / 60.0, new TiltReading(0, 1, 0, 0, 0), true, 956, 440);
            s.Update(f, 1 / 60.0);
            heard |= s.Cues.Any(c => c.Cue == SoundCue.GunPlayer);
            live |= s.Live.EngineOn;
        }
        Assert.True(heard);
        Assert.True(live);
        PauseIt(f);
        s.Update(f, 1 / 60.0);
        Assert.Same(LiveState.Silent, s.Live);
    }

    [Fact]
    public void MenuCues_ForwardBackLetter()
    {
        var f = NewFlow();
        f.Tap("start");
        Assert.Equal([SoundCue.MenuConfirm], f.TakeMenuCues());
        Assert.Empty(f.TakeMenuCues());
        f.Tap("nonsense");
        f.Tap("hold");                    // not on this screen
        Assert.Empty(f.TakeMenuCues());
        f.Tap("quit");
        f.Tap("no");
        Assert.Equal([SoundCue.MenuBack, SoundCue.MenuBack], f.TakeMenuCues());
        f.Tap("drive");
        f.Tap("hold");
        PauseIt(f);
        f.TakeMenuCues();
        f.Tap("settings");
        f.Tap("sound");
        f.Tap("music:+");
        f.Tap("back");
        Assert.Equal([SoundCue.MenuConfirm, SoundCue.MenuConfirm, SoundCue.MenuConfirm, SoundCue.MenuBack], f.TakeMenuCues());

        var g = NewFlow();
        g.Tap("start");
        g.Tap("quit");
        g.Tap("yes");                     // game over: initials only if it qualifies
        g.TakeMenuCues();
        if (g.Current == PhoneScreen.Result) g.Tap("next");
        if (g.Current == PhoneScreen.Initials)
        {
            g.Tap("letter:A");
            g.Tap("letter:1");            // not a letter: ignored
            Assert.Equal([SoundCue.MenuLetter], g.TakeMenuCues().Skip(1).ToArray());
        }
    }

    [Fact]
    public void MenuCues_PlayWithSoundOn_NotWithSoundOff()
    {
        var f = NewFlow();
        var s = new PhoneSound();
        f.Settings.Game.SoundOn = true;
        f.Tap("start");
        s.Update(f, 1 / 60.0);
        Assert.Equal([SoundCue.MenuConfirm], s.Cues.Select(c => c.Cue).ToArray());
        Assert.Equal([(double)(int)SoundCue.MenuConfirm, 1, 0], s.CueNumbers());
        f.Settings.Game.SoundOn = false;
        f.Tap("drive");
        s.Update(f, 1 / 60.0);
        Assert.Empty(s.Cues);
        f.Settings.Game.SoundOn = true;
        s.Update(f, 1 / 60.0);
        Assert.Empty(s.Cues);             // taken while off, not saved up
    }

    [Fact]
    public void Report_Indexes()
    {
        Assert.Equal(32, FrameReport.Length);
        var f = NewFlow();
        var s = new PhoneSound();
        var r = new double[FrameReport.Length];
        var tilt = new TiltReading(0.5, 0.25, 0, 12, 8);

        s.Update(f, 1 / 60.0);
        FrameReport.Write(f, s, tilt, r);
        Assert.Equal(-1, r[FrameReport.State]);
        Assert.Equal(0, r[FrameReport.WheelDeg]);
        Assert.Equal(0, r[FrameReport.Steer]);
        Assert.Equal(0, r[FrameReport.FireReady]);
        Assert.Equal((int)PhoneScreen.Title, r[FrameReport.Screen]);
        Assert.Equal(f.Version, r[FrameReport.FlowVersion]);
        Assert.Equal(TiltSteps.SteerFullDeg(f.Settings.SteeringStep), r[FrameReport.SteerFullDeg]);

        f.Settings.Game.SoundOn = true;
        f.Settings.Game.MusicVolume = 3;
        f.Settings.Game.EffectsVolume = 7;
        f.Settings.SteeringStep = 2;
        f.Tap("start");
        ToPlay(f);
        for (int i = 0; i < 30; i++)
        {
            f.Frame(1 / 60.0, new TiltReading(0.5, 1, 0, 12, 8), true, 956, 440);
            s.Update(f, 1 / 60.0);
        }
        FrameReport.Write(f, s, tilt, r);
        Assert.Equal((int)PhoneState.Playing, r[FrameReport.State]);
        Assert.Equal(12, r[FrameReport.WheelDeg]);
        Assert.Equal((int)PhoneScreen.Play, r[FrameReport.Screen]);
        Assert.Equal(f.Version, r[FrameReport.FlowVersion]);
        Assert.Equal(1, r[FrameReport.SoundOn]);
        Assert.Equal(3, r[FrameReport.MusicVolume]);
        Assert.Equal(7, r[FrameReport.EffectsVolume]);
        Assert.Equal((int)PhoneMusic.Theme, r[FrameReport.Music]);
        Assert.Equal(1, r[FrameReport.MusicLevel]);
        Assert.Equal(s.MusicGeneration, r[FrameReport.MusicGeneration]);
        Assert.Equal(s.Cues.Count, r[FrameReport.CueCount]);
        Assert.Equal(1, r[FrameReport.EngineOn]);
        Assert.Equal(s.Live.Speed01, r[FrameReport.Speed01]);
        Assert.True(r[FrameReport.Speed01] > 0);
        Assert.Equal(s.Live.Throttle01, r[FrameReport.Throttle01]);
        Assert.Equal(s.Live.OffRoad01, r[FrameReport.OffRoad01]);
        Assert.Equal(s.Live.Skid01, r[FrameReport.Skid01]);
        Assert.Equal(s.Live.Siren01, r[FrameReport.Siren01]);
        Assert.Equal(s.Live.SirenPan, r[FrameReport.SirenPan]);
        Assert.Equal(s.Live.Whine01, r[FrameReport.Whine01]);
        Assert.Equal(s.Live.WhineCloseness01, r[FrameReport.WhineCloseness01]);
        Assert.Equal(0, r[FrameReport.Punctured]);
        Assert.Equal(TiltSteps.SteerFullDeg(2), r[FrameReport.SteerFullDeg]);

        f.Settings.Game.SoundOn = false;
        s.Update(f, 1 / 60.0);
        FrameReport.Write(f, s, tilt, r);
        Assert.Equal(0, r[FrameReport.SoundOn]);
        Assert.Equal(0, r[FrameReport.EngineOn]);
        Assert.Equal(0, r[FrameReport.Speed01]);
        Assert.Equal(0, r[FrameReport.CueCount]);
    }

    [Fact]
    public void Report_ShortBufferThrows() =>
        Assert.Throws<ArgumentException>(() => FrameReport.Write(NewFlow(), new PhoneSound(), default, new double[31]));

    [Fact]
    public void Report_EachSteadySoundHasItsOwnIndex()
    {
        // Distinct values, so two swapped indexes cannot pass (sound.js reads each by its index).
        var live = new LiveState
        {
            EngineOn = true, Speed01 = 0.21, Throttle01 = 0.32, Punctured = true, OffRoad01 = 0.43, Skid01 = 0.54,
            Siren01 = 0.65, SirenPan = -0.76, Whine01 = 0.87, WhineCloseness01 = 0.98,
        };
        var report = new double[FrameReport.Length];
        FrameReport.WriteLive(live, report);
        Assert.Equal(1, report[FrameReport.EngineOn]);
        Assert.Equal(0.21, report[FrameReport.Speed01]);
        Assert.Equal(0.32, report[FrameReport.Throttle01]);
        Assert.Equal(1, report[FrameReport.Punctured]);
        Assert.Equal(0.43, report[FrameReport.OffRoad01]);
        Assert.Equal(0.54, report[FrameReport.Skid01]);
        Assert.Equal(0.65, report[FrameReport.Siren01]);
        Assert.Equal(-0.76, report[FrameReport.SirenPan]);
        Assert.Equal(0.87, report[FrameReport.Whine01]);
        Assert.Equal(0.98, report[FrameReport.WhineCloseness01]);
        // Nothing else is written.
        var others = Enumerable.Range(0, FrameReport.Length).Except(Enumerable.Range(FrameReport.EngineOn, 10));
        Assert.All(others, i => Assert.Equal(0, report[i]));
    }
}
