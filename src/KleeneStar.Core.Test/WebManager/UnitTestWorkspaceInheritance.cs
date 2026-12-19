using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Tests <see cref="WorkspaceInheritance"/>: how far a base reaches through its access
    /// modifier and the tenants, and which proposed workspaces the rules refuse.
    /// </summary>
    public class UnitTestWorkspaceInheritance
    {
        private static readonly Guid TenantA = Guid.Parse("7E000000-0000-4000-8000-00000000000A");
        private static readonly Guid TenantB = Guid.Parse("7E000000-0000-4000-8000-00000000000B");

        /// <summary>
        /// Builds a workspace with the given modifier and tenants.
        /// </summary>
        /// <param name="name">The name, which the refusals carry.</param>
        /// <param name="modifier">The access modifier.</param>
        /// <param name="tenants">The tenant ids.</param>
        /// <returns>The workspace.</returns>
        private static Workspace Make(string name, WorkspaceAccessModifier modifier, params Guid[] tenants) => new(Guid.NewGuid())
        {
            Name = name,
            Key = name,
            AccessModifier = modifier,
            Tenants = [.. tenants.Select(x => new Tenant { Id = x })]
        };

        /// <summary>
        /// Private reaches nobody; protected and internal reach a shared tenant (or, without any
        /// tenant on both sides, the installation); public reaches across tenants.
        /// </summary>
        [Theory]
        [InlineData(WorkspaceAccessModifier.Private, false, false, false)]
        [InlineData(WorkspaceAccessModifier.Protected, true, false, true)]
        [InlineData(WorkspaceAccessModifier.Internal, true, false, true)]
        [InlineData(WorkspaceAccessModifier.Public, true, true, true)]
        public void Reaches_FollowsModifierAndTenant(WorkspaceAccessModifier modifier, bool sameTenant, bool otherTenant, bool noTenants)
        {
            Assert.Equal(sameTenant, WorkspaceInheritance.Reaches(Make("base", modifier, TenantA), [TenantA, TenantB]));
            Assert.Equal(otherTenant, WorkspaceInheritance.Reaches(Make("base", modifier, TenantA), [TenantB]));
            Assert.Equal(noTenants, WorkspaceInheritance.Reaches(Make("base", modifier), []));
        }

        /// <summary>
        /// A base with a tenant does not reach a workspace without one unless it is public.
        /// </summary>
        [Fact]
        public void Reaches_TenantBaseDoesNotReachTenantlessWorkspace()
        {
            Assert.False(WorkspaceInheritance.Reaches(Make("base", WorkspaceAccessModifier.Internal, TenantA), []));
            Assert.True(WorkspaceInheritance.Reaches(Make("base", WorkspaceAccessModifier.Public, TenantA), []));
        }

        /// <summary>
        /// A sealed workspace is no base, whatever its modifier.
        /// </summary>
        [Fact]
        public void MayInherit_RefusesSealedBase()
        {
            var @base = Make("base", WorkspaceAccessModifier.Public);
            @base.Sealed = true;

            Assert.False(WorkspaceInheritance.MayInherit(@base, []));
        }

        /// <summary>
        /// A valid derived workspace passes; an abstract and sealed one is refused.
        /// </summary>
        [Fact]
        public void Check_AbstractCannotBeSealed()
        {
            var proposed = Make("child", WorkspaceAccessModifier.Internal);

            Assert.Empty(WorkspaceInheritance.Check(proposed, _ => null, []));

            proposed.Abstract = true;
            proposed.Sealed = true;

            Assert.Contains(WorkspaceInheritance.Check(proposed, _ => null, []), x => x.Key == "kleenestar.core:workspace.abstract.validation.sealed");
        }

        /// <summary>
        /// The base is refused when it is private, of another tenant without being public, or
        /// less visible than the derived workspace; an abstract internal base of the same
        /// tenant is accepted.
        /// </summary>
        [Fact]
        public void Check_JudgesTheBase()
        {
            var @base = Make("base", WorkspaceAccessModifier.Internal, TenantA);
            @base.Abstract = true;
            Workspace Resolve(Guid id) => id == @base.Id ? @base : null;

            var child = Make("child", WorkspaceAccessModifier.Internal, TenantA);
            child.InheritedId = @base.Id;
            Assert.Empty(WorkspaceInheritance.Check(child, Resolve, []));

            child.AccessModifier = WorkspaceAccessModifier.Public;
            Assert.Contains(WorkspaceInheritance.Check(child, Resolve, []), x => x.Key == "kleenestar.core:workspace.inherited.validation.broader");

            child.AccessModifier = WorkspaceAccessModifier.Private;
            child.Tenants = [new Tenant { Id = TenantB }];
            Assert.Contains(WorkspaceInheritance.Check(child, Resolve, []), x => x.Key == "kleenestar.core:workspace.inherited.validation.tenant");

            @base.AccessModifier = WorkspaceAccessModifier.Private;
            Assert.Contains(WorkspaceInheritance.Check(child, Resolve, []), x => x.Key == "kleenestar.core:workspace.inherited.validation.private");
        }

        /// <summary>
        /// A workspace cannot inherit from one that derives from it.
        /// </summary>
        [Fact]
        public void Check_RefusesCircle()
        {
            var parent = Make("parent", WorkspaceAccessModifier.Public);
            var child = Make("child", WorkspaceAccessModifier.Public);
            child.InheritedId = parent.Id;
            var all = new[] { parent, child }.ToDictionary(x => x.Id);

            var proposed = Make("parent", WorkspaceAccessModifier.Public);
            proposed.Id = parent.Id;
            proposed.InheritedId = child.Id;

            Assert.Contains(WorkspaceInheritance.Check(proposed, id => all.GetValueOrDefault(id), [child]), x => x.Key == "kleenestar.core:workspace.inherited.validation.cycle");
        }

        /// <summary>
        /// An edit of a base that its derived workspaces could no longer inherit from is
        /// refused: sealing it, or narrowing it below a derived workspace.
        /// </summary>
        [Fact]
        public void Check_ProtectsDerivedWorkspaces()
        {
            var proposed = Make("base", WorkspaceAccessModifier.Internal);
            var child = Make("child", WorkspaceAccessModifier.Internal);
            child.InheritedId = proposed.Id;

            Assert.Empty(WorkspaceInheritance.Check(proposed, _ => null, [child]));

            proposed.AccessModifier = WorkspaceAccessModifier.Protected;
            Assert.Contains(WorkspaceInheritance.Check(proposed, _ => null, [child]), x => x.Key == "kleenestar.core:workspace.derived.validation.conflict" && x.Argument == "child");

            proposed.AccessModifier = WorkspaceAccessModifier.Internal;
            proposed.Sealed = true;
            Assert.Contains(WorkspaceInheritance.Check(proposed, _ => null, [child]), x => x.Key == "kleenestar.core:workspace.derived.validation.conflict");
        }
    }
}
