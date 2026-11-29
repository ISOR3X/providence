namespace Void;

/// <summary>
///     Provide scoped context to child branches.
///     Similar to provide/inject from Vue.
///     A value is found by its type, and by a name where one type is provided for more than one purpose.
///     An immutable linked list: <see cref="With{T}" /> returns a new link, so a scope can never
///     mutate the scope it was handed. Lookup walks toward the root, so the innermost
///     <see cref="With{T}" /> of a type and name shadows any outer one.
/// </summary>
public sealed class RenderContext
{
    private readonly string? _name;
    private readonly RenderContext? _parent;
    private readonly Type? _type;
    private readonly object? _value;

    private RenderContext(RenderContext? parent, Type? type, string? name, object? value)
    {
        (_parent, _type, _name, _value) = (parent, type, name, value);
    }

    public static RenderContext Empty { get; } = new(null, null, null, null);

    public RenderContext With<T>(T value, string? name = null)
    {
        return new RenderContext(this, typeof(T), name, value);
    }

    public bool TryGet<T>(out T value, string? name = null)
    {
        for (var c = this; c is not null; c = c._parent)
            if (c._type == typeof(T) && c._name == name)
            {
                value = (T)c._value!;
                return true;
            }

        value = default!;
        return false;
    }

    public T Get<T>(string? name = null)
    {
        return TryGet<T>(out var v, name)
            ? v
            : throw new InvalidOperationException(
                $"No {typeof(T)}{(name == null ? "" : $" named {name}")} provided in this scope");
    }
}
