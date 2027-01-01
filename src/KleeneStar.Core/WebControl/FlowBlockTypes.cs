using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// The block types of the flow language that every block editor shares: the decision and the
    /// remembered value. Automation rules and import mappings offer them alike.
    /// </summary>
    public static class FlowBlockTypes
    {
        /// <summary>The block type of a decision.</summary>
        public const string If = "if";

        /// <summary>The block type of a variable.</summary>
        public const string Let = "let";

        private const string Prefix = "kleenestar.core:flow";

        /// <summary>
        /// Returns the decision with its branches "if", "else if" and "else".
        /// </summary>
        /// <param name="category">The category of the palette.</param>
        /// <returns>The type.</returns>
        public static ControlFormItemInputBlockType Decision(string category)
        {
            var type = new ControlFormItemInputBlockType(If, $"{Prefix}.if.label")
            {
                Description = $"{Prefix}.if.description",
                Category = category,
                Icon = new IconCodeBranch(),
                Summary = $"{Prefix}.if.summary"
            };
            var then = new ControlFormItemInputBlockBranch("if", $"{Prefix}.if.branch");
            var otherwise = new ControlFormItemInputBlockBranch("elseif", $"{Prefix}.elseif.branch") { Repeatable = true, Optional = true };

            then.Fields.Add(new ControlFormItemInputBlockField("condition", $"{Prefix}.condition", TypeBlockField.Condition));
            otherwise.Fields.Add(new ControlFormItemInputBlockField("condition", $"{Prefix}.condition", TypeBlockField.Condition));
            type.Branches.Add(then);
            type.Branches.Add(otherwise);
            type.Branches.Add(new ControlFormItemInputBlockBranch("else", $"{Prefix}.else.branch") { Optional = true });

            return type;
        }

        /// <summary>
        /// Returns the block that computes a value once and names it.
        /// </summary>
        /// <param name="category">The category of the palette.</param>
        /// <returns>The type.</returns>
        public static ControlFormItemInputBlockType Variable(string category)
        {
            var type = new ControlFormItemInputBlockType(Let, $"{Prefix}.let.label")
            {
                Description = $"{Prefix}.let.description",
                Category = category,
                Icon = new IconTag(),
                Summary = $"{Prefix}.let.summary"
            };

            type.Fields.Add(new ControlFormItemInputBlockField("variable", $"{Prefix}.let.variable") { Required = true });
            type.Fields.Add(new ControlFormItemInputBlockField("expression", $"{Prefix}.let.expression") { Required = true, Help = $"{Prefix}.let.expression.help" });

            return type;
        }
    }
}
