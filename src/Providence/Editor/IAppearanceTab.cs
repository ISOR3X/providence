using UnityEngine;
using Verse;

namespace Providence;

/// <summary>Where the preview next to a tab's tiles looks, and whether it shows the pawn's clothes.</summary>
public readonly record struct TabPreview(float Zoom, Vector3 Offset, bool Clothes)
{
    /// <summary>The head, zoomed in on.</summary>
    public static readonly TabPreview Head = new(1.6f, new Vector3(0f, 0f, 0.35f), true);

    /// <summary>The face, closer still.</summary>
    public static readonly TabPreview Face = new(2.4f, new Vector3(0f, 0f, 0.35f), true);

    /// <summary>The whole body, bare.</summary>
    public static readonly TabPreview Body = new(1.2f, new Vector3(0f, 0f, 0.1f), false);
}

/// <summary>
///     One tab of the styling section of a pawn's appearance: a grid of tiles, each showing the pawn with one of the
///     tab's defs in place of its own, and a click gives the pawn that def. A mod that adds to how a pawn looks adds
///     tabs by implementing this (see <see cref="AppearanceTab{T}" />), which is found like a section (see
///     <see cref="ExtensionPoint{T}" />, with <see cref="RequiresModAttribute" /> to say which mod it is for). Tabs are
///     drawn by <see cref="Order" />, then by label; a mod picks one a number between the others' (steps of 10).
/// </summary>
public interface IAppearanceTab
{
    string Label { get; }

    int Order { get; }

    TabPreview Preview { get; }

    /// <summary>Whether this pawn has what the tab changes; a tab it is not on is left out.</summary>
    bool On(Pawn pawn);

    /// <summary>
    ///     Called before the tab is drawn, for what a mod only sets up once it renders a pawn and the tab needs to
    ///     read.
    /// </summary>
    void Prepare(Pawn pawn);

    IEnumerable<Def> Options(Pawn pawn);

    Def? Current(Pawn pawn);

    void Set(Pawn pawn, Def option);

    /// <summary>Draws one tile: the pawn as it would look with <paramref name="option" />. The tile has its highlight.</summary>
    void DrawTile(Rect tile, Pawn pawn, Def option);

    string Tooltip(Def option);
}

/// <summary>An <see cref="IAppearanceTab" /> for the defs of one type.</summary>
public abstract class AppearanceTab<T>(string label, int order) : IAppearanceTab where T : Def
{
    public string Label { get; } = label;

    public int Order { get; } = order;

    /// <summary>Where the preview looks while this tab is open.</summary>
    public virtual TabPreview Preview => TabPreview.Head;

    public virtual bool On(Pawn pawn)
    {
        return true;
    }

    public virtual void Prepare(Pawn pawn)
    {
    }

    /// <summary>What the pawn could have; they are the tiles, in this order.</summary>
    protected abstract IEnumerable<T> Options(Pawn pawn);

    protected abstract T? Current(Pawn pawn);

    protected abstract void Set(Pawn pawn, T option);

    protected abstract void DrawTile(Rect tile, Pawn pawn, T option);

    /// <summary>What is said over a tile; the label of the def by default.</summary>
    protected virtual string Tooltip(T option)
    {
        return option.label.NullOrEmpty() ? option.ReadableDefName() : option.LabelCap.ToString();
    }

    IEnumerable<Def> IAppearanceTab.Options(Pawn pawn)
    {
        return Options(pawn);
    }

    Def? IAppearanceTab.Current(Pawn pawn)
    {
        return Current(pawn);
    }

    void IAppearanceTab.Set(Pawn pawn, Def option)
    {
        Set(pawn, (T)option);
    }

    void IAppearanceTab.DrawTile(Rect tile, Pawn pawn, Def option)
    {
        DrawTile(tile, pawn, (T)option);
    }

    string IAppearanceTab.Tooltip(Def option)
    {
        return Tooltip((T)option);
    }
}
