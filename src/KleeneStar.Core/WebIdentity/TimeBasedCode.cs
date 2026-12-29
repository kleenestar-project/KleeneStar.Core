using System;
using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace KleeneStar.Core.WebIdentity
{
    /// <summary>
    /// The time-based one-time codes of an authenticator app (RFC 6238 on RFC 4226), with the
    /// parameters every such app understands: HMAC-SHA1, six digits, a new code every thirty
    /// seconds.
    /// </summary>
    public static class TimeBasedCode
    {
        /// <summary>
        /// The number of digits of a code.
        /// </summary>
        public const int Digits = 6;

        /// <summary>
        /// The number of seconds a code is shown for.
        /// </summary>
        public const int Period = 30;

        /// <summary>
        /// The length of a secret in bytes: the output length of the hash, as RFC 4226
        /// recommends.
        /// </summary>
        public const int SecretLength = 20;

        /// <summary>
        /// How many codes before and after the current one are accepted, for clocks that differ.
        /// </summary>
        public const int Tolerance = 1;

        /// <summary>
        /// The longest address the QR code holds, in bytes: what WebExpress's encoder takes at
        /// the error correction level L the dialog draws it with (version 10). A longer one is
        /// drawn as nothing at all.
        /// </summary>
        public const int MaximumUriLength = 271;

        /// <summary>
        /// The alphabet of Base32 (RFC 4648), the notation authenticator apps take a secret in.
        /// </summary>
        private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

        /// <summary>
        /// Creates a random secret.
        /// </summary>
        /// <returns>The secret.</returns>
        public static byte[] CreateSecret()
        {
            return RandomNumberGenerator.GetBytes(SecretLength);
        }

        /// <summary>
        /// Returns the time step a point in time falls into.
        /// </summary>
        /// <param name="moment">The point in time.</param>
        /// <returns>The number of periods since the epoch.</returns>
        public static long StepOf(DateTimeOffset moment)
        {
            return moment.ToUnixTimeSeconds() / Period;
        }

        /// <summary>
        /// Computes the code of a time step.
        /// </summary>
        /// <param name="secret">The secret.</param>
        /// <param name="step">The time step.</param>
        /// <returns>The code, with leading zeros.</returns>
        public static string Compute(byte[] secret, long step)
        {
            ArgumentNullException.ThrowIfNull(secret);

            Span<byte> counter = stackalloc byte[8];
            BinaryPrimitives.WriteInt64BigEndian(counter, step);

            Span<byte> hash = stackalloc byte[HMACSHA1.HashSizeInBytes];
            HMACSHA1.HashData(secret, counter, hash);

            var offset = hash[^1] & 0x0F;
            var number = BinaryPrimitives.ReadUInt32BigEndian(hash[offset..]) & 0x7FFFFFFF;

            return (number % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Finds the time step an offered code belongs to.
        /// </summary>
        /// <remarks>
        /// Every step of the window is compared, and each in constant time, so the time the
        /// check takes tells nothing about the code.
        /// </remarks>
        /// <param name="secret">The secret.</param>
        /// <param name="code">The offered code.</param>
        /// <param name="moment">The current point in time.</param>
        /// <returns>The time step, or <see langword="null"/> when the code is wrong.</returns>
        public static long? Match(byte[] secret, string code, DateTimeOffset moment)
        {
            if (secret is not { Length: > 0 } || code is not { Length: Digits })
            {
                return null;
            }

            var offered = Encoding.UTF8.GetBytes(code);
            var current = StepOf(moment);
            long? match = null;

            for (var step = current - Tolerance; step <= current + Tolerance; step++)
            {
                if (CryptographicOperations.FixedTimeEquals(offered, Encoding.UTF8.GetBytes(Compute(secret, step))))
                {
                    match = step;
                }
            }

            return match;
        }

        /// <summary>
        /// Writes a secret the way authenticator apps take it.
        /// </summary>
        /// <param name="secret">The secret.</param>
        /// <returns>The secret in Base32, without padding.</returns>
        public static string ToBase32(byte[] secret)
        {
            ArgumentNullException.ThrowIfNull(secret);

            var text = new StringBuilder((secret.Length * 8 + 4) / 5);
            var buffer = 0;
            var bits = 0;

            foreach (var value in secret)
            {
                buffer = (buffer << 8) | value;
                bits += 8;

                while (bits >= 5)
                {
                    bits -= 5;
                    text.Append(Alphabet[(buffer >> bits) & 0x1F]);
                }

                buffer &= (1 << bits) - 1;
            }

            if (bits > 0)
            {
                text.Append(Alphabet[(buffer << (5 - bits)) & 0x1F]);
            }

            return text.ToString();
        }

        /// <summary>
        /// Builds the address an authenticator app reads from the QR code.
        /// </summary>
        /// <remarks>
        /// The names are shortened until the address fits the code
        /// (<see cref="MaximumUriLength"/>); they only label the entry in the app. The issuer
        /// stands in the address twice and is usually the first to give way.
        /// </remarks>
        /// <param name="secret">The secret.</param>
        /// <param name="issuer">The name of the installation.</param>
        /// <param name="account">The name of the account.</param>
        /// <returns>The <c>otpauth</c> address.</returns>
        public static string ToUri(byte[] secret, string issuer, string account)
        {
            // the colon separates issuer and account in the label, so neither may carry one
            issuer = (issuer ?? string.Empty).Replace(":", " ").Trim();
            account = (account ?? string.Empty).Replace(":", " ").Trim();

            while (true)
            {
                var by = Uri.EscapeDataString(issuer);
                var who = Uri.EscapeDataString(account);
                var uri = $"otpauth://totp/{by}:{who}?secret={ToBase32(secret)}&issuer={by}&algorithm=SHA1&digits={Digits}&period={Period}";

                if (uri.Length <= MaximumUriLength || (issuer.Length == 0 && account.Length == 0))
                {
                    return uri;
                }

                if (2 * by.Length >= who.Length)
                {
                    issuer = Shorten(issuer);
                }
                else
                {
                    account = Shorten(account);
                }
            }
        }

        /// <summary>
        /// Takes the last character off a name - a whole one, however many code units it has.
        /// </summary>
        /// <param name="name">The name, not empty.</param>
        /// <returns>The shorter name.</returns>
        private static string Shorten(string name)
        {
            var starts = StringInfo.ParseCombiningCharacters(name);

            return name[..starts[^1]].TrimEnd();
        }
    }
}
