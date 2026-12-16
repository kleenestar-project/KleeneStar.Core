using WebExpress.WebApp.WebControl;

namespace KleeneStar.Core.Test.WebFragment
{
    /// <summary>
    /// Guards the data-service wiring required for copy forms to load the
    /// source record before a new copy is submitted.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestCopyFormFragments
    {
        /// <summary>
        /// Verifies that every copy fragment declares a form data service and
        /// resolves the identifier of the record being copied.
        /// </summary>
        [Fact]
        public void CopyFragments_HaveDataServiceAndItemId()
        {
            CoreHubFixture.Initialize(nameof(CopyFragments_HaveDataServiceAndItemId));

            var copyTypes = typeof(CoreHub).Assembly
                .GetTypes()
                .Where(x => !x.IsAbstract)
                .Where(x => typeof(ControlDataFormClone).IsAssignableFrom(x))
                .Where(x => x.Name.EndsWith("CopyFormFragment", StringComparison.Ordinal))
                .OrderBy(x => x.FullName)
                .ToArray();

            Assert.NotEmpty(copyTypes);

            foreach (var copyType in copyTypes)
            {
                var fragment = Assert.IsAssignableFrom<ControlDataFormClone>
                (
                    Activator.CreateInstance(copyType, new object[] { null })
                );

                Assert.True
                (
                    fragment.ServiceFactory is not null,
                    $"{copyType.FullName} does not declare a data service."
                );
                Assert.True
                (
                    fragment.ItemId is not null,
                    $"{copyType.FullName} does not resolve the source item id."
                );
            }
        }
    }
}
