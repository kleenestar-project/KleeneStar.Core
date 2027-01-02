using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebIdentity;
using KleeneStar.Model.Entities;
using System.Text.Json.Nodes;
using WebExpress.WebIndex.Queries;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Tests approvers determined when the approval is requested: the line manager comes from the
    /// employee record linked to the applicant's account, whoever cannot be determined beyond
    /// doubt is replaced by the reviewers of the step, nobody decides about the own request, and
    /// an approval is requested again when something decisive changes.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestApprovalSources
    {
        private static readonly Guid WorkspaceId = Guid.Parse("C0C1C000-0000-4000-8000-000000000001");
        private static readonly Guid OrderClassId = Guid.Parse("C0C1C000-0000-4000-8000-000000000002");
        private static readonly Guid EmployeeClassId = Guid.Parse("C0C1C000-0000-4000-8000-000000000003");
        private static readonly Guid AmountId = Guid.Parse("C0C1C000-0000-4000-8000-000000000004");
        private static readonly Guid NoteId = Guid.Parse("C0C1C000-0000-4000-8000-000000000005");
        private static readonly Guid AccountId = Guid.Parse("C0C1C000-0000-4000-8000-000000000006");
        private static readonly Guid SupervisorId = Guid.Parse("C0C1C000-0000-4000-8000-000000000007");
        private static readonly Guid ApplicantId = Guid.Parse("C0C1C000-0000-4000-8000-000000000011");
        private static readonly Guid BossId = Guid.Parse("C0C1C000-0000-4000-8000-000000000012");
        private static readonly Guid OfficeId = Guid.Parse("C0C1C000-0000-4000-8000-000000000013");
        private static readonly Guid BudgetId = Guid.Parse("C0C1C000-0000-4000-8000-000000000014");

        // the statements know the fields of the classes only with a host, so the amount is told by
        // the summary here
        private const string Steps = "Line manager: any @supervisor else office\nBudget: any budget if Summary ~ \"expensive\"";

        /// <summary>
        /// Seeds a class of orders and a class of employees, four accounts and the directory.
        /// </summary>
        /// <param name="database">The database.</param>
        /// <param name="directory">Whether the administrator named the class of the employees.</param>
        private static void Seed(string database, bool directory = true)
        {
            CoreHubFixture.Initialize(database);

            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "ORD", Name = "Orders" });
                db.Classes.AddRange
                (
                    new Class { Id = OrderClassId, Name = "Order", WorkspaceId = WorkspaceId },
                    new Class { Id = EmployeeClassId, Name = "Employee", WorkspaceId = WorkspaceId }
                );
                db.Fields.AddRange
                (
                    new Field { Id = AmountId, Name = "Amount", ClassId = OrderClassId, FieldType = FieldType.Number, State = FieldState.Active },
                    new Field { Id = NoteId, Name = "Note", ClassId = OrderClassId, FieldType = FieldType.Text, State = FieldState.Active },
                    new Field { Id = AccountId, Name = "Account", ClassId = EmployeeClassId, FieldType = FieldType.User, State = FieldState.Active },
                    new Field { Id = SupervisorId, Name = "Manager", ClassId = EmployeeClassId, FieldType = FieldType.User, State = FieldState.Active }
                );

                foreach (var (id, name) in new[] { (ApplicantId, "applicant"), (BossId, "boss"), (OfficeId, "office"), (BudgetId, "budget") })
                {
                    db.Identities.Add(new Identity { Id = id, Name = name, UserName = name, Email = $"{name}@example.com", PasswordHash = "x", State = IdentityState.Active });
                }

                db.SaveChanges();
            }

            CoreHub.ApprovalManager.Connect();

            if (directory)
            {
                EmployeeDirectory.Save(new EmployeeDirectorySettings { ClassId = EmployeeClassId, AccountFieldId = AccountId, ManagerFieldId = SupervisorId }, BossId);
            }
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
        /// The line manager of whoever created the object decides, even when somebody else
        /// requests the approval.
        /// </summary>
        [Fact]
        public void Supervisor_ComesFromTheEmployeeRecord()
        {
            var database = nameof(Supervisor_ComesFromTheEmployeeRecord);
            Seed(database);
            Add(database, EmployeeClassId, BossId, (AccountId, "applicant"), (SupervisorId, "boss"));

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
        /// Whoever cannot be determined beyond doubt is not guessed: the reviewers decide, and
        /// the step says why.
        /// </summary>
        /// <param name="records">The employee records as account and manager.</param>
        /// <param name="reason">The reason.</param>
        [Theory]
        [InlineData("", "kleenestar.core:employee.problem.missing")]
        [InlineData("applicant:", "kleenestar.core:employee.problem.manager.missing")]
        [InlineData("applicant:nobody", "kleenestar.core:employee.problem.manager.unknown")]
        [InlineData("applicant:applicant", "kleenestar.core:employee.problem.manager.self")]
        [InlineData("applicant:boss;applicant:budget", "kleenestar.core:employee.problem.ambiguous")]
        [InlineData("applicant:left", "kleenestar.core:employee.problem.manager.inactive")]
        [InlineData("applicant:twin", "kleenestar.core:employee.problem.manager.ambiguous")]
        public void Supervisor_WithoutOne_GoesToReview(string records, string reason)
        {
            var database = $"{nameof(Supervisor_WithoutOne_GoesToReview)}{records}";
            Seed(database);

            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Identities.Add(new Identity { Id = Guid.NewGuid(), Name = "left", UserName = "left", Email = "left@example.com", PasswordHash = "x", State = IdentityState.Disabled });
                db.Identities.Add(new Identity { Id = Guid.NewGuid(), Name = "twin", UserName = "twin.one", Email = "t1@example.com", PasswordHash = "x", State = IdentityState.Active });
                db.Identities.Add(new Identity { Id = Guid.NewGuid(), Name = "twin", UserName = "twin.two", Email = "t2@example.com", PasswordHash = "x", State = IdentityState.Active });
                db.SaveChanges();
            }

            foreach (var record in records.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                Add(database, EmployeeClassId, BossId, (AccountId, record.Split(':')[0]), (SupervisorId, record.Split(':')[1]));
            }

            var approval = CoreHub.ApprovalManager.Request(Add(database, OrderClassId, ApplicantId, (AmountId, "100")), Policy().Id, ApplicantId, null);
            var step = CoreHub.ApprovalManager.StepsOf(approval)[0];

            Assert.True(step.Review);
            Assert.Equal([reason], step.ReviewReasons);
            Assert.Equal([OfficeId], step.Identities);
            Assert.True(CoreHub.ApprovalManager.IsApprover(approval, OfficeId));
        }

        /// <summary>
        /// Without a directory chosen by an administrator nobody is determined, whatever classes
        /// there are.
        /// </summary>
        [Fact]
        public void Directory_IsNeverFoundByItsName()
        {
            var database = nameof(Directory_IsNeverFoundByItsName);
            Seed(database, directory: false);
            Add(database, EmployeeClassId, ApplicantId, (AccountId, "applicant"), (SupervisorId, "budget"));

            Assert.Equal("kleenestar.core:employee.problem.unconfigured", EmployeeDirectory.FindSupervisor(ApplicantId).Problem);
            Assert.Throws<ArgumentException>(() => EmployeeDirectory.Save(new EmployeeDirectorySettings { ClassId = EmployeeClassId, AccountFieldId = AccountId, ManagerFieldId = AccountId }, BossId));
            Assert.Throws<ArgumentException>(() => EmployeeDirectory.Save(new EmployeeDirectorySettings { ClassId = OrderClassId, AccountFieldId = AccountId, ManagerFieldId = SupervisorId }, BossId));
        }

        /// <summary>
        /// The page of the directory counts the accounts with exactly one record.
        /// </summary>
        [Fact]
        public void Directory_CountsTheLinkedAccounts()
        {
            var database = nameof(Directory_CountsTheLinkedAccounts);
            Seed(database);
            Add(database, EmployeeClassId, BossId, (AccountId, "applicant"), (SupervisorId, "boss"));
            Add(database, EmployeeClassId, BossId, (AccountId, "boss"));
            Add(database, EmployeeClassId, BossId, (AccountId, "boss"));

            Assert.Equal(1, EmployeeDirectory.CountLinked([.. CoreHub.IdentityManager.GetIdentities(new Query<Identity>())]));
        }

        /// <summary>
        /// Where the fields of the employees are inherited, only the records of the chosen class
        /// and of those derived from it in the same workspace count: neither a sibling nor a
        /// class derived elsewhere names a manager or makes the answer ambiguous.
        /// </summary>
        [Fact]
        public void Directory_CountsTheChosenClassOnly()
        {
            var database = nameof(Directory_CountsTheChosenClassOnly);
            var (person, contractor, trainee, foreign, elsewhere) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

            Seed(database, directory: false);

            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Workspaces.Add(new Workspace { Id = elsewhere, Key = "OWN", Name = "Somebody's own" });
                db.Classes.AddRange
                (
                    new Class { Id = person, Name = "Person", WorkspaceId = WorkspaceId, AccessModifier = AccessModifier.Public },
                    new Class { Id = contractor, Name = "Contractor", WorkspaceId = WorkspaceId, InheritedId = person, AccessModifier = AccessModifier.Public },
                    new Class { Id = trainee, Name = "Trainee", WorkspaceId = WorkspaceId, InheritedId = EmployeeClassId, AccessModifier = AccessModifier.Public },
                    new Class { Id = foreign, Name = "Employee", WorkspaceId = elsewhere, InheritedId = EmployeeClassId, AccessModifier = AccessModifier.Public }
                );

                var employee = db.Classes.Single(x => x.Id == EmployeeClassId);

                employee.InheritedId = person;
                employee.AccessModifier = AccessModifier.Public;

                foreach (var field in db.Fields.Where(x => x.Id == AccountId || x.Id == SupervisorId))
                {
                    field.ClassId = person;
                    field.AccessModifier = AccessModifier.Public;
                }

                db.SaveChanges();
            }

            EmployeeDirectory.Save(new EmployeeDirectorySettings { ClassId = EmployeeClassId, AccountFieldId = AccountId, ManagerFieldId = SupervisorId }, BossId);

            var accounts = CoreHub.IdentityManager.GetIdentities(new Query<Identity>()).ToList();

            Add(database, contractor, BossId, (AccountId, "applicant"), (SupervisorId, "budget"));
            Add(database, foreign, BossId, (AccountId, "applicant"), (SupervisorId, "budget"));

            Assert.Equal("kleenestar.core:employee.problem.missing", EmployeeDirectory.FindSupervisor(ApplicantId).Problem);
            Assert.Equal(0, EmployeeDirectory.CountLinked(accounts));

            Add(database, trainee, BossId, (AccountId, "applicant"), (SupervisorId, "boss"));

            Assert.Equal(BossId, EmployeeDirectory.FindSupervisor(ApplicantId).Identity?.Id);
            Assert.Equal(1, EmployeeDirectory.CountLinked(accounts));

            Add(database, EmployeeClassId, BossId, (AccountId, "applicant"), (SupervisorId, "office"));

            Assert.Equal("kleenestar.core:employee.problem.ambiguous", EmployeeDirectory.FindSupervisor(ApplicantId).Problem);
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
            Add(database, EmployeeClassId, BossId, (AccountId, "applicant"), (SupervisorId, "boss"));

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
            Add(database, EmployeeClassId, BossId, (AccountId, "applicant"), (SupervisorId, "boss"));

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
            Add(database, EmployeeClassId, BossId, (AccountId, "applicant"), (SupervisorId, "boss"));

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
