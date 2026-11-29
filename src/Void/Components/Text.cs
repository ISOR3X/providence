using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;

namespace Void.Components;

public static partial class Components
{
    extension(UIBranch branch)
    {
        public UINode Text(string text, Style? style = null, string? id = null, [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);

            return branch.Div(context: new LeafContext { text = text }, style: style, id: key).Show(text);
        }
    }
}