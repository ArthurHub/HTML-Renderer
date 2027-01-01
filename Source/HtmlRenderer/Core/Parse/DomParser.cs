// "Therefore those skilled at the unorthodox
// are infinite as heaven and earth,
// inexhaustible as the great rivers.
// When they come to an end,
// they begin again,
// like the days and months;
// they die and are reborn,
// like the four seasons."
//
// - Sun Tsu,
// "The Art of War"

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TheArtOfDev.HtmlRenderer.Adapters.Entities;
using TheArtOfDev.HtmlRenderer.Core.CssEngine;
using TheArtOfDev.HtmlRenderer.Core.Dom;
using TheArtOfDev.HtmlRenderer.Core.Entities;
using TheArtOfDev.HtmlRenderer.Core.Handlers;
using TheArtOfDev.HtmlRenderer.Core.Network;
using TheArtOfDev.HtmlRenderer.Core.Utils;

namespace TheArtOfDev.HtmlRenderer.Core.Parse
{
    /// <summary>
    /// Handle css DOM tree generation from raw html and stylesheet.
    /// </summary>
    internal sealed class DomParser
    {
        #region Fields and Consts

        /// <summary>
        /// Parser for CSS
        /// </summary>
        private readonly CssParser _cssParser;

        #endregion


        /// <summary>
        /// Init.
        /// </summary>
        public DomParser(CssParser cssParser)
        {
            ArgChecker.AssertArgNotNull(cssParser, "cssParser");

            _cssParser = cssParser;
        }

        /// <summary>
        /// Parses the html and loads everything the box tree is built from: the style sheets of the
        /// document and its <c>@font-face</c> fonts. The only step that does I/O.
        /// </summary>
        /// <param name="html">the html to parse</param>
        /// <param name="htmlContainer">the html container to use for reference resolve</param>
        /// <param name="cssData">the base css data, the document's style sheets are added to a copy</param>
        /// <returns>the parsed document, to pass to <see cref="BuildCssTree"/>, and the css data with the document's style sheets</returns>
        public async Task<(CssBox root, CssData cssData)> LoadAsync(string html, HtmlContainerInt htmlContainer, CssData cssData)
        {
            var root = ParseDocument(html, htmlContainer);
            if (root != null)
            {
                (cssData, _) = await CascadeParseStyles(root, htmlContainer, cssData, false).ConfigureAwait(false);

                await RegisterFontFaces(cssData, htmlContainer).ConfigureAwait(false);
            }
            return (root, cssData);
        }

        /// <summary>
        /// Parses the html again, for building a new box tree from already loaded css data.
        /// </summary>
        public CssBox ParseDocument(string html, HtmlContainerInt htmlContainer)
        {
            var root = HtmlParser.ParseDocument(html);
            if (root != null)
                root.HtmlContainer = htmlContainer;
            return root;
        }

        /// <summary>
        /// Builds the box tree of a parsed document by applying the css data to it. Synchronous, all
        /// resources it needs were loaded by <see cref="LoadAsync"/>. Changes the tree, so each build
        /// needs a freshly parsed document.
        /// </summary>
        /// <param name="root">the parsed document</param>
        /// <param name="htmlContainer">the html container to use for reference resolve</param>
        /// <param name="cssData">the css data from <see cref="LoadAsync"/></param>
        public void BuildCssTree(CssBox root, HtmlContainerInt htmlContainer, CssData cssData)
        {
            if (root == null)
                return;

            // The device @media queries are evaluated against: media type and colour scheme come
            // from the platform adapter, the viewport from the container's max size (which is the
            // available width/height at this point; zero means "not known yet", and geometry
            // conditions then match permissively).
            var media = MediaQueryContext.FromAdapter(
                htmlContainer.Adapter, htmlContainer.MediaType, htmlContainer.MaxSize.Width, htmlContainer.MaxSize.Height);

            CascadeApplyStyles(root, cssData, media);

            SetTextSelectionStyle(htmlContainer, cssData);

            CssCounterEngine.ResolveCounters(root);

            CorrectTextBoxes(root);

            CorrectImgBoxes(root);

            CorrectLineBreaksBlocks(root);

            CorrectInlineBoxesParent(root);

            CorrectBlockInsideInline(root);

            CorrectInlineBoxesParent(root);

            CorrectAnonymousTables(root);
        }


        #region Private methods

        /// <summary>
        /// Collects the style sheets of <c>link rel=stylesheet</c> (HTML §4.2.4) and <c>style</c> (HTML §4.2.6)
        /// elements in tree order. Runs before <see cref="HtmlContainerInt.Root"/> is set, so a <c>base</c>
        /// element doesn't affect the <c>href</c>s resolved here.
        /// </summary>
        /// <param name="box">the box to parse style data in</param>
        /// <param name="htmlContainer">the html container to use for reference resolve</param>
        /// <param name="cssData">the style data to fill with found styles</param>
        /// <param name="cssDataChanged">check if the css data has been modified by the handled html not to change the base css data</param>
        /// <returns>the (possibly cloned) css data and whether it has been cloned yet</returns>
        private async Task<(CssData cssData, bool cssDataChanged)> CascadeParseStyles(CssBox box, HtmlContainerInt htmlContainer, CssData cssData, bool cssDataChanged)
        {
            if (box.HtmlTag != null)
            {
                // <link rel=stylesheet>, HTML §4.6.8.23
                if (box.HtmlTag.Name.Equals("link", StringComparison.CurrentCultureIgnoreCase) &&
                    box.GetAttribute("rel", string.Empty).Equals("stylesheet", StringComparison.CurrentCultureIgnoreCase))
                {
                    (cssData, cssDataChanged) = CloneCssData(cssData, cssDataChanged);
                    var href = box.GetAttribute("href", string.Empty);
                    var (stylesheet, stylesheetData) = await StylesheetLoadHandler.LoadStylesheet(htmlContainer, href, box.HtmlTag.Attributes).ConfigureAwait(false);
                    if (stylesheet != null)
                        _cssParser.ParseStyleSheet(cssData, stylesheet, CommonUtils.TryGetUri(href));
                    else if (stylesheetData != null)
                        cssData.Combine(stylesheetData);
                }

                // Check for the <style> tag
                if (box.HtmlTag.Name.Equals("style", StringComparison.CurrentCultureIgnoreCase) && box.Boxes.Count > 0)
                {
                    (cssData, cssDataChanged) = CloneCssData(cssData, cssDataChanged);
                    foreach (var child in box.Boxes)
                        _cssParser.ParseStyleSheet(cssData, child.Text);
                }
            }

            foreach (var childBox in box.Boxes)
            {
                (cssData, cssDataChanged) = await CascadeParseStyles(childBox, htmlContainer, cssData, cssDataChanged).ConfigureAwait(false);
            }

            return (cssData, cssDataChanged);
        }

