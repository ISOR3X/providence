using System.Xml;
using System.Xml.Linq;
using UnityEngine;
using Verse;
using Object = UnityEngine.Object;

namespace Providence;

/// <summary>One preset file in the list: what it says about its pawn, and its thumbnail.</summary>
public sealed class PresetEntry(string path, PawnSummary summary, DateTime saved)
{
    public string Path { get; } = path;
    public PawnSummary Summary { get; } = summary;
    public DateTime Saved { get; } = saved;

    /// <summary>Null when the preset has no thumbnail. Owned by the entry: see <see cref="Release" />.</summary>
    public Texture2D? Portrait { get; } = PresetPortrait.Load(path);

    public string Name => Summary.Name ?? System.IO.Path.GetFileNameWithoutExtension(Path);

    public void Release()
    {
        if (Portrait != null) Object.Destroy(Portrait);
    }
}

/// <summary>The presets on disk, read for a list without loading any pawn.</summary>
public static class PresetLibrary
{
    /// <summary>Newest first. Files that cannot be read are logged and left out.</summary>
    public static List<PresetEntry> List(string? folder = null)
    {
        var entries = new List<PresetEntry>();
        foreach (var path in PersistenceUtility.GetPresetFiles(folder))
            try
            {
                entries.Add(new PresetEntry(path, ReadSummary(path), File.GetLastWriteTime(path)));
            }
            catch (Exception e)
            {
                Log.Warning($"[Providence] Skipping unreadable preset {path}: {e.Message}");
            }

        entries.Sort((a, b) => b.Saved.CompareTo(a.Saved));
        return entries;
    }

    public static void Delete(PresetEntry entry)
    {
        File.Delete(entry.Path);
        var portrait = PresetPortrait.PathFor(entry.Path);
        if (File.Exists(portrait)) File.Delete(portrait);
    }

    /// <summary>Reads just the summary node, which is written first, and stops there.</summary>
    private static PawnSummary ReadSummary(string path)
    {
        using var reader = XmlReader.Create(path);
        reader.MoveToContent();
        if (!reader.ReadToDescendant("summary")) return new PawnSummary();

        var node = (XElement)XNode.ReadFrom(reader);
        return new PawnSummary
        {
            Name = (string?)node.Element("name"),
            Age = (int?)node.Element("age") ?? 0,
            Kind = (string?)node.Element("kind"),
            Xenotype = (string?)node.Element("xenotype"),
            Faction = (string?)node.Element("faction")
        };
    }
}