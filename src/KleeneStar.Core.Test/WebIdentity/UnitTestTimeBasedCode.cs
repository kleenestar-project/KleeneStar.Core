using KleeneStar.Core.WebIdentity;
using KleeneStar.Core.WebManager;
using Microsoft.Extensions.Configuration;
using System.Text;

namespace KleeneStar.Core.Test.WebIdentity
{
    /// <summary>
    /// Tests the codes of an authenticator app against the vectors of the standards, and the
    /// encryption their secrets are stored with.
    /// </summary>
    public class UnitTestTimeBasedCode
    {
        /// <summary>
        /// The secret of the vectors in RFC 4226 and RFC 6238.
        /// </summary>
        private static readonly byte[] _secret = Encoding.ASCII.GetBytes("12345678901234567890");

        /// <summary>
        /// The vectors of RFC 6238, appendix B (SHA-1), cut to six digits.
        /// </summary>
        [Theory]
        [InlineData(59, "287082")]
        [InlineData(1111111109, "081804")]
        [InlineData(1111111111, "050471")]
        [InlineData(1234567890, "005924")]
        [InlineData(2000000000, "279037")]
        [InlineData(20000000000, "353130")]
        public void Rfc6238(long seconds, string code)
        {
            var moment = DateTimeOffset.FromUnixTimeSeconds(seconds);

            Assert.Equal(code, TimeBasedCode.Compute(_secret, TimeBasedCode.StepOf(moment)));
            Assert.Equal(TimeBasedCode.StepOf(moment), TimeBasedCode.Match(_secret, code, moment));
        }

        /// <summary>
        /// The vectors of RFC 4226, appendix D.
        /// </summary>
        [Fact]
        public void Rfc4226()
        {
            Assert.Equal
            (
                ["755224", "287082", "359152", "969429", "338314", "254676", "287922", "162583", "399871", "520489"],
                Enumerable.Range(0, 10).Select(x => TimeBasedCode.Compute(_secret, x))
            );
        }

        /// <summary>
        /// The code before and after the current one is accepted, one further away is not.
        /// </summary>
        [Theory]
        [InlineData(-2, false)]
        [InlineData(-1, true)]
        [InlineData(0, true)]
        [InlineData(1, true)]
        [InlineData(2, false)]
        public void ToleratesOneStep(int offset, bool accepted)
        {
            var moment = DateTimeOffset.FromUnixTimeSeconds(1234567890);
            var step = TimeBasedCode.StepOf(moment) + offset;

            Assert.Equal(accepted ? step : null, TimeBasedCode.Match(_secret, TimeBasedCode.Compute(_secret, step), moment));
        }

        /// <summary>
        /// What is no code matches nothing.
        /// </summary>
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("00592")]
        [InlineData("0059244")]
        [InlineData("００５９２４")]
        public void RefusesWhatIsNoCode(string code)
        {
            var moment = DateTimeOffset.FromUnixTimeSeconds(1234567890);

            Assert.Null(TimeBasedCode.Match(_secret, code, moment));
            Assert.Null(TimeBasedCode.Match(null, "005924", moment));
        }

        /// <summary>
        /// The secret is written as Base32 (RFC 4648), and the address names installation and
        /// account.
        /// </summary>
        [Fact]
        public void WritesWhatTheAppReads()
        {
            Assert.Equal("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ", TimeBasedCode.ToBase32(_secret));
            Assert.Equal("MZXW6YTB", TimeBasedCode.ToBase32(Encoding.ASCII.GetBytes("fooba")));
            Assert.Equal("MZXW6", TimeBasedCode.ToBase32(Encoding.ASCII.GetBytes("foo")));
            Assert.Equal
            (
                "otpauth://totp/Acme%20%26%20Co:jane%40example.org?secret=GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ&issuer=Acme%20%26%20Co&algorithm=SHA1&digits=6&period=30",
                TimeBasedCode.ToUri(_secret, "Acme & Co", "jane@example.org")
            );
            Assert.StartsWith("otpauth://totp/A%20B:c%20d?", TimeBasedCode.ToUri(_secret, "A:B", "c:d"));
        }