        /// <summary>
        /// Registers the <c>@font-face</c> rules of all stylesheets, also the ones nested in conditional
        /// group rules, before the cascade. The <c>src</c> items are tried in order until one loads
        /// (CSS Fonts 4 §4.3.2), <c>format()</c> and <c>tech()</c> aren't looked at.
        /// </summary>
        private static async Task RegisterFontFaces(CssData cssData, HtmlContainerInt htmlContainer)
        {
            var adapter = htmlContainer.Adapter;

            foreach (var stylesheet in cssData.Stylesheets)
            {
                var stylesheetBaseUri = stylesheet.BaseUri != null ? new RUri(stylesheet.BaseUri) : null;

                foreach (var rule in CssData.FlattenRules(stylesheet.Rules).OfType<IFontFaceRule>())
                {
                    var familyName = CssValueParser.GetFontFaceFamilyName(rule.Family ?? string.Empty);
                    if (string.IsNullOrWhiteSpace(familyName))
                        continue;

                    var weight = FontFaceDescriptorResolver.ResolveWeight(rule.Weight) ?? CssFontWeightResolver.Normal;
                    var isItalic = FontFaceDescriptorResolver.ResolveIsItalic(rule.Style) ?? false;
                    var stretch = FontFaceDescriptorResolver.ResolveStretch(rule.Stretch) ?? FontStretchResolver.Normal;
                    var ranges = UnicodeRangeParser.Parse(rule.Range);

                    foreach (var candidate in CssValueParser.GetFontFacePropertyValue(rule.Source ?? string.Empty))
                    {
                        bool loaded;
                        if (!string.IsNullOrEmpty(candidate.Local))
                        {
                            var localFamilyName = CssValueParser.GetFontFaceFamilyName(candidate.Local);
                            loaded = adapter.AddFontFaceFromLocalFamily(familyName, localFamilyName, weight, isItalic, stretch, ranges);
                        }
                        else if (!string.IsNullOrEmpty(candidate.Url))
                        {
                            var uri = CommonUtils.ResolveAgainstDocumentBase(htmlContainer, candidate.Url, stylesheetBaseUri);
                            loaded = uri != null && await adapter.AddFontFaceAsync(familyName, uri, weight, isItalic, stretch, ranges).ConfigureAwait(false);
                        }
                        else
                        {
                            continue;
                        }

                        if (loaded)
                            break;
                    }
                }
            }
        }


        /// <summary>
        /// Applies the cascade (CSS Cascade 5 §6.1) to every box in the tree. Declarations are applied
        /// from lowest to highest precedence, so the last write wins: UA normal, author normal, style
        /// attribute normal, author !important, style attribute !important, UA !important.
        /// </summary>
        /// <param name="box">the box to apply the style to</param>
        /// <param name="cssData">the style data for the html</param>
        private void CascadeApplyStyles(CssBox box, CssData cssData, MediaQueryContext media)
        {
            // There's no pass that resets every property to its initial value, the fields already
            // start there. Some setters (e.g. LineHeight) resolve lengths eagerly against the box's
            // current font and size, and calling them before inheritance and layout bakes in wrong values.

            // CSS 2.1 §6.2
            box.InheritStyle();

            // Declarations with var() are resolved after all phases, against the final custom properties
            var pendingVarProperties = new Dictionary<string, PendingVarDeclaration>();

            // Anonymous boxes aren't elements and match nothing. ::before/::after boxes have no HtmlTag
            // either, but receive the declarations of the rule that created them.
            var canMatchRules = box.HtmlTag != null || box.IsPseudoElement;
            var uaRules = canMatchRules ? cssData.GetUserAgentStyleRules(media, box).ToList() : new List<IStyleRule>();
            var authorRules = canMatchRules ? cssData.GetAuthorStyleRules(media, box).ToList() : new List<IStyleRule>();

            IStyleRule inlineRule = null;
            if (box.HtmlTag != null && box.HtmlTag.HasAttribute("style"))
            {
                inlineRule = _cssParser.ParseInlineStyle(box.HtmlTag.TryGetAttribute("style"));
            }

            // The snapshots used as revert targets are only taken when a phase uses revert
            var authorUsesRevert = RulesUseRevertKeyword(authorRules);
            var uaUsesRevert = RulesUseRevertKeyword(uaRules);
            var inlineUsesRevert = inlineRule != null && RulesUseRevertKeyword(new[] { inlineRule });

            // 3. UA normal
            AssignCssBlocks(box, uaRules, false, null, null, pendingVarProperties);
            var needsUaSnapshot = authorUsesRevert;
            var uaSnapshot = needsUaSnapshot ? CssUtils.SnapshotProperties(box) : null;
            var uaCustomSnapshot = needsUaSnapshot ? CssUtils.SnapshotCustomProperties(box) : null;

            // 4. Author normal
            AssignCssBlocks(box, authorRules, false, uaSnapshot, uaCustomSnapshot, pendingVarProperties);
            var needsAuthorNormalSnapshot = inlineUsesRevert || authorUsesRevert;
            var authorNormalSnapshot = needsAuthorNormalSnapshot ? CssUtils.SnapshotProperties(box) : null;
            var authorNormalCustomSnapshot = needsAuthorNormalSnapshot ? CssUtils.SnapshotCustomProperties(box) : null;

            if (box.HtmlTag != null)
            {
                TranslateAttributes(box.HtmlTag, box);
            }

            // 5. Inline normal; revert target is the author-normal-applied state
            var inlineNormalSnapshot = authorNormalSnapshot;
            var inlineNormalCustomSnapshot = authorNormalCustomSnapshot;
            if (inlineRule != null)
            {
                AssignCssBlock(box, inlineRule, false, authorNormalSnapshot, authorNormalCustomSnapshot, pendingVarProperties);
                var needsInlineNormalSnapshot = authorUsesRevert;
                inlineNormalSnapshot = needsInlineNormalSnapshot ? CssUtils.SnapshotProperties(box) : null;
                inlineNormalCustomSnapshot = needsInlineNormalSnapshot ? CssUtils.SnapshotCustomProperties(box) : null;
            }

            // 6. Author !important. Its revert target is the state after the style attribute's normal
            // declarations, not the UA snapshot.
            AssignCssBlocks(box, authorRules, true, inlineNormalSnapshot, inlineNormalCustomSnapshot, pendingVarProperties);
            var needsAuthorImportantSnapshot = inlineUsesRevert || uaUsesRevert;
            var authorImportantSnapshot = needsAuthorImportantSnapshot ? CssUtils.SnapshotProperties(box) : null;
            var authorImportantCustomSnapshot = needsAuthorImportantSnapshot ? CssUtils.SnapshotCustomProperties(box) : null;

            // 7. Inline !important
            var afterInlineImportantSnapshot = authorImportantSnapshot;
            var afterInlineImportantCustomSnapshot = authorImportantCustomSnapshot;
            if (inlineRule != null)
            {
                AssignCssBlock(box, inlineRule, true, authorImportantSnapshot, authorImportantCustomSnapshot, pendingVarProperties);
                var needsAfterInlineImportantSnapshot = uaUsesRevert;
                afterInlineImportantSnapshot = needsAfterInlineImportantSnapshot ? CssUtils.SnapshotProperties(box) : null;
                afterInlineImportantCustomSnapshot = needsAfterInlineImportantSnapshot ? CssUtils.SnapshotCustomProperties(box) : null;
            }

            // 8. UA !important
            AssignCssBlocks(box, uaRules, true, afterInlineImportantSnapshot, afterInlineImportantCustomSnapshot, pendingVarProperties);

            // 9. Resolve var() references now that every custom property's final cascaded value is known
            ResolveCustomProperties(box);
            ResolveDeferredVarProperties(box, pendingVarProperties);

            // CSS 2.1 §16.3.1, decorations are painted by the boxes that hold the text, so they're pushed down to them.
            if (box.TextDecoration != String.Empty && box.Text == null)
            {
                foreach (var childBox in box.Boxes)
                    childBox.TextDecoration = box.TextDecoration;
                box.TextDecoration = string.Empty;
            }

            foreach (var childBox in box.Boxes)
            {
                CascadeApplyStyles(childBox, cssData, media);
            }
        }

