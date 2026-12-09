using NightPursuit.Core.Missions;
using NightPursuit.Core.Session;

namespace NightPursuit.Phone;

/// <summary>
/// The missions bundled with the phone version: the campaign in Core's <see cref="Campaign.MissionIds"/> order, and the two
/// practice missions that test links may open (§6.6).
/// </summary>
public sealed class MissionSet
{
    /// <summary>The missions a <c>?mission=</c> test link may start. The campaign's own missions are not among them.</summary>
    public static readonly string[] PracticeIds = { "proving-ground", "patrol-ground" };

    readonly Dictionary<string, MissionDefinition> _practice = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="jsonById">Each mission file's text by its name without ".json" (for example "mission-01").</param>
    /// <exception cref="InvalidOperationException">A campaign or practice mission is missing.</exception>
    /// <exception cref="MissionFormatException">A mission file is not valid.</exception>
    public MissionSet(IReadOnlyDictionary<string, string> jsonById)
    {
        Campaign = [.. Core.Session.Campaign.MissionIds.Select(id => MissionLoader.Load(Json(jsonById, id), id))];
        foreach (var id in PracticeIds) _practice[id] = MissionLoader.Load(Json(jsonById, id), id);
    }

    static string Json(IReadOnlyDictionary<string, string> jsonById, string id) =>
        jsonById.TryGetValue(id, out var json) ? json : throw new InvalidOperationException($"The mission '{id}' is not bundled.");

    /// <summary>The six campaign missions, in order.</summary>
    public IReadOnlyList<MissionDefinition> Campaign { get; }

    /// <summary>The practice mission called <paramref name="id"/>, or null when there is no such practice mission (spaces around the name and letter case do not matter).</summary>
    public MissionDefinition? Practice(string? id) => id is null ? null : _practice.GetValueOrDefault(id.Trim());
}
