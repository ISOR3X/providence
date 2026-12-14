using Verse;

namespace Providence;

/// <summary>
///     What a pawn looks like: its styling (the shape of body and head, hair, tattoos, whatever a mod adds) and
///     colors.
/// </summary>
public class PawnTab_Appearance() : TabWorker<Pawn>("appearance", "Appearance", 20)
{
    /// <summary>Next to the color pickers, for a mod that adds a color of its own (eyes, say).</summary>
    public static readonly Slot<Pawn> Colors = new("providence.pawn.appearance.colors");

    protected override void Describe(LayoutContainer b)
    {
        b.Group<PawnSection_Styling>("Styling");

        b.Group("Color", b2 =>
        {
            b2.Section<PawnSection_SkinColor>();
            b2.Section<PawnSection_HairColor>();
            b2.Slot(Colors);
        }, LayoutStyles.AutoFit(240f));

        /*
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
        */
    }
}