        /// <summary>
        /// Assigns the given css style rules to the given css box, applying only the declarations whose
        /// !important flag matches <paramref name="importantPass"/>. A rule with :hover in its subject
        /// goes to <see cref="HtmlContainerInt.AddHoverBox"/> instead.
        /// </summary>
        private static void AssignCssBlocks(
            CssBox box,
            IEnumerable<IStyleRule> rules,
            bool importantPass,
            IDictionary<string, string> revertTarget,
            IDictionary<string, string> customPropertyRevertTarget,
            Dictionary<string, PendingVarDeclaration> pendingVarProperties)
        {
            foreach (var rule in rules)
            {
                if (IsHoverRule(rule))
                {
                    if (!importantPass)
                    {
                        box.HtmlContainer.AddHoverBox(box, rule);
                    }
                    continue;
                }

                AssignCssBlock(box, rule, importantPass, revertTarget, customPropertyRevertTarget, pendingVarProperties);
            }
        }

        /// <summary>
        /// True if the subject of the rule's selector, the rightmost compound of a chain, has :hover.
        /// For a selector list, one alternative with :hover is enough.
        /// </summary>
        private static bool IsHoverRule(IStyleRule rule)
        {
            return SelectorHasHover(rule.Selector);
        }

        private static bool SelectorHasHover(ISelector selector)
        {
            var pseudoClass = selector as PseudoClassSelector;
            if (pseudoClass != null) return pseudoClass.Class == "hover";

            var compound = selector as CompoundSelector;
            if (compound != null) return compound.Any(SelectorHasHover);

            var complex = selector as ComplexSelector;
            if (complex != null)
            {
                var last = complex.LastOrDefault().Selector;
                return last != null && SelectorHasHover(last);
            }

            var list = selector as ListSelector;
            if (list != null) return list.Any(SelectorHasHover);

            return false;
        }

