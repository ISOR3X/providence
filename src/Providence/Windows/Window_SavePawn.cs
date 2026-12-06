using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>Asks what to call a pawn's preset, then saves it. Saving over an existing name says so first.</summary>
public sealed class Window_SavePawn(Pawn pawn, Window owner) : OwnedWindow(owner)
{
    private string _name = UniqueName(pawn);

    public override Vector2 InitialSize => new(420f, 150f);
    protected override string Title => "Save pawn";

    private static string UniqueName(Pawn pawn)
    {
        var baseName = pawn.LabelShort;
        var name = baseName;
        for (var i = 2; Exists(name); i++) name = $"{baseName} {i}";
        return name;
    }

    private static string PathFor(string name)
    {
        return Path.Combine(PersistenceUtility.PresetFolder, GenFile.SanitizedFileName(name) + ".xml");
    }

    private static bool Exists(string name)
    {
        return File.Exists(PathFor(name));
    }

    public override void DoWindowContents(UIBranch b)
    {
        var overwrites = Exists(_name);
        var empty = _name.Trim().Length == 0;

        b.Div(b2 =>
        {
            b2.Input(_name, v => _name = v, placeholder: "Name", autoFocus: true, style: Box().WFull());
            b2.Text(
                (overwrites ? "A preset with this name exists and will be replaced." : "").Colorize(ColoredText
                    .ThreatColor),
                Box().NoWrap());

            b2.Div(b3 =>
            {
                b3.Button("Cancel", onClick: _ => Close(), style: Box().PX(GenUI.Gap).ML(Dimension.Auto()));
                b3.Button(overwrites ? "Replace" : "Save", disabled: empty, onClick: _ => Save(),
                    style: Box().PX(GenUI.Gap).W(96f));
            }, style: Row(GenUI.GapTiny).WFull());
        }, style: Column(GenUI.GapTiny).Flex1().MinH(0f).P(GenUI.GapTiny));
    }

    private void Save()
    {
        var path = PersistenceUtility.SavePawn(pawn, _name.Trim());
        Messages.Message(path != null ? $"Saved {pawn.LabelShort} as {_name.Trim()}." : "Saving failed, see the log.",
            path != null ? MessageTypeDefOf.TaskCompletion : MessageTypeDefOf.RejectInput, false);
        Close();
    }
}