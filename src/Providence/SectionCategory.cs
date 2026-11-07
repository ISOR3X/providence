using Verse;

namespace Providence;

public sealed record SectionCategory(string Id, string Label, int Priority = 0)
{
    public static readonly SectionCategory General = new("General", "General", 0);
    public static readonly SectionCategory Appearance = new("Appearance", "Appearance", 10);
    public static readonly SectionCategory Links = new("Links", "Links", 100);

    public bool Equals(SectionCategory? o) => o is not null && Id == o.Id;
    public override int GetHashCode() => Id.GetHashCode();
}