        /// <summary>
        /// The address always fits the QR code: long names are shortened, whole characters at a
        /// time and the same in both places, and the secret stays complete.
        /// </summary>
        [Theory]
        [InlineData("Müller & Söhne Projektverwaltung GmbH", "anna", true)]
        [InlineData("Müller & Söhne Projektverwaltung und Unternehmensberatung GmbH & Co. KG", "anna", false)]
        [InlineData("管理システム管理システム管理システム", "anna", false)]
        [InlineData("🚀🚀🚀🚀🚀🚀🚀🚀🚀🚀🚀🚀", "anna", false)]
        [InlineData("KleeneStar", "maximiliane.musterfrau-schwarzenberger@projektverwaltung.beispielunternehmen.example.org.and.a.domain.that.does.not.end.before.the.address.is.much.too.long.example.org", false)]
        public void AddressFitsTheQrCode(string issuer, string account, bool complete)
        {
            var uri = TimeBasedCode.ToUri(_secret, issuer, account);
            var query = uri[(uri.IndexOf('?') + 1)..].Split('&').Select(x => x.Split('=')).ToDictionary(x => x[0], x => Uri.UnescapeDataString(x[1]));
            var label = uri["otpauth://totp/".Length..uri.IndexOf('?')].Split(':').Select(Uri.UnescapeDataString).ToArray();

            Assert.InRange(uri.Length, 1, TimeBasedCode.MaximumUriLength);
            Assert.True(uri.All(char.IsAscii));
            Assert.Equal(TimeBasedCode.ToBase32(_secret), query["secret"]);
            Assert.Equal(label[0], query["issuer"]);
            Assert.NotEmpty(label[0]);
            Assert.NotEmpty(label[1]);
            Assert.StartsWith(label[0], issuer, StringComparison.Ordinal);
            Assert.StartsWith(label[1], account, StringComparison.Ordinal);
            Assert.Equal(complete, label[0] == issuer && label[1] == account);
            Assert.DoesNotContain('\uFFFD', label[0]);
        }

        /// <summary>
        /// A stored secret is unreadable without the key, for another account, and when changed.
        /// </summary>
        [Fact]
        public void StoredSecretNeedsKeyAndAccount()
        {
            var key = Enumerable.Range(0, 32).Select(x => (byte)x).ToArray();
            var other = Enumerable.Range(1, 32).Select(x => (byte)x).ToArray();
            var account = Guid.NewGuid();
            var stored = SecondFactorSecret.Protect(_secret, account, key);

            Assert.DoesNotContain(Convert.ToBase64String(_secret)[..20], stored);
            Assert.NotEqual(stored, SecondFactorSecret.Protect(_secret, account, key));
            Assert.True(stored.Length <= 256);
            Assert.Equal(_secret, SecondFactorSecret.Unprotect(stored, account, key));
            Assert.Null(SecondFactorSecret.Unprotect(stored, account, other));
            Assert.Null(SecondFactorSecret.Unprotect(stored, account, null));
            Assert.Null(SecondFactorSecret.Unprotect(stored, Guid.NewGuid(), key));
            Assert.Null(SecondFactorSecret.Unprotect(stored[..^8] + "AAAAAAA=", account, key));
            Assert.Null(SecondFactorSecret.Unprotect("v1.no base64", account, key));
            Assert.Null(SecondFactorSecret.Unprotect("v1.", account, key));
            Assert.Null(SecondFactorSecret.Unprotect(null, account, key));
            Assert.Throws<InvalidOperationException>(() => SecondFactorSecret.Protect(_secret, account, null));
        }

        /// <summary>
        /// The key is the signing key unless one of its own is configured; one that is too short
        /// or unreadable is none.
        /// </summary>
        [Fact]
        public void KeyComesFromTheSettings()
        {
            static IConfiguration Configuration(string key, string value) => new ConfigurationBuilder().AddInMemoryCollection([new(key, value)]).Build();

            var own = Convert.ToBase64String(Enumerable.Repeat((byte)1, 32).ToArray());
            var signing = Convert.ToBase64String(Enumerable.Repeat((byte)2, 32).ToArray());
            var server = Configuration("WebExpress:Authentication:SigningKey", signing);

            Assert.Equal(signing, Convert.ToBase64String(SecondFactorSettings.From(null, server).GetKey()));
            Assert.Equal(own, Convert.ToBase64String(SecondFactorSettings.From(Configuration("SecondFactor:SecretKey", own), server).GetKey()));
            Assert.Null(SecondFactorSettings.From(Configuration("SecondFactor:SecretKey", "c2hvcnQ="), server).GetKey());
            Assert.Null(SecondFactorSettings.From(Configuration("SecondFactor:SecretKey", "no key"), server).GetKey());
            Assert.Null(SecondFactorSettings.From(null, null).GetKey());
        }
    }
}
