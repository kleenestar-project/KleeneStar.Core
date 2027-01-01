using KleeneStar.Core.WebControl;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.WebWorkspaceTemplate
{
    /// <summary>
    /// Writes the prose a workspace is created with: the home page and the post that announces
    /// the workspace.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It is separate from <see cref="WebManager.WorkspaceTemplateManager"/> because the two
    /// answer different questions. The manager decides <i>what</i> a new workspace gets and
    /// makes sure it is not given twice; this decides what the two pages <i>say</i>, which is
    /// writing rather than bookkeeping and changes for entirely different reasons.
    /// </para>
    /// <para>
    /// The text is stored, not rendered: what a page says is the object's
    /// <see cref="Model.Entities.Object.Description"/>, and the reading views hand that to the
    /// framework's rich-text control. It is therefore translated <b>once, at creation</b>, in the
    /// language of whoever created the workspace - an author is going to rewrite the page anyway,
    /// and a page that silently changed language under an author who had edited it would be
    /// worse than one written in the wrong one. That language is the request's, not the
    /// installation's default: the person filling in the wizard is reading it in one particular
    /// language, and the page they get should be in that one.
    /// </para>
    /// <para>
    /// The illustration is drawn on request by <see cref="WWW.Api._1_.Workspaces.Banner"/>, and
    /// the page stores only its address - relative, with the workspace id and the caption. It
    /// used to be an inline <c>data:</c> SVG, which needed no route at all; since WebExpress
    /// 2026-10-29 the reading view cleans stored markup and, like the editor, keeps an image
    /// address only when it is http(s) or relative, so the banner of every page went blank.
    /// It is drawn from the product's own mark - the flat accent field with the white star of
    /// <c>Assets/img/kleenestar.svg</c>, in the workspace's own accent colour, which is the same
    /// colour its generated icon carries. It is emitted as an <c>&lt;img&gt;</c> rather than as
    /// an inline <c>&lt;svg&gt;</c> element because the pages are editable: a contenteditable
    /// surface handles an image as one atom, while inline SVG is a tree the editor would let a
    /// caret walk into (and the cleaning drops inline SVG as well).
    /// </para>
    /// </remarks>
    internal static partial class WorkspaceTemplateContent
    {
        private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

        /// <summary>
        /// Matches the <c>d</c> attribute of the star in the product's mark. The mark is a
        /// coloured square with one glyph on it; only the glyph is wanted here, because the
        /// square is redrawn in the workspace's own colour and at the banner's proportions.
        /// </summary>
        [GeneratedRegex("<path\\b[^>]*\\bd=\"([^\"]+)\"", RegexOptions.IgnoreCase)]
        private static partial Regex GlyphRegex();

        /// <summary>
        /// The suffix of the embedded mark, matched against the manifest resource names with
        /// their directory separators normalized.
        /// </summary>
        private const string MarkResourceSuffix = "img/kleenestar.svg";

        /// <summary>
        /// The path data of the star, read once on first use. Empty when the resource could not
        /// be read, in which case the banner is drawn without the glyph rather than not at all.
        /// </summary>
        private static readonly Lazy<string> Glyph = new(ReadGlyph);

        /// <summary>
        /// Builds the title of the home page.
        /// </summary>
        /// <param name="workspace">The workspace the page belongs to.</param>
        /// <param name="culture">The language the page is written in.</param>
        /// <returns>The title.</returns>
        public static string HomeSummary(Workspace workspace, CultureInfo culture)
        {
            return Translate(culture, "kleenestar.core:workspace.template.home.summary", workspace?.Name);
        }

        /// <summary>
        /// Builds the title of the opening post.
        /// </summary>
        /// <param name="workspace">The workspace the post belongs to.</param>
        /// <param name="culture">The language the post is written in.</param>
        /// <returns>The title.</returns>
        public static string OpeningPostSummary(Workspace workspace, CultureInfo culture)
        {
            return Translate(culture, "kleenestar.core:workspace.template.post.summary", workspace?.Name);
        }

        /// <summary>
        /// Builds the body of the home page: banner, workspace description, the template's lead
        /// and sections, the class list, and the generic first steps when the template declares
        /// no sections.
        /// </summary>
        /// <param name="workspace">The workspace the page belongs to.</param>
        /// <param name="classes">The classes the workspace carries.</param>
        /// <param name="culture">The language the page is written in.</param>
        /// <param name="home">What the workspace's template says on its home page, or
        /// <see langword="null"/> for the generic page.</param>
        /// <returns>The body, as rich text.</returns>
        public static string HomeBody(Workspace workspace, IReadOnlyList<Class> classes, CultureInfo culture, WorkspaceTemplateHome home = null)
        {
            var document = new ProseDocument()
                .Paragraph(Banner(workspace, Translate(culture, "kleenestar.core:workspace.template.home.banner")));

            // order: workspace description, template lead, generic lead only when both are
            // missing
            var described = !ProseText.IsEmpty(workspace?.Description);

            if (described)
            {
                document.Append(workspace.Description);
            }

            if (!string.IsNullOrWhiteSpace(home?.Lead))
            {
                document.Paragraph(Translate(culture, home.Lead));
            }
            else if (!described)
            {
                document.Paragraph(Translate(culture, "kleenestar.core:workspace.template.home.lead", workspace?.Name));
            }

            var sections = home?.Sections ?? [];

            foreach (var section in sections)
            {
                AddSection(document, section, culture);
            }

            document.Heading(Translate(culture, "kleenestar.core:workspace.template.home.classes.header"));

            if (classes is { Count: > 0 })
            {
                document.Paragraph(Translate(culture, "kleenestar.core:workspace.template.home.classes.intro", classes.Count));
                AddClasses(document, classes, culture);
            }
            else
            {
                document.Paragraph(Translate(culture, "kleenestar.core:workspace.template.home.classes.empty"));
            }

            // the generic first steps are written only when the template declares no sections
            if (sections.Count == 0)
            {
                document.Heading(Translate(culture, "kleenestar.core:workspace.template.home.next.header"));
                document.List(true, new[] { "one", "two", "three", "four" }
                    .Select(x => new[] { ProseDocument.Text(Translate(culture, "kleenestar.core:workspace.template.home.next." + x)) }));
            }

            return document
                .Paragraph(ProseDocument.Text(Translate(culture, "kleenestar.core:workspace.template.home.footer"), "italic"))
                .ToString();
        }

        /// <summary>
        /// Adds one section a template declared for its home page.
        /// </summary>
        /// <param name="document">The page.</param>
        /// <param name="section">The section; one without content adds nothing.</param>
        /// <param name="culture">The language the section is written in.</param>
        private static void AddSection(ProseDocument document, WorkspaceTemplateHomeSection section, CultureInfo culture)
        {
            if (!string.IsNullOrWhiteSpace(section?.Heading))
            {
                document.Heading(Translate(culture, section.Heading));
            }

            if (!string.IsNullOrWhiteSpace(section?.Text))
            {
                document.Paragraph(Translate(culture, section.Text));
            }

            var items = (section?.Items ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();

            if (items.Count > 0)
            {
                document.List(section.Numbered, items.Select(x => new[] { ProseDocument.Text(Translate(culture, x)) }));
            }
        }

        /// <summary>
        /// Builds the body of the opening post: what was created, out of what, and what is
        /// already set up.
        /// </summary>
        /// <param name="workspace">The workspace the post belongs to.</param>
        /// <param name="template">The template the workspace was created from. May be null.</param>
        /// <param name="classes">The classes the workspace carries.</param>
        /// <param name="culture">The language the post is written in.</param>
        /// <returns>The body, as rich text.</returns>
        public static string OpeningPostBody(Workspace workspace, IWorkspaceTemplate template, IReadOnlyList<Class> classes, CultureInfo culture)
        {
            // the template is named when there is one and left unmentioned when there is not,
            // rather than announced as "no template": a workspace set up by hand is not a
            // workspace missing something
            var templateName = template is null ? null : I18N.Translate(culture, template.Name);
            var document = new ProseDocument()
                .Paragraph(Banner(workspace, Translate(culture, "kleenestar.core:workspace.template.post.banner")))
                .Paragraph(string.IsNullOrWhiteSpace(templateName)
                    ? Translate(culture, "kleenestar.core:workspace.template.post.lead.plain", workspace?.Name)
                    : Translate(culture, "kleenestar.core:workspace.template.post.lead", workspace?.Name, templateName));

            if (classes is { Count: > 0 })
            {
                document.Paragraph(Translate(culture, "kleenestar.core:workspace.template.post.classes", classes.Count));
                AddClasses(document, classes, culture);
            }

            return document
                .Paragraph(Translate(culture, "kleenestar.core:workspace.template.post.views"))
                .Paragraph(Translate(culture, "kleenestar.core:workspace.template.post.closing"))
                .ToString();
        }

        /// <summary>
        /// Adds the classes as a list, each with what it holds.
        /// </summary>
        /// <remarks>
        /// A class description is an internationalization key when a template wrote it and free
        /// text when a person did, so it is passed through the translator: a key resolves, and
        /// anything that is not a key is answered unchanged.
        /// </remarks>
        /// <param name="document">The page.</param>
        /// <param name="classes">The classes to list.</param>
        /// <param name="culture">The language the list is written in.</param>
        private static void AddClasses(ProseDocument document, IEnumerable<Class> classes, CultureInfo culture)
        {
            document.List(false, classes.Select(x =>
            {
                // a class described in its dialog carries an editor document; the list wants
                // its words
                var description = ProseText.ToPlainText(I18N.Translate(culture, x.Description));

                return string.IsNullOrWhiteSpace(description)
                    ? new[] { ProseDocument.Text(x.Name, "bold") }
                    : [ProseDocument.Text(x.Name, "bold"), ProseDocument.Text(" — " + description)];
            }));
        }

        /// <summary>
        /// Builds the image that shows the banner of a workspace.
        /// </summary>
        /// <remarks>
        /// The address is stored as a path without the server: a page is kept for years, and an
        /// installation moves to another host name (<c>WebExpress:ExternalUri</c>) or is copied.
        /// </remarks>
        /// <param name="workspace">The workspace the banner stands for.</param>
        /// <param name="caption">The line set under the key.</param>
        /// <returns>The banner as an image.</returns>
        private static JsonNode Banner(Workspace workspace, string caption)
        {
            // without a running host there is no sitemap; the route is then the application's
            // own plus the endpoint's folder, which is what the sitemap would answer
            var address = CoreHub.ComponentHub?.SitemapManager is null
                ? (CoreHub.ApplicationContext?.Route?.ToString()?.TrimEnd('/') ?? string.Empty) + "/api/1/workspaces/banner"
                : CoreHub.GetUri<WWW.Api._1_.Workspaces.Banner>()?.ToString() ?? string.Empty;

            if (Uri.TryCreate(address, UriKind.Absolute, out var absolute))
            {
                address = absolute.AbsolutePath;
            }

            var src = address
                + "?" + WWW.Api._1_.Workspaces.Banner.WorkspaceParameter + "=" + (workspace?.Id ?? Guid.Empty)
                + "&" + WWW.Api._1_.Workspaces.Banner.CaptionParameter + "=" + Uri.EscapeDataString(caption ?? string.Empty);

            return ProseDocument.Image(src, caption);;
        }

        /// <summary>
        /// Draws the banner of a workspace: the product's star on the workspace's own accent
        /// colour, with the workspace key set beside it.
        /// </summary>
        /// <param name="workspace">The workspace the banner stands for.</param>
        /// <param name="caption">The line set under the key.</param>
        /// <returns>The banner as an SVG document.</returns>
        internal static string DrawBanner(Workspace workspace, string caption)
        {
            var accent = CoreHub.AccentColor(workspace?.Id ?? Guid.Empty);
            var glyph = Glyph.Value;
            var key = workspace?.Key ?? string.Empty;

            const string fonts = "Segoe UI, system-ui, -apple-system, Helvetica, Arial, sans-serif";

            var svg = new XElement(Svg + "svg",
                new XAttribute("viewBox", "0 0 1200 300"),
                new XAttribute("width", 1200),
                new XAttribute("height", 300),
                new XElement(Svg + "rect", new XAttribute("width", 1200), new XAttribute("height", 300), new XAttribute("fill", accent)));

            if (!string.IsNullOrEmpty(glyph))
            {
                // the same star twice: once oversized and barely there, bleeding off the right
                // edge the way the product's own headers carry it, and once at reading size as
                // the mark itself
                svg.Add(new XElement(Svg + "path",
                    new XAttribute("transform", "translate(890,-72) scale(2.6)"),
                    new XAttribute("fill", "#ffffff"),
                    new XAttribute("fill-opacity", "0.13"),
                    new XAttribute("d", glyph)));

                svg.Add(new XElement(Svg + "path",
                    new XAttribute("transform", "translate(72,86) scale(0.85)"),
                    new XAttribute("fill", "#ffffff"),
                    new XAttribute("d", glyph)));
            }

            svg.Add(new XElement(Svg + "text",
                new XAttribute("x", 248),
                new XAttribute("y", 146),
                new XAttribute("fill", "#ffffff"),
                new XAttribute("font-size", 62),
                new XAttribute("font-weight", 600),
                new XAttribute("font-family", fonts),
                key));

            svg.Add(new XElement(Svg + "text",
                new XAttribute("x", 250),
                new XAttribute("y", 196),
                new XAttribute("fill", "#ffffff"),
                new XAttribute("fill-opacity", "0.85"),
                new XAttribute("font-size", 26),
                new XAttribute("font-family", fonts),
                caption ?? string.Empty));

            return svg.ToString(SaveOptions.DisableFormatting);
        }

        /// <summary>
        /// Reads the path data of the star out of the product's embedded mark.
        /// </summary>
        /// <returns>The path data, or an empty string when the resource could not be read.</returns>
        private static string ReadGlyph()
        {
            var assembly = typeof(WorkspaceTemplateContent).Assembly;
            var resourceName = assembly.GetManifestResourceNames()
                .FirstOrDefault(name => name.Replace('\\', '/')
                    .EndsWith(MarkResourceSuffix, StringComparison.OrdinalIgnoreCase));

            if (resourceName is null)
            {
                return string.Empty;
            }

            using var stream = assembly.GetManifestResourceStream(resourceName);

            if (stream is null)
            {
                return string.Empty;
            }

            using var reader = new StreamReader(stream, Encoding.UTF8);
            var match = GlyphRegex().Match(reader.ReadToEnd());

            return match.Success ? match.Groups[1].Value : string.Empty;
        }

        /// <summary>
        /// Translates a message.
        /// </summary>
        /// <param name="culture">The language to write in. Null falls back to the installation's
        /// own, which is what a caller with no request behind it has.</param>
        /// <param name="key">The internationalization key.</param>
        /// <param name="args">The arguments of the message.</param>
        /// <returns>The translated message.</returns>
        private static string Translate(CultureInfo culture, string key, params object[] args)
        {
            if (culture is null)
            {
                return args is null || args.Length == 0 ? I18N.Translate(key) : I18N.Translate(key, args);
            }

            return args is null || args.Length == 0
                ? I18N.Translate(culture, key)
                : I18N.Translate(culture, key, args);
        }
    }
}
