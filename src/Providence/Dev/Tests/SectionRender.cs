using System.Globalization;
using System.Reflection;
using UnityEngine;
using Verse;
using Void;
using Void.Dev;
using static Providence.Tests.TestFixture;
using static Void.Styles;

namespace Providence.Tests;

/// <summary>
///     Not a test of anything: draws a section to a PNG, to look at it without playing (see
///     <c>scripts/run_tests.py --render</c>). There only when <c>-VoidRender=Label</c> asks for it.
///     <list type="bullet">
///         <item><c>-VoidRenderDir=folder</c>: where the PNG goes.</item>
///         <item><c>-VoidRenderSize=700x500</c>: the room the section is given.</item>
///         <item>
///             <c>-VoidRenderSet=_tab:Hair;_rotation:West</c>: fields of the section to set first, for what only a
///             click would change.
///         </item>
///     </list>
///     The section is drawn for the first object it is shown for: a colonist before the map, the faction and so on.
///     Nothing is hovered or clicked.
/// </summary>
internal static class SectionRender
{
    public static IEnumerable<TestCase> Cases()
    {
        var label = GameHarness.Arg("VoidRender", "");
        if (label != "") yield return new TestCase("sectionpng", label, () => Render(label), true);
    }

    private static void Render(string label)
    {
        var sections = SectionWorker.All.Where(s => s.Label.Equals(label, StringComparison.OrdinalIgnoreCase)).ToList();
        Expect(sections.Count > 0,
            $"no section is labelled '{label}'; there are: {string.Join(", ", SectionWorker.All.Select(s => s.Label).Distinct().OrderBy(l => l))}");

        var drawn = 0;
        foreach (var section in sections)
        {
            var target = SectionTests.Targets().FirstOrDefault(section.ShowFor);
            if (target == null) continue;
            foreach (var setting in GameHarness.Arg("VoidRenderSet", "")
                         .Split(';', StringSplitOptions.RemoveEmptyEntries))
                Set(section, setting);
            Draw(section, target);
            drawn++;
        }

        Expect(sections.Count == 0 || drawn > 0, $"'{label}' is not shown for any object of this game");
    }

    private static void Draw(SectionWorker section, object target)
    {
        var size = GameHarness.Arg("VoidRenderSize", "700x500").Split('x');
        var width = Math.Min(int.Parse(size[0]), Screen.width);
        var height = Math.Min(int.Parse(size[1]), Screen.height);

        // As big as the screen: a smaller one squashes the image.
        var screen = new RenderTexture(Screen.width, Screen.height, 24);
        var tree = new UITree();
        var context = new SectionTests.TestContext();
        Event.current.type = EventType.Repaint;
        // The first draws only measure.
        for (var i = 0; i < 3; i++)
        {
            tree.Build(b => section.DrawSectionContents(b, target, context), Column().Size(width, height));
            RenderTexture.active = screen;
            GL.Clear(true, true, Widgets.WindowBGFillColor);
            tree.Draw(new Rect(0, 0, width, height));
        }

        var all = new Texture2D(screen.width, screen.height, TextureFormat.RGBA32, false);
        all.ReadPixels(new Rect(0, 0, screen.width, screen.height), 0, 0);
        all.Apply();
        RenderTexture.active = null;

        // The section is in the top left corner, and a texture counts its rows from the bottom.
        var pixels = all.GetPixels(0, all.height - height, width, height);
        for (var i = 0; i < pixels.Length; i++) pixels[i].a = 1f;
        var cut = new Texture2D(width, height, TextureFormat.RGBA32, false);
        cut.SetPixels(pixels);
        cut.Apply();

        var folder = GameHarness.Arg("VoidRenderDir", Dir);
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, $"{section.GetType().Name}.png"), cut.EncodeToPNG());
    }

    /// <param name="setting">As <c>field:value</c>.</param>
    private static void Set(SectionWorker section, string setting)
    {
        var parts = setting.Split(':', 2);
        FieldInfo? field = null;
        for (var type = section.GetType(); type != null && field == null; type = type.BaseType)
            field = type.GetField(parts[0],
                BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (field == null || parts.Length != 2)
        {
            Expect(false, $"cannot set '{setting}' on {section.GetType().Name}");
            return;
        }

        var value = parts[1];
        field.SetValue(section,
            field.FieldType == typeof(Rot4) ? Rot4.FromString(value) :
            field.FieldType.IsEnum ? Enum.Parse(field.FieldType, value, true) :
            Convert.ChangeType(value, field.FieldType, CultureInfo.InvariantCulture));
    }
}