        /// <summary>
        /// Checks whether any declaration in the given rules literally uses the revert/revert-layer
        /// keyword, so the (relatively expensive) property snapshot used as their revert target only
        /// needs to be captured when it can actually be consulted.
        /// </summary>
        private static bool RulesUseRevertKeyword(IEnumerable<IStyleRule> rules)
        {
            foreach (var rule in rules)
            {
                foreach (var prop in rule.Style)
                {
                    if (prop.Value == CssConstants.Revert || prop.Value == CssConstants.RevertLayer)
                        return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Applies the declarations of the given rule whose !important flag matches
        /// <paramref name="importantPass"/>, resolving the CSS-wide keywords. Custom properties go to
        /// <see cref="AssignCustomPropertyDeclaration"/>, values with var() are deferred to
        /// <see cref="ResolveDeferredVarProperties"/>.
        /// </summary>
        private static void AssignCssBlock(
            CssBox box,
            IStyleRule stylesheetRule,
            bool importantPass,
            IDictionary<string, string> revertTarget,
            IDictionary<string, string> customPropertyRevertTarget,
            Dictionary<string, PendingVarDeclaration> pendingVarProperties)
        {
            foreach (var prop in stylesheetRule.Style)
            {
                if (prop.IsImportant != importantPass)
                    continue;

                if (PropertyFactory.IsCustomPropertyName(prop.Name))
                {
                    AssignCustomPropertyDeclaration(box, prop, customPropertyRevertTarget);
                    continue;
                }

                string value;
                // CSS 2.1 §6.2.1
                if (prop.Value == CssConstants.Inherit)
                {
                    value = box.ParentBox != null
                        ? CssUtils.GetPropertyValue(box.ParentBox, prop.Name)
                        : CssDefaults.GetInitialValue(prop.Name);
                }
                else if (prop.Value == CssConstants.Initial)
                {
                    value = CssDefaults.GetInitialValue(prop.Name);
                }
                else if (prop.Value == CssConstants.Unset)
                {
                    value = CssDefaults.InheritedProperties.Contains(prop.Name) && box.ParentBox != null
                        ? CssUtils.GetPropertyValue(box.ParentBox, prop.Name)
                        : CssDefaults.GetInitialValue(prop.Name);
                }
                else if (prop.Value == CssConstants.Revert || prop.Value == CssConstants.RevertLayer)
                {
                    // CSS Cascade 5 §7.3.4, layers aren't tracked so revert-layer reverts like revert
                    string rv;
                    value = revertTarget != null && revertTarget.TryGetValue(prop.Name, out rv)
                        ? rv
                        : CssDefaults.GetInitialValue(prop.Name);
                }
                else
                {
                    value = prop.Value;
                }

                if (value == null) continue;

                SupersedePendingVarDeclarations(pendingVarProperties, prop.Name);

                if (value.IndexOf("var(", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    pendingVarProperties[prop.Name] = new PendingVarDeclaration(value);
                }
                else if (IsStyleOnElementAllowed(box, prop.Name, value))
                {
                    CssUtils.SetPropertyValue(box, prop.Name, value);
                }
            }
        }

        /// <summary>
        /// A declaration with var() is applied after the cascade, so every later declaration that sets
        /// the same box field has to win over it, also through a shorthand or a flow-relative name.
        /// </summary>
        private static void SupersedePendingVarDeclarations(Dictionary<string, PendingVarDeclaration> pending, string name)
        {
            if (pending.Count == 0) return;

            var slots = GetPropertySlots(name);
            List<string> superseded = null;

            foreach (var entry in pending)
            {
                entry.Value.Superseded.UnionWith(slots);

                if (GetPropertySlots(entry.Key).IsSubsetOf(entry.Value.Superseded))
                {
                    if (superseded == null) superseded = new List<string>();
                    superseded.Add(entry.Key);
                }
            }

            if (superseded == null) return;

            foreach (var key in superseded)
                pending.Remove(key);
        }

        // The physical longhands a declaration sets, the box has one field per longhand
        private static HashSet<string> GetPropertySlots(string name)
        {
            var slots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            AddPropertySlots(name, slots);
            return slots;
        }

        private static void AddPropertySlots(string name, HashSet<string> slots)
        {
            var longhands = PropertyFactory.Instance.GetLonghands(name);

            if (longhands.Length == 0)
            {
                slots.Add(CssUtils.ToPhysicalPropertyName(name));
                return;
            }

            foreach (var longhand in longhands)
            {
                if (!longhand.Equals(name, StringComparison.OrdinalIgnoreCase))
                    AddPropertySlots(longhand, slots);
            }
        }

        private sealed class PendingVarDeclaration
        {
            public PendingVarDeclaration(string value)
            {
                Value = value;
            }

            public string Value { get; }

            // Longhands a later declaration set, they keep that value
            public HashSet<string> Superseded { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// CSS Variables 1 §2. Stores the value with its var() functions unresolved, they're only
        /// substituted where a regular property uses it (<see cref="ResolveDeferredVarProperties"/>),
        /// so a child inherits the unresolved value.
        /// </summary>
        private static void AssignCustomPropertyDeclaration(
            CssBox box,
            IProperty prop,
            IDictionary<string, string> customPropertyRevertTarget)
        {
            string rawValue;
            if (prop.Value == CssConstants.Inherit || prop.Value == CssConstants.Unset)
            {
                string pv;
                rawValue = box.ParentBox != null && box.ParentBox.CustomProperties != null &&
                           box.ParentBox.CustomProperties.TryGetValue(prop.Name, out pv)
                    ? pv
                    : null;
            }
            else if (prop.Value == CssConstants.Initial)
            {
                // CSS Variables 1 §2.2, the guaranteed-invalid value is stored as absence
                rawValue = null;
            }
            else if (prop.Value == CssConstants.Revert || prop.Value == CssConstants.RevertLayer)
            {
                string rv;
                rawValue = customPropertyRevertTarget != null && customPropertyRevertTarget.TryGetValue(prop.Name, out rv)
                    ? rv
                    : null;
            }
            else
            {
                rawValue = prop.Value;
            }

            if (box.CustomProperties == null)
                box.CustomProperties = new Dictionary<string, string>();

            if (rawValue != null)
                box.CustomProperties[prop.Name] = rawValue;
            else
                box.CustomProperties.Remove(prop.Name);
        }

        /// <summary>
        /// A value with its var() functions substituted, or no success when one of them made it invalid
        /// at computed-value time (CSS Variables 1 §3.1).
        /// </summary>
        private struct VarResolution
        {
            public VarResolution(bool success, string value)
            {
                Success = success;
                Value = value;
            }

            public bool Success;
            public string Value;
        }

        /// <summary>
        /// Replaces the box's custom properties with their computed values, so children inherit them
        /// with var() already substituted against this box (css-variables-1 §2). Cyclic or otherwise
        /// invalid ones become the guaranteed-invalid value, i.e. absent.
        /// </summary>
        private static void ResolveCustomProperties(CssBox box)
        {
            if (box.CustomProperties == null || !box.CustomProperties.Values.Any(v => v.IndexOf("var(", StringComparison.OrdinalIgnoreCase) >= 0))
                return;

            var resolvedCache = new Dictionary<string, string>();
            var resolving = new HashSet<string>();
            var cyclic = new HashSet<string>();
            var computed = new Dictionary<string, string>();

            foreach (var name in box.CustomProperties.Keys)
            {
                string value;
                if (TryResolveCustomProperty(box, name, resolvedCache, resolving, cyclic, out value))
                    computed[name] = value;
            }

            box.CustomProperties = computed;
        }

        /// <summary>
        /// CSS Variables 1 §3, substitutes the var() functions of the properties deferred by
        /// <see cref="AssignCssBlock"/> once the box's custom properties have their cascaded values.
        /// </summary>
        private static void ResolveDeferredVarProperties(CssBox box, Dictionary<string, PendingVarDeclaration> pendingVarProperties)
        {
            if (pendingVarProperties.Count == 0) return;

            var resolvedCache = new Dictionary<string, string>();
            var resolving = new HashSet<string>();
            var cyclic = new HashSet<string>();

            foreach (var pending in pendingVarProperties)
            {
                var name = pending.Key;
                var rawValue = pending.Value.Value;
                var result = SubstituteVarReferences(box, rawValue, resolvedCache, resolving, cyclic);
                var finalValue = result.Success ? result.Value : GetGuaranteedInvalidFallback(box, name);

                if (finalValue != null)
                    ApplyResolvedPropertyValue(box, name, finalValue, pending.Value.Superseded);
            }
        }

        /// <summary>
        /// Parses the substituted value and applies it, a shorthand is only expanded into its longhands
        /// here (CSS Variables 1 §3.2). A value that doesn't parse is dropped.
        /// </summary>
        private static void ApplyResolvedPropertyValue(CssBox box, string name, string value, HashSet<string> superseded)
        {
            var reparsed = StylesheetParser.Default.ParseDeclaration(name + ": " + value);

            var shorthand = reparsed as ShorthandProperty;
            if (shorthand != null && shorthand.HasValue)
            {
                var longhands = PropertyFactory.Instance.CreateLonghandsFor(name);
                shorthand.Export(longhands);

                foreach (var longhand in longhands)
                {
                    if (superseded.Contains(CssUtils.ToPhysicalPropertyName(longhand.Name)))
                        continue;

                    if (longhand.HasValue && IsStyleOnElementAllowed(box, longhand.Name, longhand.Value))
                        CssUtils.SetPropertyValue(box, longhand.Name, longhand.Value);
                }

                return;
            }

            if (reparsed != null && reparsed.HasValue && IsStyleOnElementAllowed(box, name, reparsed.Value))
                CssUtils.SetPropertyValue(box, name, reparsed.Value);
        }

        /// <summary>
        /// Substitutes every var() in <paramref name="value"/> as text, skipping quoted strings.
        /// </summary>
        private static VarResolution SubstituteVarReferences(CssBox box, string value, Dictionary<string, string> resolvedCache, HashSet<string> resolving, HashSet<string> cyclic)
        {
            if (value.IndexOf("var(", StringComparison.OrdinalIgnoreCase) < 0)
                return new VarResolution(true, value);

            var sb = new StringBuilder();
            var i = 0;
            while (i < value.Length)
            {
                int argsStart, callEnd;
                if (TryMatchVarCall(value, i, out argsStart, out callEnd))
                {
                    string name, fallback;
                    SplitFirstTopLevelComma(value, argsStart, callEnd - 1, out name, out fallback);

                    string found;
                    if (TryResolveCustomProperty(box, name, resolvedCache, resolving, cyclic, out found))
                    {
                        sb.Append(found);
                    }
                    else if (fallback != null)
                    {
                        var fallbackResult = SubstituteVarReferences(box, fallback, resolvedCache, resolving, cyclic);
                        if (!fallbackResult.Success) return new VarResolution(false, null);
                        sb.Append(fallbackResult.Value);
                    }
                    else
                    {
                        return new VarResolution(false, null); // guaranteed-invalid
                    }

                    i = callEnd;
                }
                else if (value[i] == '"' || value[i] == '\'')
                {
                    var quoteEnd = SkipQuotedString(value, i);
                    sb.Append(value, i, quoteEnd - i);
                    i = quoteEnd;
                }
                else
                {
                    sb.Append(value[i]);
                    i++;
                }
            }

            return new VarResolution(true, sb.ToString());
        }

        /// <summary>
        /// The value of a custom property with its own var() functions substituted, false when it's
        /// missing or invalid. <paramref name="resolving"/> detects cycles, a property in one is
        /// invalid (CSS Variables 1 §2.3) and stays in <paramref name="cyclic"/>.
        /// </summary>
        private static bool TryResolveCustomProperty(CssBox box, string name, Dictionary<string, string> resolvedCache, HashSet<string> resolving, HashSet<string> cyclic, out string value)
        {
            if (cyclic.Contains(name))
            {
                value = null;
                return false;
            }

            if (resolvedCache.TryGetValue(name, out value)) return true;

            string rawValue;
            if (box.CustomProperties == null || !box.CustomProperties.TryGetValue(name, out rawValue))
            {
                value = null;
                return false;
            }

            if (!resolving.Add(name))
            {
                cyclic.Add(name);
                value = null;
                return false;
            }

            var result = SubstituteVarReferences(box, rawValue, resolvedCache, resolving, cyclic);
            resolving.Remove(name);

            if (cyclic.Contains(name) || !result.Success)
            {
                cyclic.Add(name);
                value = null;
                return false;
            }

            value = result.Value;
            resolvedCache[name] = value;
            return true;
        }

        /// <summary>
        /// Matches a case-insensitive "var(" starting at <paramref name="start"/> and scans forward for
        /// the matching close paren. On success, <paramref name="argsStart"/> is the index of the first
        /// argument character and <paramref name="callEnd"/> is the index just past the closing paren.
        /// </summary>
        private static bool TryMatchVarCall(string value, int start, out int argsStart, out int callEnd)
        {
            argsStart = 0;
            callEnd = 0;

            if (start + 4 > value.Length) return false;
            if (string.Compare(value, start, "var(", 0, 4, StringComparison.OrdinalIgnoreCase) != 0) return false;

            var depth = 1;
            var i = start + 4;
            while (i < value.Length)
            {
                var c = value[i];
                if (c == '"' || c == '\'')
                {
                    i = SkipQuotedString(value, i);
                    continue;
                }

                if (c == '(') depth++;
                else if (c == ')')
                {
                    depth--;
                    if (depth == 0)
                    {
                        argsStart = start + 4;
                        callEnd = i + 1;
                        return true;
                    }
                }

                i++;
            }

            return false;
        }

        /// <summary>
        /// Splits var() arguments at the first top-level comma into the name and the fallback (CSS
        /// Variables 1 §3). An empty fallback is returned as none.
        /// </summary>
        private static void SplitFirstTopLevelComma(string value, int start, int end, out string name, out string fallback)
        {
            var depth = 0;
            var i = start;
            while (i < end)
            {
                var c = value[i];
                if (c == '"' || c == '\'')
                {
                    i = SkipQuotedString(value, i);
                    continue;
                }

                if (c == '(') depth++;
                else if (c == ')') depth--;
                else if (c == ',' && depth == 0)
                {
                    name = value.Substring(start, i - start).Trim();
                    var fb = value.Substring(i + 1, end - (i + 1)).Trim();
                    fallback = fb.Length > 0 ? fb : null;
                    return;
                }

                i++;
            }

            name = value.Substring(start, end - start).Trim();
            fallback = null;
        }

        /// <summary>
        /// Advances past a quoted string literal starting at <paramref name="start"/> (which must point
        /// at the opening quote), honoring backslash escapes so an escaped quote doesn't end the string
        /// early. Returns the index just past the closing quote (or the string's end, if unterminated).
        /// </summary>
        private static int SkipQuotedString(string value, int start)
        {
            var quote = value[start];
            var i = start + 1;
            while (i < value.Length)
            {
                if (value[i] == '\\' && i + 1 < value.Length)
                {
                    i += 2;
                    continue;
                }

                if (value[i] == quote)
                    return i + 1;

                i++;
            }

            return i;
        }

        /// <summary>
        /// CSS Variables 1 §3.1, a property that's invalid at computed-value time acts as unset.
        /// </summary>
        private static string GetGuaranteedInvalidFallback(CssBox box, string propName)
        {
            return CssDefaults.InheritedProperties.Contains(propName) && box.ParentBox != null
                ? CssUtils.GetPropertyValue(box.ParentBox, propName)
                : CssDefaults.GetInitialValue(propName);
        }

        /// <summary>
        /// Sets the document-wide selection colors from the color and background-color of every
        /// ::selection rule, css-pseudo-4 §3. The part of the selector before ::selection is ignored.
        /// </summary>
        /// <param name="htmlContainer"> </param>
        /// <param name="cssData">the style data</param>
        private void SetTextSelectionStyle(HtmlContainerInt htmlContainer, CssData cssData)
        {
            htmlContainer.SelectionForeColor = RColor.Empty;
            htmlContainer.SelectionBackColor = RColor.Empty;

            foreach (var stylesheet in cssData.Stylesheets)
            {
                foreach (var rule in CssData.FlattenRules(stylesheet.Rules).OfType<IStyleRule>())
                {
                    if (!SelectorIsSelectionPseudoElement(rule.Selector)) continue;

                    foreach (var prop in rule.Style)
                    {
                        if (prop.Name == "color")
                            htmlContainer.SelectionForeColor = _cssParser.ParseColor(prop.Value);
                        else if (prop.Name == "background-color")
                            htmlContainer.SelectionBackColor = _cssParser.ParseColor(prop.Value);
                    }
                }
            }
        }

        private static bool SelectorIsSelectionPseudoElement(ISelector selector)
        {
            var pseudoElement = selector as PseudoElementSelector;
            if (pseudoElement != null) return pseudoElement.Name == "selection";

            var compound = selector as CompoundSelector;
            if (compound != null) return compound.Any(SelectorIsSelectionPseudoElement);

            var complex = selector as ComplexSelector;
            if (complex != null)
            {
                var last = complex.LastOrDefault().Selector;
                return last != null && SelectorIsSelectionPseudoElement(last);
            }

            var list = selector as ListSelector;
            if (list != null) return list.Any(SelectorIsSelectionPseudoElement);

            return false;
        }

        /// <summary>
        /// Check if the given style is allowed to be set on the given css box.<br/>
        /// Keeps the display of HTML table elements, which CSS 2.1 §17.2 allows user agents to do.
        /// </summary>
        /// <param name="box">the css box to assign css to</param>
        /// <param name="key">the style key to cehck</param>
        /// <param name="value">the style value to check</param>
        /// <returns>true - style allowed, false - not allowed</returns>
        private static bool IsStyleOnElementAllowed(CssBox box, string key, string value)
        {
            // Layout has no box tree fixup for contents, the element keeps its own box
            if (key == HtmlConstants.Display && value == CssConstants.Contents)
                return false;

            if (box.HtmlTag != null && key == HtmlConstants.Display)
            {
                switch (box.HtmlTag.Name)
                {
                    case HtmlConstants.Table:
                        return value == CssConstants.Table;
                    case HtmlConstants.Tr:
                        return value == CssConstants.TableRow;
                    case HtmlConstants.Tbody:
                        return value == CssConstants.TableRowGroup;
                    case HtmlConstants.Thead:
                        return value == CssConstants.TableHeaderGroup;
                    case HtmlConstants.Tfoot:
                        return value == CssConstants.TableFooterGroup;
                    case HtmlConstants.Col:
                        return value == CssConstants.TableColumn;
                    case HtmlConstants.Colgroup:
                        return value == CssConstants.TableColumnGroup;
                    case HtmlConstants.Td:
                    case HtmlConstants.Th:
                        return value == CssConstants.TableCell;
                    case HtmlConstants.Caption:
                        return value == CssConstants.TableCaption;
                }
            }
            return true;
        }

        /// <summary>
        /// Clone css data if it has not already been cloned.<br/>
        /// Used to preserve the base css data used when changed by style inside html.
        /// </summary>
        private static (CssData cssData, bool cssDataChanged) CloneCssData(CssData cssData, bool cssDataChanged)
        {
            if (!cssDataChanged)
            {
                return (cssData.Clone(), true);
            }
            return (cssData, cssDataChanged);
        }

        /// <summary>
        /// Maps presentational attributes to CSS, HTML §15. The cascade calls this after the author
        /// rules, and the attributes are mapped on whatever element carries them.
        /// </summary>
        private void TranslateAttributes(HtmlTag tag, CssBox box)
        {
            if (tag.HasAttributes())
            {
                foreach (string att in tag.Attributes.Keys)
                {
                    string value = tag.Attributes[att];

                    switch (att)
                    {
                        case HtmlConstants.Align:
                            // The table positions itself from the attribute, as text-align it would reach the cells
                            if (tag.Name == HtmlConstants.Table)
                                break;
                            if (value == HtmlConstants.Left || value == HtmlConstants.Center || value == HtmlConstants.Right || value == HtmlConstants.Justify)
                                box.TextAlign = value.ToLower();
                            else
                                box.VerticalAlign = value.ToLower();
                            break;
                        case HtmlConstants.Background:
                            box.BackgroundImage = value.ToLower();
                            break;
                        case HtmlConstants.Bgcolor:
                            box.BackgroundColor = value.ToLower();
                            break;
                        case HtmlConstants.Border:
                            if (!string.IsNullOrEmpty(value) && value != "0")
                                box.BorderLeftStyle = box.BorderTopStyle = box.BorderRightStyle = box.BorderBottomStyle = CssConstants.Solid;
                            box.BorderLeftWidth = box.BorderTopWidth = box.BorderRightWidth = box.BorderBottomWidth = TranslateLength(value);

                            if (tag.Name == HtmlConstants.Table)
                            {
                                if (value != "0")
                                    ApplyTableBorder(box, "1px");
                            }
                            else
                            {
                                box.BorderTopStyle = box.BorderLeftStyle = box.BorderRightStyle = box.BorderBottomStyle = CssConstants.Solid;
                            }
                            break;
                        case HtmlConstants.Bordercolor:
                            box.BorderLeftColor = box.BorderTopColor = box.BorderRightColor = box.BorderBottomColor = value.ToLower();
                            break;
                        case HtmlConstants.Cellspacing:
                            box.BorderSpacing = TranslateLength(value);
                            break;
                        case HtmlConstants.Cellpadding:
                            ApplyTablePadding(box, value);
                            break;
                        case HtmlConstants.Color:
                            box.Color = value.ToLower();
                            break;
                        case HtmlConstants.Dir:
                            box.Direction = value.ToLower();
                            break;
                        case HtmlConstants.Face:
                            box.FontFamily = _cssParser.ParseFontFamily(value);
                            break;
                        case HtmlConstants.Height:
                            box.Height = TranslateLength(value);
                            break;
                        case HtmlConstants.Hspace:
                            box.MarginRight = box.MarginLeft = TranslateLength(value);
                            break;
                        case HtmlConstants.Nowrap:
                            box.WhiteSpace = CssConstants.NoWrap;
                            break;
                        case HtmlConstants.Size:
                            if (tag.Name.Equals(HtmlConstants.Hr, StringComparison.OrdinalIgnoreCase))
                                box.Height = TranslateLength(value);
                            else if (tag.Name.Equals(HtmlConstants.Font, StringComparison.OrdinalIgnoreCase))
                                box.FontSize = value;
                            break;
                        case HtmlConstants.Valign:
                            box.VerticalAlign = value.ToLower();
                            break;
                        case HtmlConstants.Vspace:
                            box.MarginTop = box.MarginBottom = TranslateLength(value);
                            break;
                        case HtmlConstants.Width:
                            box.Width = TranslateLength(value);
                            break;
                    }
                }
            }
        }

        /// <summary>
        /// Converts a dimension attribute value to a CSS length, HTML §2.3.4.4.
        /// </summary>
        private static string TranslateLength(string htmlLength)
        {
            CssLength len = new CssLength(htmlLength);

            if (len.HasError)
            {
                return string.Format(NumberFormatInfo.InvariantInfo, "{0}px", htmlLength);
            }

            return htmlLength;
        }

        /// <summary>
        /// HTML §15.3.8, the border attribute of a table also gives its cells a border.
        /// </summary>
        private static void ApplyTableBorder(CssBox table, string border)
        {
            SetForAllCells(table, cell =>
            {
                cell.BorderLeftStyle = cell.BorderTopStyle = cell.BorderRightStyle = cell.BorderBottomStyle = CssConstants.Solid;
                cell.BorderLeftWidth = cell.BorderTopWidth = cell.BorderRightWidth = cell.BorderBottomWidth = border;
            });
        }

        /// <summary>
        /// HTML §15.3.8, cellpadding is the padding of the table's cells.
        /// </summary>
        private static void ApplyTablePadding(CssBox table, string padding)
        {
            var length = TranslateLength(padding);
            SetForAllCells(table, cell => cell.PaddingLeft = cell.PaddingTop = cell.PaddingRight = cell.PaddingBottom = length);
        }

        /// <summary>
        /// Runs <paramref name="action"/> on the cells of the rows that are children of the table or
        /// of its row groups. Only td is recognized as a cell at the row level, anything else is
        /// taken as a row group.
        /// </summary>
        private static void SetForAllCells(CssBox table, ActionInt<CssBox> action)
        {
            foreach (var l1 in table.Boxes)
            {
                foreach (var l2 in l1.Boxes)
                {
                    if (l2.HtmlTag != null && l2.HtmlTag.Name == "td")
                    {
                        action(l2);
                    }
                    else
                    {
                        foreach (var l3 in l2.Boxes)
                        {
                            action(l3);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Go over all the text boxes (boxes that have some text that will be rendered) and
        /// remove all boxes that have only white-spaces but are not 'preformatted' so they do not effect
        /// the rendered html.
        /// </summary>
        /// <param name="box">the current box to correct its sub-tree</param>
        private static void CorrectTextBoxes(CssBox box)
        {
            for (int i = box.Boxes.Count - 1; i >= 0; i--)
            {
                var childBox = box.Boxes[i];

                CssContentEngine.ApplyContent(childBox);

                if (childBox.Text != null)
                {
                    // is the box has text
                    var keepBox = childBox.Text.Length > 0 && !CommonUtils.IsNonEmptyWhitespace(childBox.Text);

                    // is the box a "br" element (its Text is a forced "\n" line break, not real content)
                    keepBox = keepBox || childBox.IsBrElement;

                    // is the box is pre-formatted
                    keepBox = keepBox || childBox.WhiteSpace == CssConstants.Pre || childBox.WhiteSpace == CssConstants.PreWrap;

                    // is the box is only one in the parent
                    keepBox = keepBox || box.Boxes.Count == 1;

                    // is it a whitespace between two inline boxes
                    keepBox = keepBox || (i > 0 && i < box.Boxes.Count - 1 && box.Boxes[i - 1].IsInline && box.Boxes[i + 1].IsInline);

                    // is first/last box where is in inline box and it's next/previous box is inline
                    keepBox = keepBox || (i == 0 && box.Boxes.Count > 1 && box.Boxes[1].IsInline && box.IsInline) || (i == box.Boxes.Count - 1 && box.Boxes.Count > 1 && box.Boxes[i - 1].IsInline && box.IsInline);

                    if (keepBox)
                    {
                        // valid text box, parse it to words
                        childBox.ParseToWords();
                    }
                    else
                    {
                        // remove text box that has no
                        childBox.ParentBox.Boxes.RemoveAt(i);
                    }
                }
                else
                {
                    // recursive
                    CorrectTextBoxes(childBox);
                }
            }
        }

        /// <summary>
        /// Go over all image boxes and if its display style is set to block, put it inside another block but set the image to inline.
        /// </summary>
        /// <param name="box">the current box to correct its sub-tree</param>
        private static void CorrectImgBoxes(CssBox box)
        {
            for (int i = box.Boxes.Count - 1; i >= 0; i--)
            {
                var childBox = box.Boxes[i];
                if (childBox is CssBoxImage && childBox.Display == CssConstants.Block)
                {
                    var block = CssBox.CreateBlock(childBox.ParentBox, null, childBox);
                    childBox.ParentBox = block;
                    childBox.Display = CssConstants.Inline;
                }
                else
                {
                    // recursive
                    CorrectImgBoxes(childBox);
                }
            }
        }

        /// <summary>
        /// Correct the DOM tree recursively by turning "br" html boxes that should force a line break
        /// into a "\n" text word on the box itself, reusing the same forced-newline mechanism used for
        /// "white-space: pre/pre-line" content.
        /// </summary>
        /// <param name="box">the current box to correct its sub-tree</param>
        private static void CorrectLineBreaksBlocks(CssBox box)
        {
            foreach (var childBox in box.Boxes)
            {
                CorrectLineBreaksBlocks(childBox);
            }

            if (!box.IsBrElement) return;

            var previousSibling = DomUtils.GetPreviousSibling(box);
            if (previousSibling == null || previousSibling.IsBlock)
            {
                var nextSibling = DomUtils.GetFollowingSiblings(box, b => b.IsInline && !b.IsBrElement, true).FirstOrDefault();
                if (nextSibling == null)
                {
                    box.Text = "\n";
                    box.ParseToWords();
                }
            }
        }

        /// <summary>
        /// Correct DOM tree if there is block boxes that are inside inline blocks.<br/>
        /// Need to rearrange the tree so block box will be only the child of other block box.
        /// </summary>
        /// <param name="box">the current box to correct its sub-tree</param>
        private static void CorrectBlockInsideInline(CssBox box)
        {
            try
            {
                if (DomUtils.ContainsInlinesOnly(box) && !ContainsInlinesOnlyDeep(box))
                {
                    var tempRightBox = CorrectBlockInsideInlineImp(box);
                    while (tempRightBox != null)
                    {
                        // loop on the created temp right box for the fixed box until no more need (optimization remove recursion)
                        CssBox newTempRightBox = null;
                        if (DomUtils.ContainsInlinesOnly(tempRightBox) && !ContainsInlinesOnlyDeep(tempRightBox))
                            newTempRightBox = CorrectBlockInsideInlineImp(tempRightBox);

                        tempRightBox.ParentBox.SetAllBoxes(tempRightBox);
                        tempRightBox.ParentBox = null;
                        tempRightBox = newTempRightBox;
                    }
                }

                if (!DomUtils.ContainsInlinesOnly(box))
                {
                    foreach (var childBox in box.Boxes)
                    {
                        CorrectBlockInsideInline(childBox);
                    }
                }
            }
            catch (Exception ex)
            {
                box.HtmlContainer.ReportError(HtmlRenderErrorType.HtmlParsing, "Failed in block inside inline box correction", ex);
            }
        }

        /// <summary>
        /// Rearrange the DOM of the box to have block box with boxes before the inner block box and after.
        /// </summary>
        /// <param name="box">the box that has the problem</param>
        private static CssBox CorrectBlockInsideInlineImp(CssBox box)
        {
            if (box.Display == CssConstants.Inline)
                box.Display = CssConstants.Block;

            if (box.Boxes.Count > 1 || box.Boxes[0].Boxes.Count > 1)
            {
                var leftBlock = CssBox.CreateBlock(box);

                while (ContainsInlinesOnlyDeep(box.Boxes[0]))
                    box.Boxes[0].ParentBox = leftBlock;
                leftBlock.SetBeforeBox(box.Boxes[0]);

                var splitBox = box.Boxes[1];
                splitBox.ParentBox = null;

                CorrectBlockSplitBadBox(box, splitBox, leftBlock);

                // remove block that did not get any inner elements
                if (leftBlock.Boxes.Count < 1)
                    leftBlock.ParentBox = null;

                int minBoxes = leftBlock.ParentBox != null ? 2 : 1;
                if (box.Boxes.Count > minBoxes)
                {
                    // create temp box to handle the tail elements and then get them back so no deep hierarchy is created
                    var tempRightBox = CssBox.CreateBox(box, null, box.Boxes[minBoxes]);
                    while (box.Boxes.Count > minBoxes + 1)
                        box.Boxes[minBoxes + 1].ParentBox = tempRightBox;

                    return tempRightBox;
                }
            }
            else if (box.Boxes[0].Display == CssConstants.Inline)
            {
                box.Boxes[0].Display = CssConstants.Block;
            }

            return null;
        }

        /// <summary>
        /// Split bad box that has inline and block boxes into two parts, the left - before the block box
        /// and right - after the block box.
        /// </summary>
        /// <param name="parentBox">the parent box that has the problem</param>
        /// <param name="badBox">the box to split into different boxes</param>
        /// <param name="leftBlock">the left block box that is created for the split</param>
        private static void CorrectBlockSplitBadBox(CssBox parentBox, CssBox badBox, CssBox leftBlock)
        {
            CssBox leftbox = null;
            while (badBox.Boxes[0].IsInline && ContainsInlinesOnlyDeep(badBox.Boxes[0]))
            {
                if (leftbox == null)
                {
                    // if there is no elements in the left box there is no reason to keep it
                    leftbox = CssBox.CreateBox(leftBlock, badBox.HtmlTag);
                    leftbox.InheritStyle(badBox, true);
                }
                badBox.Boxes[0].ParentBox = leftbox;
            }

            var splitBox = badBox.Boxes[0];
            if (!ContainsInlinesOnlyDeep(splitBox))
            {
                CorrectBlockSplitBadBox(parentBox, splitBox, leftBlock);
                splitBox.ParentBox = null;
            }
            else
            {
                splitBox.ParentBox = parentBox;
            }

            if (badBox.Boxes.Count > 0)
            {
                CssBox rightBox;
                if (splitBox.ParentBox != null || parentBox.Boxes.Count < 3)
                {
                    rightBox = CssBox.CreateBox(parentBox, badBox.HtmlTag);
                    rightBox.InheritStyle(badBox, true);

                    if (parentBox.Boxes.Count > 2)
                        rightBox.SetBeforeBox(parentBox.Boxes[1]);

                    if (splitBox.ParentBox != null)
                        splitBox.SetBeforeBox(rightBox);
                }
                else
                {
                    rightBox = parentBox.Boxes[2];
                }

                rightBox.SetAllBoxes(badBox);
            }
            else if (splitBox.ParentBox != null && parentBox.Boxes.Count > 1)
            {
                splitBox.SetBeforeBox(parentBox.Boxes[1]);
                if (splitBox.HtmlTag != null && splitBox.HtmlTag.Name == "br" && (leftbox != null || leftBlock.Boxes.Count > 1))
                    splitBox.Display = CssConstants.Inline;
            }
        }

        /// <summary>
        /// Makes block boxes be among only block boxes and all inline boxes have block parent box.<br/>
        /// Inline boxes should live in a pool of Inline boxes only so they will define a single block.<br/>
        /// At the end of this process a block box will have only block siblings and inline box will have
        /// only inline siblings.
        /// </summary>
        /// <param name="box">the current box to correct its sub-tree</param>
        private static void CorrectInlineBoxesParent(CssBox box)
        {
            if (ContainsVariantBoxes(box))
            {
                for (int i = 0; i < box.Boxes.Count; i++)
                {
                    if (box.Boxes[i].IsInline)
                    {
                        var newbox = CssBox.CreateBlock(box, null, box.Boxes[i++]);
                        while (i < box.Boxes.Count && box.Boxes[i].IsInline)
                        {
                            box.Boxes[i].ParentBox = newbox;
                        }
                    }
                }
            }

            if (!DomUtils.ContainsInlinesOnly(box))
            {
                foreach (var childBox in box.Boxes)
                {
                    CorrectInlineBoxesParent(childBox);
                }
            }
        }

        /// <summary>
        /// Check if the given box contains only inline child boxes in all subtree.
        /// </summary>
        /// <param name="box">the box to check</param>
        /// <returns>true - only inline child boxes, false - otherwise</returns>
        private static bool ContainsInlinesOnlyDeep(CssBox box)
        {
            foreach (var childBox in box.Boxes)
            {
                if (!childBox.IsInline || !ContainsInlinesOnlyDeep(childBox))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Check if the given box contains inline and block child boxes.
        /// </summary>
        /// <param name="box">the box to check</param>
        /// <returns>true - has variant child boxes, false - otherwise</returns>
        private static bool ContainsVariantBoxes(CssBox box)
        {
            bool hasBlock = false;
            bool hasInline = false;
            for (int i = 0; i < box.Boxes.Count && (!hasBlock || !hasInline); i++)
            {
                var isBlock = !box.Boxes[i].IsInline;
                hasBlock = hasBlock || isBlock;
                hasInline = hasInline || !isBlock;
            }

            return hasBlock && hasInline;
        }

        /// <summary>
        /// Generates the anonymous table objects (CSS 2.1 §17.2.1), the comments refer to its rules.
        /// </summary>
        /// <param name="box">the current box to correct its sub-tree</param>
        private static void CorrectAnonymousTables(CssBox box)
        {
            // 1. Remove irrelevant boxes
            CorrectAnonymousTablesRemoveIrrelevantBoxes(box);

            foreach (var childBox in box.Boxes.ToArray())
            {
                CorrectAnonymousTablesRemoveIrrelevantBoxes(childBox);
            }

            // 2. Generate missing child wrappers
            CorrectAnonymousTablesGenerateMissingChildWrappers(box);

            foreach (var childBox in box.Boxes.ToArray())
            {
                CorrectAnonymousTablesGenerateMissingChildWrappers(childBox);
            }

            // 3. Generate missing parents
            CorrectAnonymousTablesGenerateMissingParents(box);

            foreach (var childBox in box.Boxes.ToArray())
            {
                CorrectAnonymousTablesGenerateMissingParents(childBox);
            }

            foreach (var childBox in box.Boxes.ToArray())
            {
                CorrectAnonymousTables(childBox);
            }
        }

        private static void CorrectAnonymousTablesRemoveIrrelevantBoxes(CssBox box)
        {
            // 1.1
            if (box.Display == CssConstants.TableColumn)
            {
                foreach (var childBox in box.Boxes)
                {
                    childBox.Display = CssConstants.None;
                }
            }

            // 1.2
            if (box.ParentBox != null && box.ParentBox.Display == CssConstants.TableColumnGroup && box.Display != CssConstants.TableColumn)
            {
                box.Display = CssConstants.None;
            }
        }

        private static void CorrectAnonymousTablesGenerateMissingChildWrappers(CssBox box)
        {
            // 2.1
            if (box.ParentBox != null && box.ParentBox.Display == CssConstants.Table)
            {
                if (!DomUtils.IsProperTableChild(box))
                {
                    var tableRowBox = new CssBox(box.ParentBox, null);
                    tableRowBox.Display = CssConstants.TableRow;
                    box.ParentBox = tableRowBox;
                }
            }

            // 2.2
            if (box.ParentBox != null && box.ParentBox.IsTableRowGroupBox)
            {
                if (box.Display != CssConstants.TableRow)
                {
                    var tableRowBox = new CssBox(box.ParentBox, null);
                    tableRowBox.Display = CssConstants.TableRow;
                    box.ParentBox = tableRowBox;
                }
            }

            // 2.3
            if (box.ParentBox != null && box.ParentBox.Display == CssConstants.TableRow)
            {
                if (box.Display != CssConstants.TableCell)
                {
                    var followingMatchingSiblings = DomUtils.GetFollowingSiblings(box, sibling => sibling.Display == CssConstants.TableCell, true).ToList();

                    var tableCellBox = new CssBox(box.ParentBox, null);
                    tableCellBox.Display = CssConstants.TableCell;
                    box.ParentBox = tableCellBox;

                    followingMatchingSiblings.ForEach(sib => sib.ParentBox = tableCellBox);
                }
            }
        }

        private static void CorrectAnonymousTablesGenerateMissingParents(CssBox box)
        {
            // 3.1
            if (box.Display == CssConstants.TableCell)
            {
                if (box.ParentBox == null || box.ParentBox.Display != CssConstants.TableRow)
                {
                    var followingMatchingSiblings = DomUtils.GetFollowingSiblings(box, sibling => sibling.Display == CssConstants.TableCell, true).ToList();

                    var tableRowBox = new CssBox(box.ParentBox, null);
                    tableRowBox.Display = CssConstants.TableRow;
                    box.ParentBox = tableRowBox;

                    followingMatchingSiblings.ForEach(sib => sib.ParentBox = tableRowBox);
                }
            }

            // 3.2
            if (DomUtils.IsProperTableChild(box))
            {
                var isMissingParent = box.ParentBox == null;
                var isParentNotTable = box.ParentBox == null || box.ParentBox.Display != CssConstants.Table;
                var isParentNotInlineTable = box.ParentBox == null || box.ParentBox.Display != CssConstants.InlineTable;

                var isMisparented = isMissingParent && isParentNotTable && isParentNotInlineTable;

                if (isMisparented)
                {
                    var parentDisplay = (box.ParentBox == null || box.ParentBox.IsBlock) ? CssConstants.Table : CssConstants.InlineTable;

                    var followingMatchingSiblings = DomUtils.GetFollowingSiblings(box, DomUtils.IsProperTableChild, true).ToList();

                    var tableBox = new CssBox(box.ParentBox, null);
                    tableBox.Display = parentDisplay;
                    box.ParentBox = tableBox;

                    followingMatchingSiblings.ForEach(sib => sib.ParentBox = tableBox);
                }
            }
        }

        #endregion
    }
}
