using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebPortal;
using KleeneStar.Model.Entities;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebPortal
{
    /// <summary>
    /// Verifies whom a share writes to and what the mail holds.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestObjectShareNotices : IDisposable
    {
        private readonly Sender _sender = new();
        private readonly Identity _sharer = Account("Sharer", "sharer@kleenestar.org");
        private readonly Identity _german = Account("German", "german@kleenestar.org");
        private readonly Identity _mute = Account("Mute", string.Empty);
        private readonly Identity _former = Account("Former", "former@kleenestar.org", IdentityState.Disabled);
        private readonly Group _group = new() { Id = Guid.NewGuid(), Name = "Team", State = GroupState.Active };
        private readonly ObjectEntity _object;

        /// <summary>
        /// Seeds a document, the accounts and a group of theirs, and stands in for the mail
        /// plugin.
        /// </summary>
        public UnitTestObjectShareNotices()
        {
            var name = nameof(UnitTestObjectShareNotices) + Guid.NewGuid();

            CoreHubFixture.Initialize(name);
            _german.Language = "de";

            using var db = CoreHubFixture.CreateDbContext(name);
            var workspace = new Workspace { Id = Guid.NewGuid(), Key = "osn", Name = "workspace" };
            var @class = new Class { Id = Guid.NewGuid(), Name = "Page", WorkspaceId = workspace.Id };

            _object = new ObjectEntity { Id = Guid.NewGuid(), Key = "OSN-1", Summary = "Travel policy", WorkspaceId = workspace.Id, ClassId = @class.Id };
            db.Workspaces.Add(workspace);
            db.Classes.Add(@class);
            db.Groups.Add(_group);
            db.Identities.AddRange(_sharer, _german, _mute, _former);
            db.Objects.Add(_object);
            db.Set<IdentityGroupMembership>().Add(new IdentityGroupMembership { Identity = _german, Group = _group });
            db.Set<IdentityGroupMembership>().Add(new IdentityGroupMembership { Identity = _former, Group = _group });
            db.SaveChanges();

            CoreHub.NotificationMailManager.Register(_sender);
        }

        /// <summary>
        /// Takes the stand-in away.
        /// </summary>
        public void Dispose()
        {
            CoreHub.NotificationMailManager.Unregister(_sender);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Verifies that typed addresses are split, taken once, and that an entry that is no
        /// bare address is named.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="count">The number of addresses.</param>
        /// <param name="wrong">The entry refused, or null.</param>
        [Theory]
        [InlineData(null, 0, null)]
        [InlineData("a@example.com, B@example.com;a@EXAMPLE.com\n", 2, null)]
        [InlineData("a@example.com nobody", 1, "nobody")]
        [InlineData("a@localhost", 0, "a@localhost")]
        [InlineData("<a@example.com>", 0, "<a@example.com>")]
        public void AddressesAreRead(string text, int count, string wrong)
        {
            // act
            var addresses = ObjectShareNotices.ParseAddresses(text, out var invalid);

            // validation
            Assert.Equal(count, addresses.Count);
            Assert.Equal(wrong, invalid);
        }

        /// <summary>
        /// Verifies that a group stands for its active members and nobody is named twice.
        /// </summary>
        [Fact]
        public void AGroupStandsForItsActiveMembers()
        {
            // act
            var accounts = ObjectShareNotices.AccountsOf([_german.Id, _mute.Id, _former.Id], [_group.Id], []);

            // validation
            Assert.Equal(new[] { _german.Id, _mute.Id }.Order(), accounts.Select(x => x.Id).Order());
        }

        /// <summary>
        /// Verifies that every recipient gets a mail of their own in their language, with the
        /// message, and that an account without an address is left out.
        /// </summary>
        [Fact]
        public void EveryRecipientGetsAMailOfTheirOwn()
        {
            // act
            var count = ObjectShareNotices.Mail(_object, _sharer.Id, [_german, _mute], ["guest@example.com", "GERMAN@kleenestar.org"], "Please read.", null);

            // validation
            Assert.Equal(2, count);
            Assert.Equal(["german@kleenestar.org", "guest@example.com"], _sender.Sent.Select(x => x.Recipient));
            Assert.Equal(2, _sender.Sent.Select(x => x.Key).Distinct().Count());
            Assert.All(_sender.Sent, x => Assert.Contains("Please read.", x.Body));
        }

        /// <summary>
        /// Verifies that the title of an object with a security level stays out of a mail to an
        /// address nobody is known to be cleared behind.
        /// </summary>
        [Fact]
        public void AClassifiedTitleStaysOut()
        {
            // act
            var open = ObjectShareNotices.TitleFor(_object, null);
            _object.SecurityLevelId = Guid.NewGuid();
            var classified = ObjectShareNotices.TitleFor(_object, null);

            // validation
            Assert.Equal("Travel policy", open);
            Assert.Equal("OSN-1", classified);
        }

        /// <summary>
        /// Verifies that the comment stands in the notification, which names whoever shares, and that
        /// a share without one says so in the reader's language.
        /// </summary>
        /// <param name="comment">The comment.</param>
        /// <param name="expected">The message of the notification.</param>
        [Theory]
        [InlineData(" Please read. ", "Please read.")]
        [InlineData(" ", "kleenestar.core:notification.share.received")]
        [InlineData(null, "kleenestar.core:notification.share.received")]
        public void ACommentStandsInTheNotification(string comment, string expected)
        {
            // act
            ObjectShareNotices.Notify(_object, _sharer.Id, [_german], comment, mailed: false);

            // validation
            using var acting = CoreHub.SessionManager.BeginIdentity(_german.Id);
            var notification = Assert.Single(CoreHub.NotificationCenterManager.GetNotifications(null));
            Assert.Equal(expected, notification.MessageKey);
            Assert.Equal(_sharer.Id, notification.ActorId);
            Assert.Equal("kleenestar.core:notification.share.received", ObjectShareNotices.AnnouncementOf(notification));
        }

        /// <summary>
        /// Verifies that a share of an object that is read elsewhere leads there, and asks that place
        /// who reads it.
        /// </summary>
        [Fact]
        public void AnotherPlaceNamesItsReadersAndItsAddress()
        {
            // arrange
            var place = new SharePlace("Policy", "https://example.com/portal/policy", x => x == _german.Id);
            _object.SecurityLevelId = Guid.NewGuid();

            // act
            ObjectShareNotices.Notify(_object, _sharer.Id, [_german, _mute], null, mailed: false, place);
            ObjectShareNotices.Mail(_object, _sharer.Id, [_german], ["guest@example.com"], null, null, place);

            // validation
            Assert.Equal("Travel policy", ObjectShareNotices.TitleFor(_object, _german.Id, place));
            Assert.Equal("OSN-1", ObjectShareNotices.TitleFor(_object, _mute.Id, place));
            Assert.Equal("OSN-1", ObjectShareNotices.TitleFor(_object, null, place));
            Assert.Equal(2, _sender.Sent.Count);
            Assert.All(_sender.Sent, x => Assert.Contains(place.Address, x.Body));

            using (CoreHub.SessionManager.BeginIdentity(_mute.Id))
            {
                Assert.Empty(CoreHub.NotificationCenterManager.GetNotifications(null));
            }

            using var acting = CoreHub.SessionManager.BeginIdentity(_german.Id);
            var notification = Assert.Single(CoreHub.NotificationCenterManager.GetNotifications(null));
            Assert.Equal(place.Address, notification.TargetUri);
            Assert.Equal(place.Label, notification.Subject);
        }

        /// <summary>
        /// Verifies that a share by nobody known is stored without an actor: the empty id is no
        /// account, and the notification would be lost to the foreign key.
        /// </summary>
        [Fact]
        public void NobodyIsNeverStoredAsTheActor()
        {
            // act
            ObjectShareNotices.Notify(_object, Guid.Empty, [_german], null, mailed: false);

            // validation
            using var acting = CoreHub.SessionManager.BeginIdentity(_german.Id);
            Assert.Null(Assert.Single(CoreHub.NotificationCenterManager.GetNotifications(null)).ActorId);
        }

        private static Identity Account(string name, string email, IdentityState state = IdentityState.Active)
        {
            return new Identity { Id = Guid.NewGuid(), Name = name, Email = email, PasswordHash = "$test$", State = state };
        }

        /// <summary>
        /// Records the mails instead of sending them.
        /// </summary>
        public sealed class Sender : INotificationMailSender
        {
            /// <summary>
            /// Gets whether the server is configured.
            /// </summary>
            public bool IsAvailable => true;

            /// <summary>
            /// Gets the mails taken.
            /// </summary>
            public List<(string Key, string Recipient, string Subject, string Body)> Sent { get; } = [];

            /// <summary>
            /// Records a mail.
            /// </summary>
            /// <param name="key">The key of the mail.</param>
            /// <param name="recipient">The address.</param>
            /// <param name="subject">The subject.</param>
            /// <param name="body">The text.</param>
            public void Send(string key, string recipient, string subject, string body)
            {
                Sent.Add((key, recipient, subject, body));
            }
        }
    }
}
