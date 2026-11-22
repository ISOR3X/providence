using UnityEngine;
using Verse;
using Void;
using Void.Components;

namespace Providence.Components;

public static class TableColumns
{
    public static Void.Components.Components.TableColumn<TRow> PawnPreview<TRow>(string header, Func<TRow, Pawn?> getPawn,
        Void.Components.Components.TableColumnWidth? width = null, Void.Components.Components.TableCellAlign? align = null)
    {
        return new Void.Components.Components.TableColumn<TRow>(header, (cell, row) =>
        {
            cell.Div(b2 =>
            {
                var p = getPawn(row);
                if (p== null)
                {
                    b2.Text("-", Styles.Box().TextColor(ColoredText.SubtleGrayColor));
                    return;
                }
                    
                b2.PawnPortrait(p,
                    cameraOffset: new Vector3(0f, 0f, 0.35f),
                    zoom: p.RaceProps.Humanlike ? 2f : 1f, renderHeadgear: false,
                    style: Styles.Box().Size(24f, 24f));
            });
        }) {Align = align, Width =  width ?? Void.Components.Components.TableColumnWidth.Fixed(36f)};
    }
}