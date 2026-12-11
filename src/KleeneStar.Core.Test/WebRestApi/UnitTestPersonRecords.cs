using KleeneStar.Model.Entities;
using System.Text.Json;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebCore.WebUri;
using CommentUsersApi = global::KleeneStar.Core.WWW.Api._1_.CommentUsers.Index;
using UserFieldApi = global::KleeneStar.Core.WWW.Api._1_.UserField._objectkey_.Index;

namespace KleeneStar.Core.Test.WebRestApi
{
    /// <summary>
    /// Provides unit tests for the person records the avatars are drawn from: the authors of
    /// the comment thread (<c>/api/1/commentusers</c>) and the person of a user field
    /// (<c>/api/1/userfield/{objectkey}</c>). Both name people by display name, so both have to
    /// find the account of that name for its portrait and stand a name of no account in with
    /// its initials.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestPersonRecords
    {
        /// <summary>
        /// Adds an active account, with a portrait when one is given.
        /// </summary>
        /// <param name="name">The display name.</param>
        /// <param name="avatar">The address of the portrait, or <see langword="null"/>.</param>
        /// <returns>The account.</returns>
        private static Identity AddAccount(string name, string avatar = null)
        {
            var identity = new Identity
            {
                Id = Guid.NewGuid(),
                Name = name,
                Email = $"{Guid.NewGuid():N}@kleenestar.test",
                PasswordHash = "$seed$v1$test",
                State = IdentityState.Active,
                Avatar = avatar is null ? null : new ImageIcon(new UriEndpoint(avatar))
            };

            CoreHub.IdentityManager.Add(identity);

            return identity;
        }

        /// <summary>
        /// Verifies that an author with an account is answered with the account's portrait
        /// under the name asked for, and an author of no account with the initials of first
        /// and last name and no picture.
        /// </summary>
        [Fact]
        public void CommentUsers_ResolvesPortraitsByName()
        {
            CoreHubFixture.Initialize(nameof(CommentUsers_ResolvesPortraitsByName));
            AddAccount("Isabel Costa", "/avatars/isabel.png");

            var json = JsonSerializer.Serialize(CommentUsersApi.Resolve(["isabel costa", "Owen van Dijk"]), new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            var records = JsonDocument.Parse(json).RootElement;

            Assert.Equal(2, records.GetArrayLength());

            var isabel = records[0];
            Assert.Equal("isabel costa", isabel.GetProperty("id").GetString());
            Assert.EndsWith("/avatars/isabel.png", isabel.GetProperty("image").GetString());

            var owen = records[1];
            Assert.Equal("Owen van Dijk", owen.GetProperty("id").GetString());
            Assert.Equal("OD", owen.GetProperty("initials").GetString());
            Assert.Equal(JsonValueKind.Null, owen.GetProperty("image").ValueKind);
        }

        /// <summary>
        /// Verifies that the stored name of a user field is shown as the account of that name,
        /// with its portrait, and that the row is empty for an empty field.
        /// </summary>
        [Fact]
        public void UserField_MapsTheStoredNameToTheAccount()
        {
            CoreHubFixture.Initialize(nameof(UserField_MapsTheStoredNameToTheAccount));
            var isabel = AddAccount("Isabel Costa", "/avatars/isabel.png");

            var item = UserFieldApi.ToItem(" Isabel Costa ");

            Assert.NotNull(item);
            Assert.Equal(isabel.Id.ToString(), item.Id);
            Assert.Equal("Isabel Costa", item.Name);
            Assert.EndsWith("/avatars/isabel.png", item.Image);

            Assert.Null(UserFieldApi.ToItem(null));
            Assert.Null(UserFieldApi.ToItem("  "));
        }

        /// <summary>
        /// Verifies that a stored name of no account is still shown, as the name with its
        /// initials, rather than dropped.
        /// </summary>
        [Fact]
        public void UserField_KeepsANameOfNoAccount()
        {
            CoreHubFixture.Initialize(nameof(UserField_KeepsANameOfNoAccount));

            var item = UserFieldApi.ToItem("Owen van Dijk");

            Assert.NotNull(item);
            Assert.Equal("Owen van Dijk", item.Name);
            Assert.Equal("OD", item.Initials);
            Assert.Null(item.Image);
        }
    }
}
