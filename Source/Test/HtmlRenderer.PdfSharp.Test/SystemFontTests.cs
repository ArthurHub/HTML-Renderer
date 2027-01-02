using FontResolution;
using TheArtOfDev.HtmlRenderer.PdfSharp.FontResolution;

namespace HtmlRenderer.PdfSharp.Test;

[TestClass]
public sealed class SystemFontTests
{
    [TestMethod]
    public void Group_KeepsEveryFaceOfAFamily()
    {
        var (paths, families) = SystemFonts.Group(
        [
            Font("Sample Demibold", "Demibold", new FontAttributes(FontWeight.SemiBold)),
            Font("Sample Demibold Italic", "Demibold Italic", new FontAttributes(FontWeight.SemiBold, FontStyle.Italic)),
            Font("Sample Oblique", "Oblique", new FontAttributes(Style: FontStyle.Oblique)),
            Font("Sample Condensed", "Condensed", new FontAttributes(Width: FontWidth.Condensed)),
            Font("Sample Semilight", "Semilight", new FontAttributes((FontWeight)350)),
        ]);

        var faces = families["sample"].Faces
            .Select(f => (f.Description.FontNameInvariantCulture, f.Weight, f.Italic, f.Stretch))
            .ToList();

        CollectionAssert.AreEqual(
            new[]
            {
                ("Sample Demibold", 600, false, 5),
                ("Sample Demibold Italic", 600, true, 5),
                ("Sample Oblique", 400, true, 5),
                ("Sample Condensed", 400, false, 3),
                ("Sample Semilight", 350, false, 5),
            },
            faces);
        Assert.AreEqual("Sample Demibold Italic.ttf", paths["Sample Demibold Italic"]);
    }

    [TestMethod]
    public void Group_SkipsUnreadableFiles()
    {
        var unreadable = new FontMetadata
        {
            FilePath = "broken.ttf",
            Family = "broken",
            PreferredFamily = "broken",
            FullName = "broken",
            PostScriptName = "broken",
        };

        var (paths, families) = SystemFonts.Group([unreadable]);

        Assert.IsEmpty(paths);
        Assert.IsEmpty(families);
    }

    private static FontMetadata Font(string fullName, string subfamily, FontAttributes attributes) => new()
    {
        FilePath = fullName + ".ttf",
        Family = "Sample",
        Subfamily = subfamily,
        FullName = fullName,
        Attributes = attributes,
    };
}
