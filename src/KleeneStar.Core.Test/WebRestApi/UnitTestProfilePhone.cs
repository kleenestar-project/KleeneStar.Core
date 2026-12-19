using KleeneStar.Model.Entities;
using System.Reflection;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebUI.WebIcon;
using ProfileEndpoint = global::KleeneStar.Core.WWW.Api._1_.Profile.Index;

namespace KleeneStar.Core.Test.WebRestApi
{
    /// <summary>
    /// Tests how the profile form exchanges international numbers with the identity store.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestProfilePhone
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;

        /// <summary>
        /// Verifies that the edit form receives the calling code exactly once.
        /// </summary>
        /// <param name="prefix">The stored calling code.</param>
        /// <param name="phone">The stored phone number.</param>
        /// <param name="expected">The value expected by the phone control.</param>
        [Theory]
        [InlineData("+49", "151 23456789", "+4915123456789")]
        [InlineData("+49", "030 123456", "+4930123456")]
        [InlineData("+49", "+41 44 123 45 67", "+41441234567")]
        [InlineData("+49", "0041 44 123 45 67", "+41441234567")]
        [InlineData("+49", null, "")]
        public void EditCombinesStoredFields(string prefix, string phone, string expected)
        {
            // arrange
            var identity = new Identity { PhoneCountry = prefix, Phone = phone };
            var retrieve = typeof(ProfileEndpoint).GetMethod("RetrieveForUpdate", Instance, [typeof(IRequest), typeof(Identity)]);

            // act
            var result = (IRestApiCrudResultRetrieve)retrieve.Invoke(new ProfileEndpoint(), [null, identity]);

            // validation
            var fields = Assert.IsAssignableFrom<IDictionary<string, object>>(result.Data);
            Assert.Equal(expected, fields["PhoneNumber"]);
            Assert.Equal(phone, identity.Phone);
            Assert.Equal(prefix, identity.PhoneCountry);
        }

        /// <summary>
        /// Verifies that a submitted number replaces both parts and an unrelated edit preserves them.
        /// </summary>
        /// <param name="submitted">The submitted number or null to omit the field.</param>
        /// <param name="prefix">The expected calling code.</param>
        /// <param name="phone">The expected national number.</param>
        [Theory]
        [InlineData("+351211234567", "+351", "211234567")]
        [InlineData("+14165550123", "+1", "4165550123")]
        [InlineData("", null, null)]
        [InlineData(null, "+49", "151 23456789")]
        public void UpdateKeepsBothPartsInSync(string submitted, string prefix, string phone)
        {
            // arrange
            CoreHubFixture.Initialize(nameof(UpdateKeepsBothPartsInSync) + Guid.NewGuid());
            var identity = new Identity
            {
                Id = Guid.NewGuid(),
                Name = "Owner",
                Email = "owner@kleenestar.test",
                PasswordHash = "$seed$v1$test",
                Avatar = ImageIcon.FromString("https://example.test/avatar.png"),
                PhoneCountry = "+49",
                Phone = "151 23456789"
            };
            CoreHub.IdentityManager.Add(identity);
            var payload = new RestApiCrudFormData { ["location"] = "Berlin" };
            if (submitted is not null)
            {
                payload["phonenumber"] = submitted;
            }

            var update = typeof(ProfileEndpoint).GetMethod("Update", Instance, [typeof(Identity), typeof(RestApiCrudFormData), typeof(IRequest)]);

            // act
            update.Invoke(new ProfileEndpoint(), [identity, payload, null]);

            // validation
            var stored = CoreHub.IdentityManager.GetIdentity(identity.Id);
            Assert.Equal(prefix, stored.PhoneCountry);
            Assert.Equal(phone, stored.Phone);
            Assert.Equal("Berlin", stored.Location);
        }
    }
}
