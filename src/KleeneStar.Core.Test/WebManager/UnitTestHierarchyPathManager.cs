using KleeneStar.Core.Test.WebHierarchy;
using KleeneStar.Model.Entities;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Tests <see cref="KleeneStar.Core.WebManager.HierarchyPathManager"/>: the storage of the
    /// hierarchy paths users define and which of them a given identity is offered in a view.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestHierarchyPathManager
    {
        private static readonly Guid OwnerId = Guid.Parse("5C1D2E3F-4A5B-4C6D-8E7F-901A2B3C4D5E");
        private static readonly Guid OtherId = Guid.Parse("6D2E3F4A-5B6C-4D7E-9F80-A12B3C4D5E6F");

        /// <summary>
        /// A personal path is offered to its owner only.
        /// </summary>
        [Fact]
        public void GetVisible_PersonalPath_IsOfferedToItsOwnerOnly()
        {
            UnitTestHierarchyPathSupport.Seed(nameof(GetVisible_PersonalPath_IsOfferedToItsOwnerOnly));

            CoreHub.HierarchyPathManager.Add(UnitTestHierarchyPathSupport.New("Mine", "issues", "WS", OwnerId));

            Assert.Single(CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths("issues", "WS", OwnerId));
            Assert.Empty(CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths("issues", "WS", OtherId));
        }

        /// <summary>
        /// A path shared with the signed-in users reaches every account, but not nobody signed in.
        /// </summary>
        [Fact]
        public void GetVisible_SharedWithSignedInUsers_IsOfferedToEveryAccount()
        {
            UnitTestHierarchyPathSupport.Seed(nameof(GetVisible_SharedWithSignedInUsers_IsOfferedToEveryAccount));

            CoreHub.HierarchyPathManager.Add(UnitTestHierarchyPathSupport.New("Ours", "issues", "WS", OwnerId, Group.AuthenticatedId));
            CoreHub.HierarchyPathManager.Add(UnitTestHierarchyPathSupport.New("Mine", "issues", "WS", OwnerId));

            Assert.Single(CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths("issues", "WS", OtherId));
            Assert.Single(CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths("issues", "WS", UnitTestHierarchyPathSupport.ThirdId));
            Assert.Empty(CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths("issues", "WS", Guid.Empty));
            Assert.Equal(2, CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths("issues", "WS", OwnerId).Count());
        }

        /// <summary>
        /// A path shared with a group reaches its members only.
        /// </summary>
        [Fact]
        public void GetVisible_SharedWithGroup_IsOfferedToItsMembers()
        {
            UnitTestHierarchyPathSupport.Seed(nameof(GetVisible_SharedWithGroup_IsOfferedToItsMembers));

            CoreHub.HierarchyPathManager.Add(UnitTestHierarchyPathSupport.New("Team", "issues", "WS", OwnerId, UnitTestHierarchyPathSupport.TeamId));

            Assert.Single(CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths("issues", "WS", OtherId));
            Assert.Empty(CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths("issues", "WS", UnitTestHierarchyPathSupport.ThirdId));
        }

        /// <summary>
        /// A path shared with an account reaches that account only.
        /// </summary>
        [Fact]
        public void GetVisible_SharedWithAccount_IsOfferedToThatAccount()
        {
            UnitTestHierarchyPathSupport.Seed(nameof(GetVisible_SharedWithAccount_IsOfferedToThatAccount));

            CoreHub.HierarchyPathManager.Add(UnitTestHierarchyPathSupport.New("Yours", "issues", "WS", OwnerId, UnitTestHierarchyPathSupport.ThirdId));

            Assert.Single(CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths("issues", "WS", UnitTestHierarchyPathSupport.ThirdId));
            Assert.Empty(CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths("issues", "WS", OtherId));
        }

        /// <summary>
        /// A path stays in the view and context it was defined in.
        /// </summary>
        [Fact]
        public void GetVisible_IsScopedToViewAndContext()
        {
            UnitTestHierarchyPathSupport.Seed(nameof(GetVisible_IsScopedToViewAndContext));

            CoreHub.HierarchyPathManager.Add(UnitTestHierarchyPathSupport.New("Here", "issues", "WS1", OwnerId));

            Assert.Single(CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths("issues", "WS1", OwnerId));
            Assert.Empty(CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths("issues", "WS2", OwnerId));
            Assert.Empty(CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths("assets", "WS1", OwnerId));
        }

        /// <summary>
        /// A changed path keeps its id; a removed one is gone.
        /// </summary>
        [Fact]
        public void Update_And_Remove()
        {
            UnitTestHierarchyPathSupport.Seed(nameof(Update_And_Remove));

            var path = UnitTestHierarchyPathSupport.New("Mine", "issues", "WS", OwnerId);
            CoreHub.HierarchyPathManager.Add(path);

            path.Name = "Renamed";
            CoreHub.HierarchyPathManager.Update(path);

            Assert.Equal("Renamed", CoreHub.HierarchyPathManager.GetHierarchyPath(path.Id).Name);

            CoreHub.HierarchyPathManager.Remove(path.Id);

            Assert.Null(CoreHub.HierarchyPathManager.GetHierarchyPath(path.Id));
            Assert.Empty(CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths("issues", "WS", OwnerId));
        }

        /// <summary>
        /// The option id of a stored path parses back to the path.
        /// </summary>
        /// <summary>
        /// A new path is listed after those its owner keeps for the view; a move swaps it with
        /// its neighbour among the owner's paths of the same view and context, an end refuses.
        /// </summary>
        [Fact]
        public void Move_SwapsWithTheNeighbourOfTheOwner()
        {
            UnitTestHierarchyPathSupport.Seed(nameof(Move_SwapsWithTheNeighbourOfTheOwner));

            var c = UnitTestHierarchyPathSupport.New("C", "issues", "WS", OwnerId);
            var a = UnitTestHierarchyPathSupport.New("A", "issues", "WS", OwnerId);
            var b = UnitTestHierarchyPathSupport.New("B", "issues", "WS", OwnerId);
            CoreHub.HierarchyPathManager.Add(c);
            CoreHub.HierarchyPathManager.Add(a);
            CoreHub.HierarchyPathManager.Add(b);
            CoreHub.HierarchyPathManager.Add(UnitTestHierarchyPathSupport.New("Elsewhere", "issues", "OTHER", OwnerId));

            string Order() => string.Join(",", CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths("issues", "WS", OwnerId).Select(x => x.Name));

            Assert.Equal("C,A,B", Order());

            Assert.True(CoreHub.HierarchyPathManager.Move(b.Id, true));
            Assert.Equal("C,B,A", Order());

            Assert.True(CoreHub.HierarchyPathManager.Move(c.Id, false));
            Assert.Equal("B,C,A", Order());

            Assert.False(CoreHub.HierarchyPathManager.Move(b.Id, true));
            Assert.False(CoreHub.HierarchyPathManager.Move(a.Id, false));
            Assert.False(CoreHub.HierarchyPathManager.Move(Guid.NewGuid(), true));
            Assert.Equal("B,C,A", Order());
        }

        [Fact]
        public void OptionId_RoundTrips()
        {
            var path = UnitTestHierarchyPathSupport.New("Mine", "issues", "WS", OwnerId);

            Assert.Equal(path.Id, global::KleeneStar.Model.Entities.HierarchyPath.ParseOptionId(path.OptionId));
        }
    }
}
