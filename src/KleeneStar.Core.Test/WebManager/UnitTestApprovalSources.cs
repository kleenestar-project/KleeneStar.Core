using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;
using System.Text.Json.Nodes;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Tests approvers determined when the approval is requested: the head of the applicant's
    /// unit or whoever carries a function in it, whoever cannot be determined beyond doubt is
    /// replaced by the reviewers of the step, nobody decides about the own request, and an
    /// approval is requested again when something decisive changes.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestApprovalSources
    {
        private static readonly Guid WorkspaceId = Guid.Parse("C0C1C000-0000-4000-8000-000000000001");
        private static readonly Guid OrderClassId = Guid.Parse("C0C1C000-0000-4000-8000-000000000002");
        private static readonly Guid CostCenterId = Guid.Parse("C0C1C000-0000-4000-8000-000000000003");
        private static readonly Guid AmountId = Guid.Parse("C0C1C000-0000-4000-8000-000000000004");
        private static readonly Guid NoteId = Guid.Parse("C0C1C000-0000-4000-8000-000000000005");
        private static readonly Guid DueId = Guid.Parse("C0C1C000-0000-4000-8000-000000000006");
        private static readonly Guid ApplicantId = Guid.Parse("C0C1C000-0000-4000-8000-000000000011");
        private static readonly Guid BossId = Guid.Parse("C0C1C000-0000-4000-8000-000000000012");
        private static readonly Guid OfficeId = Guid.Parse("C0C1C000-0000-4000-8000-000000000013");
        private static readonly Guid BudgetId = Guid.Parse("C0C1C000-0000-4000-8000-000000000014");

        // the statements know the fields of the classes only with a host, so the amount is told by
        // the summary here
        private const string Steps = "Line manager: any @supervisor else office\nBudget: any budget if Summary ~ \"expensive\"";

        /// <summary>
        /// Seeds a class of orders and four accounts.
        /// </summary>
        /// <param name="database">The database.</param>
        private static void Seed(string database)
        {
            CoreHubFixture.Initialize(database);

            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "ORD", Name = "Orders" });
                db.Classes.Add(new Class { Id = OrderClassId, Name = "Order", WorkspaceId = WorkspaceId });
                db.Fields.AddRange
                (
                    new Field { Id = AmountId, Name = "Amount", ClassId = OrderClassId, FieldType = FieldType.Number, State = FieldState.Active },
                    new Field { Id = NoteId, Name = "Note", ClassId = OrderClassId, FieldType = FieldType.Text, State = FieldState.Active },
                    new Field { Id = CostCenterId, Name = "Cost Center", ClassId = OrderClassId, FieldType = FieldType.Text, State = FieldState.Active },
                    new Field { Id = DueId, Name = "Due", ClassId = OrderClassId, FieldType = FieldType.Date, State = FieldState.Active }
                );

                foreach (var (id, name) in new[] { (ApplicantId, "applicant"), (BossId, "boss"), (OfficeId, "office"), (BudgetId, "budget") })
                {
                    db.Identities.Add(new Identity { Id = id, Name = name, UserName = name, Email = $"{name}@example.com", PasswordHash = "x", State = IdentityState.Active });
                }

                db.SaveChanges();
            }

            CoreHub.ApprovalManager.Connect();
        }

        /// <summary>
        /// Adds an organization.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <param name="members">The accounts that belong to it.</param>
        /// <param name="headId">Its head, or <see langword="null"/>.</param>
        /// <param name="parentId">The organization above, or <see langword="null"/>.</param>
        /// <param name="codes">What objects call it, or <see langword="null"/>.</param>
        /// <param name="functions">Who carries which function.</param>
        /// <returns>The id of the organization.</returns>
        private static Guid Unit(string name, List<Guid> members, Guid? headId, Guid? parentId = null, List<string> codes = null, params (string Function, Guid IdentityId)[] functions)
        {
            var organization = new Organization { Id = Guid.NewGuid(), Name = name, ParentId = parentId, IdentityIds = members, Codes = codes ?? [] };

            organization.Responsibilities = [.. functions
                .Concat(headId is Guid id ? [(OrganizationResponsibility.Head, id)] : [])
                .Select(x => new OrganizationResponsibility { Function = x.Item1, IdentityIds = [x.Item2] })];
            CoreHub.OrganizationManager.Add(organization);

            return organization.Id;
        }

        /// <summary>
        /// Adds an object with values.
        /// </summary>
        /// <param name="database">The database.</param>
        /// <param name="classId">The class.</param>
        /// <param name="creatorId">Who created it.</param>
        /// <param name="values">The values by field.</param>
        /// <returns>The object id.</returns>
        private static Guid Add(string database, Guid classId, Guid creatorId, params (Guid Field, string Data)[] values)
        {
            var id = Guid.NewGuid();

            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Objects.Add(new ObjectEntity(id) { Key = "ORD-" + Random.Shared.Next(1000, 99999), Summary = "x", WorkspaceId = WorkspaceId, ClassId = classId, CreatorId = creatorId });
                db.SaveChanges();
            }

            foreach (var (field, data) in values)
            {
                Set(id, field, data);
            }

            return id;
        }

        /// <summary>
        /// Writes a value as the forms do.
        /// </summary>
        /// <param name="objectId">The object.</param>
        /// <param name="fieldId">The field.</param>
        /// <param name="data">The value.</param>
        private static void Set(Guid objectId, Guid fieldId, string data)
        {
            if (CoreHub.ValueManager.GetValue(objectId, fieldId) is { } value)
            {
                value.Data = data;
                CoreHub.ValueManager.Update(value);

                return;
            }

            CoreHub.ValueManager.Add(new Value { ObjectId = objectId, FieldId = fieldId, Data = data });
        }

        /// <summary>
        /// Changes an order to an amount above the limit.
        /// </summary>
        /// <param name="database">The database.</param>
        /// <param name="objectId">The order.</param>
        /// <param name="amount">The amount.</param>
        private static void Exceed(string database, Guid objectId, string amount)
        {
            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Objects.Single(x => x.Id == objectId).Summary = "expensive";
                db.SaveChanges();
            }

            Set(objectId, AmountId, amount);
        }

        /// <summary>
        /// Adds the policy of the orders.
        /// </summary>
        /// <param name="steps">The steps.</param>
        /// <param name="configure">Changes the policy before it is added.</param>
        /// <returns>The policy.</returns>
        private static ApprovalPolicy Policy(string steps = Steps, Action<ApprovalPolicy> configure = null)
        {
            var policy = new ApprovalPolicy { Name = "Order", WorkspaceId = WorkspaceId, ClassId = OrderClassId, Steps = steps, State = ApprovalPolicyState.Active, DecisiveFieldIds = [AmountId] };

            configure?.Invoke(policy);
            Assert.Empty(CoreHub.ApprovalManager.Validate(policy));
            CoreHub.ApprovalManager.AddPolicy(policy);

            return policy;
        }

        /// <summary>
        /// The head of the unit of whoever created the object decides, even when somebody else
        /// requests the approval.
        /// </summary>
        [Fact]
        public void Supervisor_IsTheHeadOfTheUnit()
        {
            var database = nameof(Supervisor_IsTheHeadOfTheUnit);
            Seed(database);
            Unit("Sales", [ApplicantId], BossId);

            var order = Add(database, OrderClassId, ApplicantId, (AmountId, "100"));
            var approval = CoreHub.ApprovalManager.Request(order, Policy().Id, OfficeId, null);
            var step = CoreHub.ApprovalManager.StepsOf(approval)[0];

            Assert.Equal([BossId], step.Identities);
            Assert.False(step.Review);
            Assert.True(CoreHub.ApprovalManager.IsApprover(approval, BossId));
            Assert.False(CoreHub.ApprovalManager.IsApprover(approval, OfficeId));
            Assert.Equal(ApprovalState.Approved, CoreHub.ApprovalManager.Decide(approval.Id, BossId, ApprovalVerdict.Approve, null).State);
        }

        /// <summary>
        /// The request of a head goes to the next higher unit, also when a colleague files it:
        /// neither of them decides.
        /// </summary>
        [Fact]
        public void Supervisor_OfAHeadIsTheNextHigherOne()
        {
            var database = nameof(Supervisor_OfAHeadIsTheNextHigherOne);
            Seed(database);
            Unit("Team", [ApplicantId], ApplicantId, Unit("Sales", [], BossId, Unit("Company", [], BudgetId)));

            var order = Add(database, OrderClassId, ApplicantId, (AmountId, "100"));
            var policy = Policy();

            Assert.Equal([BossId], CoreHub.ApprovalManager.StepsOf(CoreHub.ApprovalManager.Request(order, policy.Id, ApplicantId, null))[0].Identities);

            var other = Add(database, OrderClassId, ApplicantId, (AmountId, "100"));

            Assert.Equal([BudgetId], CoreHub.ApprovalManager.StepsOf(CoreHub.ApprovalManager.Request(other, policy.Id, BossId, null))[0].Identities);
        }

        /// <summary>
        /// Whoever cannot be determined beyond doubt is not guessed: the reviewers decide, and
        /// the step says why.
        /// </summary>
        /// <param name="heads">The heads of the units the applicant belongs to.</param>
        /// <param name="reason">The reason.</param>
        [Theory]
        [InlineData("", "kleenestar.core:responsibility.problem.unit")]
        [InlineData("nobody", "kleenestar.core:responsibility.problem.vacant")]
        [InlineData("applicant", "kleenestar.core:responsibility.problem.vacant")]
        [InlineData("left", "kleenestar.core:responsibility.problem.vacant")]
        [InlineData("boss;budget", "kleenestar.core:responsibility.problem.ambiguous")]
        public void Supervisor_WithoutOne_GoesToReview(string heads, string reason)
        {
            var database = $"{nameof(Supervisor_WithoutOne_GoesToReview)}{heads}";
            Seed(database);

            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Identities.Add(new Identity { Id = Guid.NewGuid(), Name = "left", UserName = "left", Email = "left@example.com", PasswordHash = "x", State = IdentityState.Disabled });
                db.SaveChanges();
            }

            var accounts = CoreHub.IdentityManager.GetIdentities(new Query<Identity>()).ToDictionary(x => x.UserName, x => x.Id);

            foreach (var head in heads.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                Unit("Unit " + head, [ApplicantId], accounts.TryGetValue(head, out var id) ? id : null);
            }

            var approval = CoreHub.ApprovalManager.Request(Add(database, OrderClassId, ApplicantId, (AmountId, "100")), Policy().Id, ApplicantId, null);
            var step = CoreHub.ApprovalManager.StepsOf(approval)[0];

            Assert.True(step.Review);
            Assert.Equal([reason], step.ReviewReasons);
            Assert.Equal([OfficeId], step.Identities);
            Assert.True(CoreHub.ApprovalManager.IsApprover(approval, OfficeId));
        }

        /// <summary>
        /// A step asks for a function in the unit a field names. When the field changes, the
        /// approval is asked for again although the policy calls nothing decisive: it would
        /// otherwise be given by one unit and used for another.
        /// </summary>
        [Fact]
        public void Responsible_ComesFromTheUnitAFieldNames()
        {
            var database = nameof(Responsible_ComesFromTheUnitAFieldNames);
            Seed(database);
            Unit("Sales", [ApplicantId], BossId, null, ["4711"], ("Budget", BossId));
            Unit("Purchasing", [], null, null, ["4712"], ("Budget", BudgetId));

            var policy = Policy("Budget: any @responsible:budget@CostCenter else office", x => x.DecisiveFieldIds = []);
            var order = Add(database, OrderClassId, ApplicantId, (CostCenterId, "4712"));
            var approval = CoreHub.ApprovalManager.Request(order, policy.Id, ApplicantId, null);

            Assert.Equal([BudgetId], CoreHub.ApprovalManager.StepsOf(approval)[0].Identities);

            // nobody decided yet: the request stays and asks somebody else
            Set(order, CostCenterId, "4711");

            var same = Assert.Single(CoreHub.ApprovalManager.GetApprovals(order));

            Assert.Equal([BossId], CoreHub.ApprovalManager.StepsOf(same)[0].Identities);
            CoreHub.ApprovalManager.Decide(same.Id, BossId, ApprovalVerdict.Approve, null);
            AssertGranted(true, order);

            Set(order, NoteId, "urgent");
            AssertGranted(true, order);

            Set(order, CostCenterId, "4712");
            AssertGranted(false, order);

            var again = CoreHub.ApprovalManager.GetApprovals(order).Single(x => x.State == ApprovalState.Pending);

            Assert.Equal("Requested again: Cost Center changed.", again.Note);
            Assert.Equal([BudgetId], CoreHub.ApprovalManager.StepsOf(again)[0].Identities);

            // an empty field is no reason to ask the unit of the applicant instead
            Set(order, CostCenterId, "");

            var step = CoreHub.ApprovalManager.StepsOf(CoreHub.ApprovalManager.GetApproval(again.Id))[0];

            Assert.Equal(["kleenestar.core:responsibility.problem.field.empty"], step.ReviewReasons);
            Assert.Equal([OfficeId], step.Identities);
        }

        /// <summary>
        /// A field that was renamed after the policy was saved sends the step to its reviewers.
        /// </summary>
        [Fact]
        public void Responsible_ARenamedFieldGoesToReview()
        {
            var database = nameof(Responsible_ARenamedFieldGoesToReview);
            Seed(database);
            Unit("Sales", [ApplicantId], BossId, null, ["4711"]);

            var policy = Policy("Head: any @supervisor@Cost Center else office");

            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Fields.Single(x => x.Id == CostCenterId).Name = "Account assignment";
                db.SaveChanges();
            }

            var approval = CoreHub.ApprovalManager.Request(Add(database, OrderClassId, ApplicantId, (CostCenterId, "4711")), policy.Id, ApplicantId, null);

            Assert.Equal(["kleenestar.core:approval.review.field"], CoreHub.ApprovalManager.StepsOf(approval)[0].ReviewReasons);
        }

        /// <summary>
        /// Where a policy lets the applicant decide, the head of the named unit does so although
        /// the request is their own.
        /// </summary>
        [Fact]
        public void Responsible_MayBeTheApplicantWhereThePolicyAllowsIt()
        {
            var database = nameof(Responsible_MayBeTheApplicantWhereThePolicyAllowsIt);
            Seed(database);
            Unit("Sales", [ApplicantId], ApplicantId, Unit("Company", [], BossId), ["4711"]);

            var order = Add(database, OrderClassId, ApplicantId, (CostCenterId, "4711"));
            var strict = Policy("Head: any @supervisor@CostCenter else office", x => x.Name = "Strict");
            var free = Policy("Head: any @supervisor@CostCenter else office", x => { x.Name = "Free"; x.AllowSelfApproval = true; });

            Assert.Equal([BossId], CoreHub.ApprovalManager.StepsOf(CoreHub.ApprovalManager.Request(order, strict.Id, ApplicantId, null))[0].Identities);
            Assert.Equal([ApplicantId], CoreHub.ApprovalManager.StepsOf(CoreHub.ApprovalManager.Request(order, free.Id, ApplicantId, null))[0].Identities);
        }

        /// <summary>
        /// What a source cannot answer is refused when the policy is saved, and told in the
        /// reader's language.
        /// </summary>
        /// <param name="approver">The approver as written.</param>
        /// <param name="problem">The end of the key of the problem, or <see langword="null"/>.</param>
        [Theory]
        [InlineData("@supervisor", null)]
        [InlineData("@supervisor@Cost Center", null)]
        [InlineData("@Responsible:budget@costcenter", null)]
        [InlineData("@supervisor:Budget", "approver.argument.needless")]
        [InlineData("@responsible", "approver.argument.missing")]
        [InlineData("@responsible:", "approver.argument.missing")]
        [InlineData("@responsible:Travel", "approver.argument.unknown")]
        [InlineData("@responsible:head", "approver.argument.unknown")]
        [InlineData("@supervisor@", "approver.field")]
        [InlineData("@supervisor@Project", "approver.field")]
        [InlineData("@supervisor@Due", "approver.field")]
        public void Validate_ChecksWhatASourceIsAsked(string approver, string problem)
        {
            Seed($"{nameof(Validate_ChecksWhatASourceIsAsked)}{approver}");
            Unit("Sales", [ApplicantId], BossId, null, [], ("Budget", BudgetId));

            var problems = ApprovalSteps.Validate($"Budget: any {approver} else office", OrderClassId);

            if (problem is null)
            {
                Assert.Empty(problems);

                return;
            }

            Assert.Equal("kleenestar.core:approval.problem." + problem, ApprovalProblemText.Translate(Assert.Single(problems)["Line 1: ".Length..], x => x));
        }

        /// <summary>
        /// The one who created the object does not decide about it, although a rule or a colleague
        /// requested the approval.
        /// </summary>
        [Fact]
        public void Applicant_DoesNotDecide()
        {
            var database = nameof(Applicant_DoesNotDecide);
            Seed(database);

            var order = Add(database, OrderClassId, ApplicantId, (AmountId, "100"));
            var approval = CoreHub.ApprovalManager.Request(order, Policy("Anybody: any applicant, boss").Id, OfficeId, null);

            Assert.False(CoreHub.ApprovalManager.IsApprover(approval, ApplicantId));
            Assert.True(CoreHub.ApprovalManager.IsApprover(approval, BossId));

            var allowed = CoreHub.ApprovalManager.Request(order, Policy("Anybody: any applicant, boss", x => { x.Name = "Free"; x.AllowSelfApproval = true; }).Id, OfficeId, null);

            Assert.True(CoreHub.ApprovalManager.IsApprover(allowed, ApplicantId));
        }

        /// <summary>
        /// A change of a decisive field takes a granted approval back: the same policy is
        /// requested again, now with the step the amount asks for.
        /// </summary>
        [Fact]
        public void Change_RequestsAGrantedApprovalAgain()
        {
            var database = nameof(Change_RequestsAGrantedApprovalAgain);
            Seed(database);
            Unit("Sales", [ApplicantId], BossId);

            var order = Add(database, OrderClassId, ApplicantId, (AmountId, "899"));
            var first = CoreHub.ApprovalManager.Request(order, Policy().Id, ApplicantId, null);

            CoreHub.ApprovalManager.Decide(first.Id, BossId, ApprovalVerdict.Approve, null);
            Assert.True(CoreHub.ApprovalManager.IsGranted(order));

            // neither another field nor the same amount written differently counts
            Set(order, NoteId, "urgent");
            Set(order, AmountId, "899.00");
            Assert.True(CoreHub.ApprovalManager.IsGranted(order));

            Exceed(database, order, "2697");

            Assert.False(CoreHub.ApprovalManager.IsGranted(order));

            var approvals = CoreHub.ApprovalManager.GetApprovals(order);

            Assert.Equal(2, approvals.Count);
            Assert.Equal(ApprovalState.Approved, CoreHub.ApprovalManager.GetApproval(first.Id).State);

            var second = approvals.Single(x => x.Id != first.Id);

            Assert.Equal(ApprovalState.Pending, second.State);
            Assert.Equal("Requested again: Amount changed.", second.Note);
            Assert.True(CoreHub.ApprovalManager.StepsOf(second)[1].Applies);

            CoreHub.ApprovalManager.Decide(second.Id, BossId, ApprovalVerdict.Approve, null);
            Assert.Equal(ApprovalState.Approved, CoreHub.ApprovalManager.Decide(second.Id, BudgetId, ApprovalVerdict.Approve, "In the plan.").State);
            Assert.True(CoreHub.ApprovalManager.IsGranted(order));
        }

        /// <summary>
        /// The former approval does not come back when whoever changed the amount withdraws the
        /// request the change made; only a new approval does.
        /// </summary>
        [Fact]
        public void Change_WithdrawnRequestDoesNotBringTheApprovalBack()
        {
            var database = nameof(Change_WithdrawnRequestDoesNotBringTheApprovalBack);
            Seed(database);
            Unit("Sales", [ApplicantId], BossId);

            var order = Add(database, OrderClassId, ApplicantId, (AmountId, "899"));
            var first = CoreHub.ApprovalManager.Request(order, Policy().Id, ApplicantId, null);

            CoreHub.ApprovalManager.Decide(first.Id, BossId, ApprovalVerdict.Approve, null);

            using (CoreHub.SessionManager.BeginIdentity(ApplicantId))
            {
                Exceed(database, order, "2697");
            }

            var second = CoreHub.ApprovalManager.GetApprovals(order).Single(x => x.Id != first.Id);

            Assert.Equal(ApplicantId, second.RequestedById);
            CoreHub.ApprovalManager.Cancel(second.Id, ApplicantId, false);

            AssertGranted(false, order);

            var third = CoreHub.ApprovalManager.Request(order, first.PolicyId, ApplicantId, null);

            CoreHub.ApprovalManager.Decide(third.Id, BossId, ApprovalVerdict.Approve, null);
            CoreHub.ApprovalManager.Decide(third.Id, BudgetId, ApprovalVerdict.Approve, null);
            AssertGranted(true, order);
        }

        /// <summary>
        /// The approval of one policy does not stand in for another that was asked again, whether
        /// that request still waits or was withdrawn.
        /// </summary>
        [Fact]
        public void Change_EveryPolicyAskedAgainHasToApprove()
        {
            var database = nameof(Change_EveryPolicyAskedAgainHasToApprove);
            Seed(database);

            var order = Add(database, OrderClassId, ApplicantId, (AmountId, "899"));
            var policies = new[] { Policy("Manager: any boss", x => x.Name = "Manager"), Policy("Budget: any budget", x => x.Name = "Budget") };

            void Approve(ApprovalPolicy policy, Guid identityId)
            {
                var pending = CoreHub.ApprovalManager.GetApprovals(order).Single(x => x.PolicyId == policy.Id && x.State == ApprovalState.Pending);

                CoreHub.ApprovalManager.Decide(pending.Id, identityId, ApprovalVerdict.Approve, null);
            }

            CoreHub.ApprovalManager.Request(order, policies[0].Id, ApplicantId, null);
            CoreHub.ApprovalManager.Request(order, policies[1].Id, ApplicantId, null);
            Approve(policies[0], BossId);
            Approve(policies[1], BudgetId);
            AssertGranted(true, order);

            Set(order, AmountId, "2697");
            AssertGranted(false, order);

            Approve(policies[1], BudgetId);
            AssertGranted(false, order);
            Approve(policies[0], BossId);
            AssertGranted(true, order);

            Set(order, AmountId, "5000");
            Approve(policies[0], BossId);

            var budget = CoreHub.ApprovalManager.GetApprovals(order).Single(x => x.State == ApprovalState.Pending);

            CoreHub.ApprovalManager.Cancel(budget.Id, Guid.Empty, true);
            AssertGranted(false, order);
        }

        /// <summary>
        /// A request that never was approved and is withdrawn leaves the approval of another
        /// policy alone.
        /// </summary>
        [Fact]
        public void Withdraw_AnotherPolicyKeepsItsApproval()
        {
            var database = nameof(Withdraw_AnotherPolicyKeepsItsApproval);
            Seed(database);

            var order = Add(database, OrderClassId, ApplicantId, (AmountId, "899"));
            var granted = CoreHub.ApprovalManager.Request(order, Policy("Manager: any boss", x => x.Name = "Manager").Id, ApplicantId, null);

            CoreHub.ApprovalManager.Decide(granted.Id, BossId, ApprovalVerdict.Approve, null);

            var mistaken = CoreHub.ApprovalManager.Request(order, Policy("Budget: any budget", x => x.Name = "Budget").Id, ApplicantId, null);

            AssertGranted(false, order);
            CoreHub.ApprovalManager.Cancel(mistaken.Id, ApplicantId, false);
            AssertGranted(true, order);
        }

        /// <summary>
        /// An amount that first is only written differently and then changed in the same commit
        /// requests the approval again: what counts is the value it ends with.
        /// </summary>
        [Fact]
        public void Change_TwiceInOneCommitIsJudgedByTheLastValue()
        {
            var database = nameof(Change_TwiceInOneCommitIsJudgedByTheLastValue);
            Seed(database);

            var order = Add(database, OrderClassId, ApplicantId, (AmountId, "899"));
            var approval = CoreHub.ApprovalManager.Request(order, Policy("Manager: any boss").Id, ApplicantId, null);

            CoreHub.ApprovalManager.Decide(approval.Id, BossId, ApprovalVerdict.Approve, null);

            using (CoreHub.CommitManager.BeginCommit(order, CommitType.Updated, ApplicantId))
            {
                Set(order, AmountId, "899.00");
                Set(order, AmountId, "2697");
            }

            AssertGranted(false, order);
        }

        /// <summary>
        /// A decisive text is compared as a text: an article number without its zeros is another
        /// article. An amount written differently stays the same amount.
        /// </summary>
        /// <param name="text">Whether the text field is changed, not the amount.</param>
        /// <param name="before">The approved value.</param>
        /// <param name="after">The new value.</param>
        /// <param name="granted">Whether the approval still stands.</param>
        [Theory]
        [InlineData(true, "00123", "123", false)]
        [InlineData(true, "1,5", "15", false)]
        [InlineData(true, "1.0", "1", false)]
        [InlineData(false, "899", "899.00", true)]
        [InlineData(false, "1,5", "15", false)]
        public void Change_ComparesByTheTypeOfTheField(bool text, string before, string after, bool granted)
        {
            var database = $"{nameof(Change_ComparesByTheTypeOfTheField)}-{text}-{before}";
            Seed(database);

            var field = text ? NoteId : AmountId;
            var order = Add(database, OrderClassId, ApplicantId, (field, before));
            var approval = CoreHub.ApprovalManager.Request(order, Policy("Manager: any boss", x => x.DecisiveFieldIds = [field]).Id, ApplicantId, null);

            CoreHub.ApprovalManager.Decide(approval.Id, BossId, ApprovalVerdict.Approve, null);
            Set(order, field, after);

            AssertGranted(granted, order);
        }

        /// <summary>
        /// Checks what the workflow rule says about an object, and that the search agrees.
        /// </summary>
        /// <param name="expected">Whether the object counts as approved.</param>
        /// <param name="objectId">The object.</param>
        private static void AssertGranted(bool expected, Guid objectId)
        {
            Assert.Equal(expected, CoreHub.ApprovalManager.IsGranted(objectId));
            Assert.Equal(expected, CoreHub.ApprovalManager.GetObjectIds(ApprovalCondition.Approved).Contains(objectId));
        }

        /// <summary>
        /// A pending approval nobody decided yet is judged anew in place; one with decisions is
        /// withdrawn, its decisions stay on record.
        /// </summary>
        [Fact]
        public void Change_ReconsidersAPendingApproval()
        {
            var database = nameof(Change_ReconsidersAPendingApproval);
            Seed(database);
            Unit("Sales", [ApplicantId], BossId);

            var order = Add(database, OrderClassId, ApplicantId, (AmountId, "100"));
            var approval = CoreHub.ApprovalManager.Request(order, Policy().Id, ApplicantId, null);

            Assert.False(CoreHub.ApprovalManager.StepsOf(approval)[1].Applies);

            Exceed(database, order, "3000");

            var same = Assert.Single(CoreHub.ApprovalManager.GetApprovals(order));
            Assert.Equal(approval.Id, same.Id);
            Assert.True(CoreHub.ApprovalManager.StepsOf(same)[1].Applies);

            CoreHub.ApprovalManager.Decide(approval.Id, BossId, ApprovalVerdict.Approve, null);
            Set(order, AmountId, "4000");

            var withdrawn = CoreHub.ApprovalManager.GetApproval(approval.Id);
            Assert.Equal(ApprovalState.Cancelled, withdrawn.State);
            Assert.Equal("Withdrawn: Amount changed after the request.", withdrawn.Outcome);
            Assert.Single(withdrawn.Decisions);
            Assert.Equal(ApprovalState.Pending, CoreHub.ApprovalManager.GetApprovals(order).Single(x => x.Id != approval.Id).State);
        }

        /// <summary>
        /// The language: a step that determines somebody names its reviewers, and the word is
        /// left alone in the name of a group.
        /// </summary>
        [Fact]
        public void Steps_NameTheirReviewers()
        {
            Seed(nameof(Steps_NameTheirReviewers));
            CoreHub.GroupManager.Add(new Group { Id = Guid.NewGuid(), Name = "Anyone else here" });

            var line = Assert.Single(ApprovalSteps.Parse("Manager: 2 of @supervisor, boss else office, budget if Amount > 5 within 8h"));

            Assert.Equal(["@supervisor", "boss"], line.Approvers);
            Assert.Equal(["office", "budget"], line.Reviewers);
            Assert.Equal("Amount > 5", line.Condition);
            Assert.Equal(8, line.DueHours);

            Assert.Empty(ApprovalSteps.Validate("Group: any group:Anyone else here"));
            Assert.Equal("Line 1: name after 'else' who decides when nobody can be determined.", Assert.Single(ApprovalSteps.Validate("Manager: any @supervisor")));
            Assert.Contains("Line 1: unknown approver '@mentor'.", ApprovalSteps.Validate("Manager: any @mentor else office"));
            Assert.Contains("Line 1: the reviewers after 'else' are accounts and groups.", ApprovalSteps.Validate("Manager: any @supervisor else @supervisor"));
        }

        /// <summary>
        /// The graphical editor keeps a determined approver and the reviewers, and asks for them.
        /// </summary>
        [Fact]
        public void Blocks_KeepDeterminedApprovers()
        {
            Seed(nameof(Blocks_KeepDeterminedApprovers));

            var tree = ApprovalBlocks.ToTree(Steps);
            var written = ApprovalBlocks.ToSteps(tree);

            Assert.Empty(written.Problems);
            Assert.Equal(Steps, written.Text);

            var step = JsonNode.Parse(tree)[0];
            Assert.Equal(ApprovalBlocks.SourceApprover, (string)step["branches"][0]["blocks"][0]["type"]);

            step["branches"][1]["blocks"] = new JsonArray();

            Assert.Contains(ApprovalBlocks.ToSteps(new JsonArray(step.DeepClone()).ToJsonString()).Problems, x => x.Contains("name after 'else'", StringComparison.Ordinal));
        }

        /// <summary>
        /// The editor offers each function named in the organizations and every field that can
        /// name a unit, and writes them back as the step spells them.
        /// </summary>
        [Fact]
        public void Blocks_OfferFunctionsAndFields()
        {
            Seed(nameof(Blocks_OfferFunctionsAndFields));
            Unit("Sales", [ApplicantId], BossId, null, [], ("Budget", BudgetId));
            Unit("Support", [], null, null, [], ("budget", BossId), ("Travel", BossId));

            var input = ApprovalBlocks.Configure(new ControlFormItemInputBlocks("flow"), ClassFields.Active(OrderClassId));
            var source = input.Types.Single(x => x.Key == ApprovalBlocks.SourceApprover);

            Assert.Equal(["supervisor", "responsible:Budget", "responsible:Travel"], source.Fields[0].Options.Select(x => x.Value));
            Assert.Equal([ApprovalBlocks.Applicant, "Amount", "CostCenter", "Note"], source.Fields[1].Options.Select(x => x.Value));

            const string script = "Budget: any @supervisor, @responsible:BUDGET@Cost Center else office";
            var tree = ApprovalBlocks.ToTree(script);
            var blocks = JsonNode.Parse(tree)[0]["branches"][0]["blocks"].AsArray();

            Assert.Equal([("supervisor", "*"), ("responsible:Budget", "CostCenter")], blocks.Select(x => ((string)x["fields"]["name"], (string)x["fields"]["unit"])));
            Assert.Equal("Budget: any @supervisor, @responsible:Budget@CostCenter else office", ApprovalBlocks.ToSteps(tree).Text);
            Assert.Empty(ApprovalSteps.Validate(ApprovalBlocks.ToSteps(tree).Text, OrderClassId));
        }

        /// <summary>
        /// What the manager writes about a repeated approval is told in the reader's language.
        /// </summary>
        [Fact]
        public void Notes_AreTranslated()
        {
            Assert.Equal("kleenestar.core:approval.problem.repeated", ApprovalProblemText.Translate("Requested again: Amount changed.", x => x));
            Assert.Equal("kleenestar.core:approval.problem.superseded", ApprovalProblemText.Translate("Withdrawn: Amount, Tax changed after the request.", x => x));
            Assert.Equal("My own words.", ApprovalProblemText.Translate("My own words.", x => x));
            Assert.Null(ApprovalProblemText.Translate(null, x => x));
        }
    }
}
