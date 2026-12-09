namespace NightPursuit.Render.Drawing;

/// <summary>
/// What brushes, pens and geometries share with WPF's <c>Freezable</c>: after <see cref="Freeze"/> they can no longer change
/// (a change throws), and <see cref="Native"/> is a cache slot for whatever a drawing surface converts them into, such as a
/// WPF pen or a frozen geometry. Renderers never touch <see cref="Native"/>; it stays settable on a frozen object.
/// </summary>
public abstract class Freezable
{
    public bool IsFrozen { get; private set; }

    public void Freeze() => IsFrozen = true;

    /// <summary>The surface's own converted copy of this object, or null if it has none yet.</summary>
    public object? Native { get; set; }

    /// <summary>Call before any change to the object's own state.</summary>
    protected void WritePreamble()
    {
        if (IsFrozen) throw new InvalidOperationException($"This {GetType().Name} is frozen and cannot be changed.");
    }
}
