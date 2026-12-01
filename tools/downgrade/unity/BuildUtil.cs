// This port's part of BuildUtil (the kit's BuildUtil.cs has the rest). SkippedScenes came with the copy of
// Crow Country's tools and nothing here reads it: kept so the migration changes no member; it can go.
static partial class BuildUtil
{
    // The scenes that are no area: the logos, the title and the scenes before the first area.
    internal static readonly string[] SkippedScenes = { "Logos", "Title", "HuntMara" };
}
