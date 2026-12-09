using NightPursuit.Core.Audio;
using NightPursuit.Core.Simulation;

namespace NightPursuit.Phone;

/// <summary>Which music the page plays.</summary>
public enum PhoneMusic { None = 0, Theme = 1, Boss = 2 }

/// <summary>
/// What should be heard, decided once a frame (§6.5): the music (which track, how loud, and a generation that goes up
/// when a mission starts over), the one-off cues and the steady sounds. It only reads the flow and the game; the page
/// plays the result, and only when SOUND is on. Nothing in the game depends on it.
/// </summary>
public sealed class PhoneSound
{
    readonly SoundDirector _director = new(new MusicSlots(new MusicManifest()));
    readonly List<CuePlay> _cues = new();
    World? _world;
    double _seenTime = double.NaN;
    bool _bossSeen;
    bool _holdGeneration;   // the hold screen already started this mission's generation
    PhoneScreen _lastScreen = PhoneScreen.Title;

    public PhoneMusic Music { get; private set; }

    /// <summary>1, or <see cref="MusicSlots.PauseLevel"/> while the mission is held.</summary>
    public double MusicLevel { get; private set; } = 1;

    /// <summary>Goes up each time a mission starts (the hold screen) or starts over (practice restart), so the page restarts the track.</summary>
    public int MusicGeneration { get; private set; }

    public LiveState Live { get; private set; } = LiveState.Silent;

    /// <summary>This frame's one-off sounds: the World's, then the menus'. Empty with sound off.</summary>
    public IReadOnlyList<CuePlay> Cues => _cues;

    public void Update(PhoneFlow flow, double realSeconds)
    {
        var screen = flow.Current;
        var run = flow.Session?.Run;
        WatchWorld(run?.World, screen);
        _lastScreen = screen;

        bool theme = screen is PhoneScreen.Hold or PhoneScreen.Play || flow.PausedBehind;
        Music = !theme ? PhoneMusic.None : _bossSeen ? PhoneMusic.Boss : PhoneMusic.Theme;
        MusicLevel = flow.PausedBehind ? MusicSlots.PauseLevel : 1;

        var menu = flow.TakeMenuCues();   // always taken, so they never pile up while sound is off
        _cues.Clear();
        if (!flow.Settings.Game.SoundOn)
        {
            Live = LiveState.Silent;
            return;
        }
        var frame = _director.Update(run, screen == PhoneScreen.Play, realSeconds);
        _cues.AddRange(frame.Cues);
        foreach (var c in menu) _cues.Add(new CuePlay(c));
        Live = frame.Live;
    }

    // A new World is a restart or the next mission; the boss has not appeared in it. Events are read once per new Time.
    void WatchWorld(World? world, PhoneScreen screen)
    {
        if (screen == PhoneScreen.Hold && _lastScreen != PhoneScreen.Hold)
        {
            MusicGeneration++;
            _holdGeneration = true;
            _bossSeen = false;
        }
        if (world is null) return;
        if (!ReferenceEquals(world, _world))
        {
            _world = world;
            _seenTime = double.NaN;
            _bossSeen = false;
            if (_holdGeneration) _holdGeneration = false;   // the hold screen counted this one
            else MusicGeneration++;
        }
        if (world.Time == _seenTime) return;
        _seenTime = world.Time;
        foreach (var e in world.Events)
            if (e is BossAppeared) _bossSeen = true;
    }

    /// <summary>The cues for the page: cue index, volume and pan for each of <see cref="Cues"/>.</summary>
    public double[] CueNumbers()
    {
        var numbers = new double[_cues.Count * 3];
        for (int i = 0; i < _cues.Count; i++)
        {
            numbers[i * 3] = (int)_cues[i].Cue;
            numbers[i * 3 + 1] = _cues[i].Volume;
            numbers[i * 3 + 2] = _cues[i].Pan;
        }
        return numbers;
    }
}
