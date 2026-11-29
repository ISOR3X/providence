using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence.Components;

/// <summary>
///     How a picker shows what a <see cref="PickerFit{T}" /> found: a problem in the error colour, a broken rule in the
///     warning colour, the same in the row's name, its tooltip and the details.
/// </summary>
public static class FitReasons
{
    /// <summary>The colour of an item's name: a problem wins over a broken rule, which wins over neither.</summary>
    public static Color LabelColor<T>(PickerFit<T> fit, T item) where T : notnull
    {
        if (!fit.Compatible(item)) return ComponentColor.Error.ToColor();
        return fit.WithinLimits(item) ? Color.white : ComponentColor.Warning.ToColor();
    }

    /// <summary>The item's description, with under it what is wrong with picking it.</summary>
    public static string Tooltip<T>(PickerFit<T> fit, T item, string description) where T : notnull
    {
        var problems = fit.Problems(item);
        var limits = fit.Limits(item);
        if (problems.Count == 0 && limits.Count == 0) return description;
        return description + "\n\n" + string.Join("\n",
            problems.Select(p => p.Colorize(ComponentColor.Error.ToColor()))
                .Concat(limits.Select(l => l.Colorize(ComponentColor.Warning.ToColor()))));
    }

    /// <summary>
    ///     The reasons as lines of text, for a picker's details: said there and not only filtered on, so what is added
    ///     with the filters off is added knowingly.
    /// </summary>
    public static void Draw<T>(UIBranch b, PickerFit<T> fit, T item) where T : notnull
    {
        foreach (var problem in fit.Problems(item))
            b.Text(problem, Box().TextColor(ComponentColor.Error.ToColor()));
        foreach (var limit in fit.Limits(item))
            b.Text(limit, Box().TextColor(ComponentColor.Warning.ToColor()));
        foreach (var limit in fit.Limits(item))
            b.Text(limit, Box().TextColor(ComponentColor.Warning.ToColor()));
        foreach (var limit in fit.Limits(item))
            b.Text(limit, Box().TextColor(ComponentColor.Warning.ToColor()));
    }
}
