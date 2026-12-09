// The renderers keep a little static state (LineArt.Quality, the boss bar's damage flash, the help box's longest line,
// LineArt's half-glow pen cache), so two tests drawing frames at the same time could disturb each other. The tests in
// this project are quick; run them one at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
