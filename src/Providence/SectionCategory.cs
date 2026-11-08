namespace Providence;

public sealed record SectionCategory(string Id, string Label, int Priority = 0)
{
    public static readonly SectionCategory General = new("General", "General");
    public static readonly SectionCategory Appearance = new("Appearance", "Appearance", 10);
    public static readonly SectionCategory Links = new("Links", "Links", 100);

    public bool Equals(SectionCategory? o)
    {
        return o is not null && Id == o.Id;
    }

    public override int GetHashCode()
    {
        return Id.GetHashCode();
    }
}