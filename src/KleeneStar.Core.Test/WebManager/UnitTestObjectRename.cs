using KleeneStar.Core.WebManager;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Covers the rename of copied objects (<see cref="ObjectRename"/>): text replaced exactly and
    /// everywhere, then prefix and suffix; a blank result keeps the original name.
    /// </summary>
    public class UnitTestObjectRename
    {
        /// <summary>
        /// Each part on its own and all of them together.
        /// </summary>
        [Theory]
        [InlineData("Sprint 5 - Task", "Sprint 5", "Sprint 6", "", "", "Sprint 6 - Task")]
        [InlineData("a-a-a", "a", "b", "", "", "b-b-b")]
        [InlineData("Task", "task", "Job", "", "", "Task")]
        [InlineData("Task", "", "", "Copy of ", "", "Copy of Task")]
        [InlineData("Task", "", "", "", " (2)", "Task (2)")]
        [InlineData("Old task", "Old ", "", "[", "]", "[task]")]
        [InlineData("Old", "Old", "", "", "", "Old")]
        [InlineData("Old", "Old", "  ", "", "", "Old")]
        public void Apply(string summary, string find, string replace, string prefix, string suffix, string expected)
        {
            Assert.Equal(expected, new ObjectRename(find, replace, prefix, suffix).Apply(summary));
        }

        /// <summary>
        /// A rename of nothing but empty parts is no rename; a replacement without a text to find
        /// changes nothing either.
        /// </summary>
        [Fact]
        public void Of_AnswersNullForNothing()
        {
            Assert.Null(ObjectRename.Of(null, null, null, null));
            Assert.Null(ObjectRename.Of("", "x", "", ""));
            Assert.NotNull(ObjectRename.Of(null, null, " ", null));
            Assert.Equal("ab", ObjectRename.Of("x", null, null, null)!.Apply("axb"));
        }
    }
}
