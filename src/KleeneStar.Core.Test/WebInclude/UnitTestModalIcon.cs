using KleeneStar.Core.WebFragment;
using KleeneStar.Core.WebInclude;
using System.Reflection;
using System.Text;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebPage;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.Test.WebInclude
{
    /// <summary>
    /// Tests the icon a dialog shows in front of its title. A button lends the dialog its own; a
    /// row, a card or a text button has none, and then the page loaded into the dialog names it.
    /// </summary>
    public class UnitTestModalIcon
    {
        /// <summary>
        /// The icon of a page is the icon of what it does, so a dialog looks the same whichever
        /// way it was opened.
        /// </summary>
        /// <param name="action">The name of the page or of its folder.</param>
        /// <param name="icon">The icon of the action.</param>
        [Theory]
        [InlineData("Add", typeof(IconPlus))]
        [InlineData("Edit", typeof(IconPen))]
        [InlineData("Copy", typeof(IconCopy))]
        [InlineData("Delete", typeof(IconTrash))]
        public void PageShowsTheIconOfItsAction(string action, Type icon)
        {
            // the editor of a hierarchy path is a pane of the dialog that lists the paths, and a
            // page that only acts and forwards is never seen
            var pages = typeof(IncludeModalIconScript).Assembly.GetTypes()
                .Where(x => !x.IsAbstract && IsPage(x) && x.GetCustomAttribute<TitleAttribute>() is not null)
                .Where(x => x != typeof(global::KleeneStar.Core.WWW.HierarchyPaths.Edit))
                .Where(x => x.Name == action || (x.Name == "Index" && x.Namespace!.EndsWith("." + action, StringComparison.Ordinal)))
                .ToList();

            Assert.NotEmpty(pages);
            Assert.All(pages, x => Assert.True(Declares(x, icon), $"{x.FullName} does not declare {icon.Name}"));
        }

        /// <summary>
        /// Page and script agree on the names of the tags the icon travels in.
        /// </summary>
        [Fact]
        public void ScriptReadsWhatThePageWrites()
        {
            var assembly = typeof(IncludeModalIconScript).Assembly;
            var name = Assert.Single(assembly.GetManifestResourceNames(), x => x.EndsWith("kleenestar.core.modal.icon.js", StringComparison.OrdinalIgnoreCase));

            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!, Encoding.UTF8);
            var script = reader.ReadToEnd();

            Assert.Contains($"META_NAME = \"{PageIconFragmentBase.MetaName}\"", script);
            Assert.Contains($"IMAGE_META_NAME = \"{PageIconFragmentBase.ImageMetaName}\"", script);
        }

        /// <summary>
        /// Tells whether a type is a page.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns><c>true</c> when it is.</returns>
        private static bool IsPage(Type type)
        {
            return type.GetInterfaces().Any(x => x.IsGenericType && x.GetGenericTypeDefinition() == typeof(IPage<>));
        }

        /// <summary>
        /// Tells whether a page declares an icon.
        /// </summary>
        /// <param name="page">The page.</param>
        /// <param name="icon">The icon.</param>
        /// <returns><c>true</c> when it does.</returns>
        private static bool Declares(Type page, Type icon)
        {
            return page.GetCustomAttributes().Select(x => x.GetType())
                .Any(x => x.IsGenericType && x.GetGenericTypeDefinition() == typeof(WebIconAttribute<>) && x.GetGenericArguments()[0] == icon);
        }
    }
}
