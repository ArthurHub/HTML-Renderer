using System;
using System.Collections.Generic;
using System.Linq;
using FontResolution;
using TheArtOfDev.HtmlRenderer.Adapters.Entities;
using TheArtOfDev.HtmlRenderer.Core.Utils;

namespace TheArtOfDev.HtmlRenderer.PdfSharp.FontResolution
{
    /// <summary>Turns the installed fonts found by the FontResolver package into families for <see cref="PdfFontResolver"/>.</summary>
    internal static class SystemFonts
    {
        public static (Dictionary<string, string> Paths, Dictionary<string, FontFamilyModel> Families) Load() => Group(FontResolver.ResolveAll());

        internal static (Dictionary<string, string> Paths, Dictionary<string, FontFamilyModel> Families) Group(IEnumerable<FontMetadata> fonts)
        {
            var fontPaths = new Dictionary<string, string>(StringComparer.Ordinal);
            var descriptions = new List<TtfFontDescription>();

            foreach (var font in fonts)
            {
                if (IsUnreadable(font))
                    continue;

                var description = ToDescription(font);
                descriptions.Add(description);

                if (!fontPaths.ContainsKey(description.FontNameInvariantCulture))
                    fontPaths.Add(description.FontNameInvariantCulture, font.FilePath);
            }

            var families = new Dictionary<string, FontFamilyModel>(StringComparer.Ordinal);
            foreach (var familyGroup in descriptions.GroupBy(d => d.FontFamilyInvariantCulture))
                families[familyGroup.Key.ToLowerInvariant()] = CreateFamily(familyGroup.Key, familyGroup);

            return (fontPaths, families);
        }

        /// <summary>
        /// The package lists a file it can't parse with its file or registry name in every name field.
        /// PDFsharp couldn't embed such a font either.
        /// </summary>
        private static bool IsUnreadable(FontMetadata font) =>
            font.Subfamily.Length == 0 && font.PreferredFamily == font.Family && font.FullName == font.Family;

        private static TtfFontDescription ToDescription(FontMetadata font)
        {
            var attributes = font.Attributes;
            var weight = (int)attributes.Weight;

            var style = weight >= 600 ? RFontStyle.Bold : RFontStyle.Regular;
            if (attributes.Style != FontStyle.Normal)
                style |= RFontStyle.Italic;

            var name = font.FullName.Length > 0 ? font.FullName : font.Family;
            return new TtfFontDescription(font.Family, name, style, weight, ToStretch(attributes.Width));
        }

        /// <summary>The package has the width in percent, the matching uses the 1 to 9 scale of <c>usWidthClass</c>.</summary>
        private static int ToStretch(FontWidth width)
        {
            switch (width)
            {
                case FontWidth.UltraCondensed: return 1;
                case FontWidth.ExtraCondensed: return 2;
                case FontWidth.Condensed: return 3;
                case FontWidth.SemiCondensed: return 4;
                case FontWidth.SemiExpanded: return 6;
                case FontWidth.Expanded: return 7;
                case FontWidth.ExtraExpanded: return 8;
                case FontWidth.UltraExpanded: return 9;
                default: return TtfFontDescription.DefaultStretch;
            }
        }

        private static FontFamilyModel CreateFamily(string fontFamilyName, IEnumerable<TtfFontDescription> descriptions)
        {
            var family = new FontFamilyModel { Name = fontFamilyName };

            foreach (var description in descriptions)
            {
                var isItalic = (description.Style & RFontStyle.Italic) != 0;
                // Keep the first face seen per (weight, italic, stretch)
                if (!family.Faces.Any(f => f.Weight == description.Weight && f.Italic == isItalic && f.Stretch == description.Stretch))
                    family.Faces.Add(new FontFaceEntry(description.Weight, isItalic, description.Stretch, null, description));
            }

            return family;
        }
    }
}
