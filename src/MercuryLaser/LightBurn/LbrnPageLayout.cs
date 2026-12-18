using System.Xml.Linq;

namespace MercuryLaser.LightBurn;

/// <summary>
/// Where each page of a LightBurn file is, as LightBurn 2.2.02 saves them (seen in real two-
/// and three-page files): the first page's name is the root's Page0Name attribute and its
/// shapes sit at the top level; every further page is a top-level group with SubType="Page",
/// its name in Name and its shapes in its children. See docs/lightburn-file-format.md.
/// </summary>
/// <param name="Names">Every page's name, in order. Empty for files from before pages existed.</param>
/// <param name="Groups">The group holding each page after the first, in order.</param>
/// <param name="Saved">The page showing when the file was saved (CurrentPage), counting from 0.</param>
/// <param name="ShapesKnown">False when pages were found in a way no real file has shown, so their shapes cannot be told apart.</param>
internal sealed record LbrnPageLayout(IReadOnlyList<string> Names, IReadOnlyList<XElement> Groups, int Saved, bool ShapesKnown)
{
    /// <summary>The number of pages: at least one, even when the file lists none.</summary>
    public int Count => Math.Max(1, Names.Count);

    public static LbrnPageLayout Of(XElement root)
    {
        List<string> names = [];
        while (root.Attribute($"Page{names.Count}Name") is XAttribute listed) names.Add(listed.Value);
        int listedOnRoot = names.Count;

        List<XElement> groups = root.Descendants("Shape").Where(IsPage).ToList();
        foreach (XElement page in groups)
            names.Add(page.Attribute("Name")?.Value is { Length: > 0 } given ? given : $"page {names.Count + 1}");
        int found = names.Count;

        // A net under a layout not seen yet: the page being looked at cannot be past the last page.
        int.TryParse(root.Attribute("CurrentPage")?.Value, out int current);
        if (current > 0)
        {
            while (names.Count <= current) names.Add($"page {names.Count + 1}");
        }

        // The layout seen in real files: Page0Name alone on the root, then one top-level group per further page.
        // Anything else (Page1Name, page groups with no Page0Name, nested page groups, pages only CurrentPage
        // points at) leaves it unknown which shapes are on which page.
        bool known = (names.Count <= 1 && groups.Count == 0)
                     || (listedOnRoot == 1 && found == names.Count && groups.All(g => g.Parent == root));
        int saved = Math.Clamp(current, 0, Math.Max(0, names.Count - 1));
        return new LbrnPageLayout(names, groups, saved, known);
    }

    public static bool IsPage(XElement shape) =>
        shape.Attribute("Type")?.Value == "Group" && shape.Attribute("SubType")?.Value == "Page";
}
