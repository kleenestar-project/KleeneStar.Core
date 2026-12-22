using KleeneStar.Model;
using KleeneStar.Model.Entities;
using Microsoft.EntityFrameworkCore;
using System.Reflection;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebIndex.Queries;
using NotificationTable = global::KleeneStar.Core.WWW.Api._1_.Notifications.Table;

namespace KleeneStar.Core.Test.WebRestApi
{
    /// <summary>
    /// Tests paging and saved column layouts in the notification center.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestNotificationTable
    {
        /// <summary>
        /// Verifies that the total and the second page use the same reader and filters.
        /// </summary>
        [Fact]
        public void PagingCountsOnlyMatchingNotificationsOfTheReader()
        {
            // arrange
            CoreHubFixture.Initialize($"NotificationTable_{Guid.NewGuid()}");
            var options = new DbContextOptionsBuilder<KleeneStarDbContext>().UseSqlite("Data Source=:memory:").Options;
            using var db = new KleeneStarDbContext(options);
            db.Database.OpenConnection();
            db.Database.EnsureCreated();
            var reader = new Identity { Id = Guid.NewGuid(), Name = "Reader", Email = "reader@kleenestar.test" };
            var other = new Identity { Id = Guid.NewGuid(), Name = "Other", Email = "other@kleenestar.test" };
            db.Identities.AddRange(reader, other);
            var created = DateTime.UtcNow;
            db.UserNotifications.AddRange(Enumerable.Range(0, 54).Select(i => new UserNotification
            {
                OwnerId = i == 53 ? other.Id : reader.Id,
                Read = i == 52,
                TitleKey = "event",
                MessageKey = "message",
                Subject = i == 51 ? null : $"BUG-{i}",
                Created = created.AddSeconds(i)
            }));
            db.SaveChanges();
            using var acting = CoreHub.SessionManager.BeginIdentity(reader.Id);
            var query = new Query<UserNotification>().Where(x => !x.Read).WhereContainsIgnoreCase(x => x.Subject, "bug");
            var table = new NotificationTable();
            var count = typeof(NotificationTable).GetMethod("RetrieveTotal", BindingFlags.Instance | BindingFlags.NonPublic);
            var select = typeof(NotificationTable).GetMethod("SelectNotifications", BindingFlags.Static | BindingFlags.NonPublic);

            // act
            var total = (int)count.Invoke(table, [query, db, null]);
            var page = (IQueryable<UserNotification>)select.Invoke(null, [query.WithPaging(50, 50), db, null]);
            var entries = page.ToList();

            // validation
            Assert.Equal(51, total);
            Assert.Equal("BUG-0", Assert.Single(entries).Subject);
        }

        /// <summary>
        /// Verifies that the unread badge moves with the event column in a custom layout.
        /// </summary>
        [Fact]
        public void CellsFollowTheSavedColumnOrder()
        {
            // arrange
            var notification = new UserNotification { TitleKey = "Created", MessageKey = "Message", Subject = "BUG-1" };
            RestApiTableColumn[] columns = [new() { Id = "subject" }, new() { Id = "event" }, new() { Id = "message" }];
            var build = typeof(NotificationTable).GetMethod("BuildCells", BindingFlags.Static | BindingFlags.NonPublic);

            // act
            var cells = ((IEnumerable<RestApiTableCell>)build.Invoke(null, [notification, columns, null])).ToList();

            // validation
            Assert.Equal(3, cells.Count);
            Assert.Equal("BUG-1", cells[0].Content);
            var title = Assert.IsType<RestApiTableCellChips>(cells[1].Content);
            Assert.Equal("Created", title.Text);
            Assert.Single(title.Chips);
            Assert.Equal("Message", cells[2].Content);
        }
    }
}
