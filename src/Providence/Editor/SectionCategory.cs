namespace Providence;

public sealed record SectionCategory(string Id, string Label, int Priority = 0)
{
    public static readonly SectionCategory General = new("general", "General");
    public static readonly SectionCategory Health = new("health", "Health", 30);
    public static readonly SectionCategory Gear = new("gear", "Gear", 40);
    public static readonly SectionCategory Appearance = new("appearance", "Appearance", 20);
    public static readonly SectionCategory Links = new("links", "Links", 100);
    public static readonly SectionCategory Relations = new("relations", "Relations", 90);

    public bool Equals(SectionCategory? o)
    {
        return o is not null && Id == o.Id;
    }

    public override int GetHashCode()
    {
        return Id.GetHashCode();
    }
}