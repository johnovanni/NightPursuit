namespace NightPursuit.Phone;

/// <summary>What the phone keeps under <c>nightpursuit.game</c>.</summary>
public abstract record SavedGame;

/// <summary>A campaign to continue: the mission to play next (0-based), with the score and spare cars so far.</summary>
public sealed record SavedCampaign(int MissionIndex, int Score, int SpareCars) : SavedGame;

/// <summary>A finished game whose score qualified but whose initials were not saved yet.</summary>
public sealed record PendingScore(int Score, int MissionReached, bool Finished) : SavedGame;
