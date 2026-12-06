using Verse;
using Void;
using static Void.Styles;

namespace Providence;

/// <summary>What a pawn looks like: shape, colors, hair and tattoos.</summary>
public class PawnAppearanceTab() : TabWorker<Pawn>("appearance", "Appearance", 20)
{
    private static readonly Style CenteredStyle = Box().ItemsCenter();

    protected override void Describe(LayoutContainer b)
    {
        b.Region(b2 =>
        {
            b2.Group<PawnSection_ShapeHead>("Head", CenteredStyle);
            b2.Group<PawnSection_ShapeBody>("Body", CenteredStyle);
        }, LayoutStyles.HeadingOverSection);

        b.Group("Color", b2 =>
        {
            b2.Section<PawnSection_SkinColor>();
            b2.Section<PawnSection_HairColor>();
        }, LayoutStyles.TwoColumns);

        b.Region(b2 =>
        {
            b2.Group<PawnSection_Hair>("Hair");
            b2.Group<PawnSection_Beard>("Beard");
        }, LayoutStyles.HeadingOverSection);

        b.Region(b2 =>
        {
            b2.Group<PawnSection_TattooFace>("Tattoo, face");
            b2.Group<PawnSection_TattooBody>("Tattoo, body");
        }, LayoutStyles.HeadingOverSection);
    }
}

/// <summary>A pawn's hediffs.</summary>
public class PawnHealthTab() : TabWorker<Pawn>("health", "Health", 30)
{
    protected override void Describe(LayoutContainer b)
    {
        b.Group<PawnSection_Hediffs>("Hediffs");
    }
}

/// <summary>What a pawn wears, wields and carries.</summary>
public class PawnGearTab() : TabWorker<Pawn>("gear", "Gear", 40)
{
    protected override void Describe(LayoutContainer b)
    {
        b.Group<PawnSection_Apparel>("Apparel");
        b.Group<PawnSection_Equipment>("Equipment");
        b.Group<PawnSection_Inventory>("Inventory");
    }
}
