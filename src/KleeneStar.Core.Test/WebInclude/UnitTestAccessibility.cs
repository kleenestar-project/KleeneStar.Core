using KleeneStar.Core.WebInclude;
using KleeneStar.Core.WebRestApi;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebHtml;

namespace KleeneStar.Core.Test.WebInclude
{
    /// <summary>
    /// Tests what the core contributes to an accessible interface (WCAG 2.1 AA): the shipped
    /// script and stylesheet, page titles and unambiguous labels.
    /// </summary>
    public class UnitTestAccessibility
    {
        /// <summary>
        /// Reads an embedded asset of the core.
        /// </summary>
        /// <param name="path">The end of its path, with forward slashes.</param>
        /// <returns>The text.</returns>
        private static string Asset(string path)
        {
            var assembly = typeof(IncludeAccessibility).Assembly;
            var name = Assert.Single(assembly.GetManifestResourceNames(), x => x.Replace('\\', '/').EndsWith(path, StringComparison.OrdinalIgnoreCase));

            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!, Encoding.UTF8);

            return reader.ReadToEnd();
        }

        /// <summary>
        /// Script and stylesheet reach every page: the include is public and sealed, carries no
        /// scope, and names files that are embedded.
        /// </summary>
        [Fact]
        public void IncludeNamesEmbeddedAssets()
        {
            var type = typeof(IncludeAccessibility);

            Assert.True(type.IsPublic && type.IsSealed);
            Assert.DoesNotContain(type.GetCustomAttributes(), x => x.GetType().Name.StartsWith("ScopeAttribute", StringComparison.Ordinal));
            Assert.Equal(2, type.GetCustomAttributes<AssetAttribute>().Count());
            Assert.Contains("kleenestar.core.Accessibility", Asset("js/kleenestar.core.accessibility.js"));
            Assert.Contains("wx-section-collapsed", Asset("css/kleenestar.accessibility.css"));
        }

        /// <summary>
        /// Text on a fill of the theme takes the color the theme names for it: the seasonal themes
        /// fill with pastels, on which a fixed white is not readable.
        /// </summary>
        [Fact]
        public void TextOnAThemeFillIsNeverAFixedColor()
        {
            var css = Regex.Replace(Asset("css/kleenestar.css"), @"/\*.*?\*/", "", RegexOptions.Singleline);
            var wrong = Regex.Matches(css, @"([^{};]+)\{([^{}]*)\}")
                .Where(x => Regex.IsMatch(x.Groups[2].Value, @"(?<![-\w])background(-color)?:[^;]*var\(--wx-(primary|secondary|success|info|warning|danger)[,)]")
                    && Regex.IsMatch(x.Groups[2].Value, @"(?<![-\w])color:\s*(white|#fff|#ffffff)\s*;"))
                .Select(x => x.Groups[1].Value.Trim());

            Assert.Empty(wrong);
        }

        /// <summary>
        /// The color of a state, a category or a choice colors the fill, the border and the glyph
        /// of a chip, never its text: most of these colors are not readable as text.
        /// </summary>
        [Fact]
        public void TextNeverTakesTheColorOfAState()
        {
            var css = Regex.Replace(Asset("css/kleenestar.css"), @"/\*.*?\*/", "", RegexOptions.Singleline);
            var rules = Regex.Matches(css, @"([^{};]+)\{([^{}]*)\}").Select(x => (Selector: x.Groups[1].Value.Trim(), Body: x.Groups[2].Value)).ToList();
            var wrong = rules
                .Where(x => Regex.IsMatch(x.Body, @"(?<![-\w])color:[^;]*var\(--ks-[a-z-]*(tone|color)[,)]") && !x.Selector.EndsWith("> i", StringComparison.Ordinal))
                .Select(x => x.Selector);

            Assert.Empty(wrong);

            foreach (var chip in new[] { ".ks-co-chip", ".ks-field-chip", ".ks-person-status", ".ks-transfer-state" })
            {
                var body = Assert.Single(rules, x => x.Selector == chip).Body;

                Assert.Matches(@"(?<![-\w])color:\s*var\(--wx-body-color\);", body);
                Assert.Matches(@"(?<![-\w])border:[^;]*var\(--ks-[a-z-]*(tone|color)\)", body);
            }
        }

        /// <summary>
        /// The texts the script asks for exist in both languages.
        /// </summary>
        [Fact]
        public void TextsOfTheScriptAreTranslated()
        {
            var keys = Regex.Matches(Asset("js/kleenestar.core.accessibility.js"), "\"kleenestar\\.core:([^\"]+)\"").Select(x => x.Groups[1].Value).ToList();

            Assert.NotEmpty(keys);

            foreach (var key in keys)
            {
                Assert.Contains($"\"{key}\":", Asset("js/i18n/de.js"));
                Assert.Contains($"\"{key}\":", Asset("js/i18n/en.js"));
            }
        }

        /// <summary>
        /// A form part fetched later hands out none of the ids the page or another part used, and
        /// the same ones every time it is loaded.
        /// </summary>
        [Fact]
        public void FormPartsHaveIdsOfTheirOwn()
        {
            static string[] Ids(int part)
            {
                using var scope = DeterministicId.BeginScope();

                FormPartIds.Begin(part);

                return [.. Enumerable.Range(0, 200).Select(_ => DeterministicId.Create())];
            }

            var ids = Enumerable.Range(0, 4).SelectMany(Ids).ToList();

            Assert.Equal(ids.Count, ids.Distinct().Count());
            Assert.Equal(Ids(2), Ids(2));
        }

        /// <summary>
        /// The pages above the overviews of the kinds have a title; without one the browser shows
        /// the name of the class.
        /// </summary>
        /// <param name="page">The page.</param>
        [Theory]
        [InlineData(typeof(global::KleeneStar.Core.WWW.Issues.Index))]
        [InlineData(typeof(global::KleeneStar.Core.WWW.Documents.Index))]
        [InlineData(typeof(global::KleeneStar.Core.WWW.Assets.Index))]
        [InlineData(typeof(global::KleeneStar.Core.WWW.Blogs.Index))]
        public void KindPagesHaveATitle(Type page)
        {
            Assert.NotNull(page.GetCustomAttribute<TitleAttribute>());
        }

        /// <summary>
        /// The sign-in page is not in the scope of the administration: the header's fragments
        /// belong to both that and the general scope, and a page in both shows each of them twice.
        /// </summary>
        [Fact]
        public void SignInPageShowsTheHeaderOnce()
        {
            var attributes = typeof(global::KleeneStar.Core.WWW.Session.Index).GetCustomAttributes().Select(x => x.GetType()).ToList();

            Assert.Contains(typeof(ScopeAttribute<IScopeGeneral>), attributes);
            Assert.DoesNotContain(typeof(ScopeAttribute<IScopeAdmin>), attributes);
        }
    }
}
