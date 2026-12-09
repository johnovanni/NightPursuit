using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NightPursuit.Phone;

namespace NightPursuit.Web;

/// <summary>
/// The phone's store over the browser's <c>localStorage</c>, through main.js (<c>storageGet</c>, <c>storageSet</c>,
/// <c>storageRemove</c>, <c>storageAvailable</c>). Each of those catches what the browser throws (a private window that
/// refuses storage, a full store), so nothing here throws for the browser's sake.
/// </summary>
[SupportedOSPlatform("browser")]
public sealed partial class WebStore : IPhoneStore
{
    /// <summary>Asks the browser once (a test write and remove): a private window may refuse storage altogether.</summary>
    public bool Available { get; } = StorageAvailable();

    public string? Read(string key) => Available ? StorageGet(key) : null;

    public bool Write(string key, string value) => Available && StorageSet(key, value);

    public void Remove(string key)
    {
        if (Available) StorageRemove(key);
    }

    /// <summary>The value, or null when there is none or it cannot be read.</summary>
    [JSImport("storageGet", "main")]
    internal static partial string? StorageGet(string key);

    /// <summary>False when the value could not be kept (storage full or refused).</summary>
    [JSImport("storageSet", "main")]
    internal static partial bool StorageSet(string key, string value);

    [JSImport("storageRemove", "main")]
    internal static partial void StorageRemove(string key);

    [JSImport("storageAvailable", "main")]
    internal static partial bool StorageAvailable();
}
