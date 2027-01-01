using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// The template of a column whose cells carry one of a few known values, each drawn as a
    /// chip with its text, its color and its icon.
    /// </summary>
    public sealed class ValueChipTemplate : RestApiTableColumnTemplateChip
    {
        /// <summary>
        /// A value of the column with the icon that stands before its text.
        /// </summary>
        public sealed class Item : RestApiTableColumnTemplateItem
        {
            /// <summary>
            /// Returns or sets the CSS class of the icon, or null for the plain dot.
            /// </summary>
            public string Symbol { get; set; }
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="items">The values of the column.</param>
        public ValueChipTemplate(IEnumerable<Item> items)
            : base("secondary")
        {
            Items = [.. items];
        }

        /// <summary>
        /// Returns the options the client draws the chips from.
        /// </summary>
        /// <returns>The options.</returns>
        protected override IDictionary<string, object> CreateOptions()
        {
            var options = base.CreateOptions();

            options["items"] = ToEmbeddedJson(Items.Select(x => new
            {
                id = x.Id,
                label = x.Text,
                color = x.Color,
                icon = (x as Item)?.Symbol
            }));

            return options;
        }
    }
}
