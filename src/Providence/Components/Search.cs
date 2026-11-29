using Verse;
using Void;
using Void.Components;
using Void.Native;

namespace Providence.Components;

public static class ComponentSearch
{
    public static UINode Search(this UIBranch b, string value, Action<string> onChange, bool autoFocus = false)
    {
        return b.Div(b2 =>
        {
            b2.Icon(TexButton.Search);
            b2.Input(value, onChange, placeholder: "Search", size: ComponentSize.Small, autoFocus: autoFocus).Flex1();
            if (value.Length > 0)
                b2.Button("×", onClick: _ => { onChange(""); },
                    size: ComponentSize.Small, variant: ComponentVariant.Ghost).PadX(6f);
        }).Row(4f).MinWidth(160f).MaxWidth(180f).Flex1();
    }
}