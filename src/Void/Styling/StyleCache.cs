namespace Void;

/// <summary>
///     Style cache based on <typeparamref name="TKey" />. The styles are shared, so they are frozen: changing one
///     throws.
/// </summary>
public sealed class StyleCache<TKey>(Func<TKey, Style> create) where TKey : struct
{
    private readonly Dictionary<TKey, Style> _styles = [];

    public Style Get(TKey key)
    {
        if (!_styles.TryGetValue(key, out var style))
            _styles[key] = style = create(key).Freeze();
        return style;
    }
}