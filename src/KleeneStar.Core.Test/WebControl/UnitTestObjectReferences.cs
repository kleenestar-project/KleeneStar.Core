using KleeneStar.Core.WebControl;
using WebExpress.WebUI.WebEditor;

namespace KleeneStar.Core.Test.WebControl
{
    /// <summary>
    /// Tests that a reference to an object (<c>ks-object</c>) is told by its key where the add-on
    /// cannot be drawn (<see cref="ObjectReferences"/>).
    /// </summary>
    public class UnitTestObjectReferences
    {
        private const string Reference = """{"type":"addon","children":[],"attrs":{"name":"ks-object","data":{"key":" SD-12 "},"inline":true,"container":false}}""";

        /// <summary>
        /// Writes a document whose only paragraph stands in a list and holds the nodes between two words.
        /// </summary>
        /// <param name="nodes">The nodes.</param>
        /// <returns>The document.</returns>
        private static string Document(string nodes)
        {
            return $$$"""{"version":1,"doc":{"type":"doc","children":[{"type":"ul","children":[{"type":"li","children":[{"type":"p","children":[{"type":"text","text":"see ","marks":{}},{{{nodes}}},{"type":"text","text":" für mehr","marks":{}}]}]}]}]}}""";
        }

        /// <summary>
        /// Tests that a sentence keeps the object it names in a line of text.
        /// </summary>
        [Fact]
        public void PlainText()
        {
            Assert.Equal("see SD-12 für mehr", ProseText.ToPlainText(Document(Reference)).Trim());
        }

        /// <summary>
        /// Tests that the key leads to the object where the reader may open it, and is plain text
        /// where they may not.
        /// </summary>
        [Fact]
        public void Links()
        {
            var linked = ObjectReferences.ToLinks(Document(Reference), key => "/issue/" + key);
            var plain = ObjectReferences.ToLinks(Document(Reference), _ => null);

            Assert.True(EditorState.IsState(linked));
            Assert.Contains("href=\"/issue/SD-12\"", string.Concat(EditorState.ToNodes(linked)));
            Assert.Contains("SD-12", string.Concat(EditorState.ToNodes(plain)));
            Assert.DoesNotContain("href", plain);
            Assert.DoesNotContain(ObjectReferences.AddonName, linked + plain);
        }

        /// <summary>
        /// Tests that whatever holds no reference stays exactly as it is.
        /// </summary>
        /// <param name="value">The stored value.</param>
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("plain text naming ks-object")]
        [InlineData("{ broken ks-object")]
        public void Untouched(string value)
        {
            Assert.Equal(value, ObjectReferences.ToLinks(value, _ => "/x"));
            Assert.Equal(value, ObjectReferences.ToKeys(value));
        }

        /// <summary>
        /// Tests that a reference without a key and any other add-on are left to the framework.
        /// </summary>
        [Fact]
        public void OtherAddons()
        {
            var blank = Reference.Replace(" SD-12 ", " ");
            var other = Reference.Replace("ks-object", "ks-include");

            Assert.Contains("ks-object", ObjectReferences.ToKeys(Document(blank)));
            Assert.Equal(Document(other), ObjectReferences.ToKeys(Document(other)));
        }
    }
}
