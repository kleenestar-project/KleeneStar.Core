using KleeneStar.Core.WebPermission;
using KleeneStar.Model.Entities;

namespace KleeneStar.Core.Test.WebPermission
{
    /// <summary>
    /// Verifies whom a share - and a grant, which reaches an account by the same ids - names:
    /// accounts, groups and organizations.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestShareRecipients
    {
        private readonly Guid _tenantId = Guid.NewGuid();
        private readonly Identity _direct = Account("Direct");
        private readonly Identity _customer = Account("Customer");
        private readonly Identity _member = Account("Member");
        private readonly Identity _former = Account("Former", IdentityState.Disabled);
        private readonly Identity _disabled = Account("Disabled group member");
        private readonly Organization _parent = new() { Name = "Holding" };
        private readonly Organization _child = new() { Name = "Subsidiary" };
        private readonly Organization _other = new() { Name = "Other" };

        /// <summary>
        /// Seeds a parent organization with a member of its own, and a sub-organization of a
        /// tenant, a group and a disabled group.
        /// </summary>
        public UnitTestShareRecipients()
        {
            var name = nameof(UnitTestShareRecipients) + Guid.NewGuid();

            CoreHubFixture.Initialize(name);

            using var db = CoreHubFixture.CreateDbContext(name);
            var group = new Group { Id = Guid.NewGuid(), Name = "Team", State = GroupState.Active };
            var closed = new Group { Id = Guid.NewGuid(), Name = "Closed", State = GroupState.Disabled };

            _customer.TenantId = _tenantId;
            _parent.IdentityIds = [_direct.Id, _former.Id];
            _child.ParentId = _parent.Id;
            _child.TenantIds = [_tenantId];
            _child.GroupIds = [group.Id, closed.Id];

            db.Tenants.Add(new Tenant { Id = _tenantId, Name = "Customer" });
            db.Groups.AddRange(group, closed);
            db.Identities.AddRange(_direct, _customer, _member, _former, _disabled);
            db.Set<IdentityGroupMembership>().Add(new IdentityGroupMembership { Identity = _member, Group = group });
            db.Set<IdentityGroupMembership>().Add(new IdentityGroupMembership { Identity = _disabled, Group = closed });
            db.Organizations.AddRange(_parent, _child, _other);
            db.SaveChanges();
        }

        /// <summary>
        /// Verifies that an account is reached through itself, the organization naming it, its
        /// tenant or an active group, and through every organization above.
        /// </summary>
        [Fact]
        public void PrincipalsHoldTheOrganizations()
        {
            // act
            var direct = ShareRecipients.Principals(_direct.Id);
            var customer = ShareRecipients.Principals(_customer.Id);
            var member = ShareRecipients.Principals(_member.Id);

            // validation
            Assert.Contains(_direct.Id, direct);
            Assert.Contains(Group.AuthenticatedId, direct);
            Assert.Contains(_parent.Id, direct);
            Assert.DoesNotContain(_child.Id, direct);
            Assert.Superset(new HashSet<Guid> { _parent.Id, _child.Id }, customer.ToHashSet());
            Assert.Superset(new HashSet<Guid> { _parent.Id, _child.Id }, member.ToHashSet());
            Assert.DoesNotContain(_other.Id, customer);
        }

        /// <summary>
        /// Verifies that neither a visitor, nor an inactive account, nor the member of a disabled
        /// group is reached through an organization.
        /// </summary>
        [Fact]
        public void PrincipalsLeaveOutWhoIsNoMember()
        {
            // act
            var visitor = ShareRecipients.Principals(Guid.Empty);
            var former = ShareRecipients.Principals(_former.Id);
            var disabled = ShareRecipients.Principals(_disabled.Id);

            // validation
            Assert.Equal([Group.AnonymousId], visitor);
            Assert.DoesNotContain(_parent.Id, former);
            Assert.DoesNotContain(_child.Id, disabled);
            Assert.DoesNotContain(_parent.Id, disabled);
        }

        /// <summary>
        /// Verifies that a submitted organization is kept and an unknown id is dropped.
        /// </summary>
        [Fact]
        public void RecipientsKeepOrganizations()
        {
            // act
            var kept = ShareRecipients.Recipients([_child.Id, Guid.NewGuid(), _member.Id, _child.Id], _direct.Id);

            // validation
            Assert.Equal([_child.Id, _member.Id], kept);
        }

        /// <summary>
        /// Verifies that a hierarchy path or saved search shared with an organization reaches
        /// its members and nobody else.
        /// </summary>
        [Fact]
        public void AShareWithAnOrganizationReachesItsMembers()
        {
            // act and validation
            Assert.True(ShareRecipients.MayView([_parent.Id], [], ShareRecipients.Principals(_customer.Id)));
            Assert.True(ShareRecipients.MayEdit([_child.Id], ShareRecipients.Principals(_member.Id)));
            Assert.False(ShareRecipients.MayView([_child.Id], [], ShareRecipients.Principals(_direct.Id)));
        }

        private static Identity Account(string name, IdentityState state = IdentityState.Active)
        {
            return new Identity { Id = Guid.NewGuid(), Name = name, Email = $"{Guid.NewGuid():N}@kleenestar.org", PasswordHash = "$test$", State = state };
        }
    }
}
