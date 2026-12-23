using WebExpress.WebUI.WebIcon;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Linq;
using WebExpress.WebApp.WebRestApi;

namespace KleeneStar.Core.Test.WebRestApi
{
    /// <summary>
    /// Tests the column templates the tables share.
    /// </summary>
    public class UnitTestTableTemplates
    {
        /// <summary>
        /// Verifies that every value of an enumeration is an item by its name, with the color the
        /// selection fields give it.
        /// </summary>
        [Fact]
        public void Values_KnowEveryValueAndItsColor()
        {
            var template = Assert.IsType<ValueChipTemplate>(TableTemplates.Values<IdentityState>(null, x => x.Text(), x => x.Color()));
            var items = template.Items.ToList();

            Assert.Equal(Enum.GetNames<IdentityState>(), items.Select(x => x.Id));
            Assert.Equal(["success", "warning", "danger"], items.Select(x => x.Color));
            Assert.All(items, x => Assert.False(string.IsNullOrWhiteSpace(x.Text)));
            Assert.All(items, x => Assert.StartsWith("wx-icon-light ", Assert.IsType<ValueChipTemplate.Item>(x).Symbol));
            Assert.Contains("icon", template.ToJson());
        }

        /// <summary>
        /// Verifies that every value of every enumeration of states and access modifiers of the
        /// model has an icon, so a new state is not shown without one.
        /// </summary>
        [Fact]
        public void EveryStateHasAnIcon()
        {
            // act
            var missing = typeof(IdentityState).Assembly.GetExportedTypes()
                .Where(x => x.IsEnum && x.Namespace == typeof(IdentityState).Namespace)
                .Where(x => x.Name.EndsWith("State", StringComparison.Ordinal))
                .SelectMany(x => Enum.GetNames(x).Where(y => ChoiceIcon.State(y) is null).Select(y => $"{x.Name}.{y}"));

            // validation
            Assert.Empty(missing);
            Assert.NotNull(ChoiceIcon.Of(AccessModifier.Private));
            Assert.NotNull(ChoiceIcon.Of(WorkspaceAccessModifier.Private));
            Assert.Null(ChoiceIcon.Of(FormType.Create));
        }

        /// <summary>
        /// Verifies that a value without a text shows its name in the color of the column.
        /// </summary>
        [Fact]
        public void Values_FallBackToTheName()
        {
            var template = (RestApiTableColumnTemplateChip)TableTemplates.Values<FormType>(null, _ => null);

            Assert.All(template.Items, x => Assert.Equal(x.Id, x.Text));
            Assert.All(template.Items, x => Assert.Null(x.Color));
            
            var custom = (RestApiTableColumnTemplateChip)TableTemplates.Values<FormType>(null, _ => null, _ => "#ff5733");

            Assert.All(custom.Items, x => Assert.Equal("#ff5733", x.Color));
        }

        /// <summary>
        /// Verifies that a moment read from the database travels as universal time, and that a
        /// person without an account keeps the name.
        /// </summary>
        [Fact]
        public void Contents()
        {
            Assert.Equal("2026-12-22T17:16:54Z", TableTemplates.Moment(new DateTime(2026, 12, 22, 17, 16, 54)));
            Assert.Null(TableTemplates.Moment(null));
            Assert.Equal("System", TableTemplates.Person(null, "System").Text);
            Assert.Null(TableTemplates.Person(null, "System").Image);
        }

        /// <summary>
        /// Verifies that the chip of a class carries its icon, and that a class without one or a
        /// missing class still answers a chip.
        /// </summary>
        [Fact]
        public void AClassIsAChipWithItsIcon()
        {
            var chip = TableTemplates.Class(new Class { Name = "Release", Icon = ImageIcon.FromString("/assets/release.svg") });

            Assert.Equal("Release", chip.Text);
            Assert.Equal("/assets/release.svg", chip.Image);
            Assert.Null(TableTemplates.Class(new Class { Name = "Plain" }).Image);
            Assert.Null(TableTemplates.Class(null).Text);
        }
    }
}
