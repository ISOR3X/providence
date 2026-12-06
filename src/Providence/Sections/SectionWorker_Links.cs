using Providence.Components;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Void;

namespace Providence;

public abstract class SectionWorker_Links<T, K>(string header)
    : SectionWorker<T>(header) where T : class where K : class
{
    protected abstract IEnumerable<K> GetLinks(T t);

    protected override void DrawSectionContents(UIBranch b, T t, IEditorContext ctx)
    {
        b.Div(b2 =>
        {
            foreach (var k in GetLinks(t)) b2.Hyperlink(k, _ => ctx.Navigate(k));
        }, style: Styles.Column());
    }
}