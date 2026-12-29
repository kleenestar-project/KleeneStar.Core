using System;
using System.Security.Cryptography;
using System.Text;

namespace KleeneStar.Core.WebIdentity
{
    /// <summary>
    /// Encrypts the secrets of authenticator apps for the database, and hashes the recovery
    /// codes.
    /// </summary>
    /// <remarks>
    /// A secret has to be readable to check a code, so it cannot be hashed like a password. It is
    /// encrypted with AES-GCM under a key derived from the installation's key, so a copy of the
    /// database alone yields no codes. The account is bound into the encryption: a secret moved
    /// to another account's row does not decrypt there.
    /// </remarks>
    public static class SecondFactorSecret
    {
        /// <summary>
        /// The version every stored secret starts with.
        /// </summary>
        private const string Version = "v1";

        /// <summary>
        /// The purpose the key is derived for, so it equals no other key of the installation.
        /// </summary>
        private const string Purpose = "kleenestar.core/second-factor/v1";

        /// <summary>
        /// The rounds a recovery code is hashed with. A code has more than fifty random bits, so
        /// the rounds only have to make trying them all out of reach.
        /// </summary>
        private const int HashRounds = 100_000;

        /// <summary>
        /// Encrypts a secret.
        /// </summary>
        /// <param name="secret">The secret.</param>
        /// <param name="identityId">The account it belongs to.</param>
        /// <param name="installationKey">The key of the installation.</param>
        /// <returns>The text to store.</returns>
        /// <exception cref="InvalidOperationException">The installation has no key.</exception>
        public static string Protect(byte[] secret, Guid identityId, byte[] installationKey)
        {
            ArgumentNullException.ThrowIfNull(secret);

            if (installationKey is not { Length: >= 32 })
            {
                throw new InvalidOperationException("A second factor needs WebExpress:Authentication:SigningKey or Plugins:kleenestar.core:SecondFactor:SecretKey with at least 256 bits.");
            }

            var nonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize);
            var tag = new byte[AesGcm.TagByteSizes.MaxSize];
            var cipher = new byte[secret.Length];

            using var aes = new AesGcm(DeriveKey(installationKey), tag.Length);
            aes.Encrypt(nonce, secret, cipher, tag, identityId.ToByteArray());

            return $"{Version}.{Convert.ToBase64String([.. nonce, .. tag, .. cipher])}";
        }

        /// <summary>
        /// Decrypts a stored secret.
        /// </summary>
        /// <param name="text">The stored text.</param>
        /// <param name="identityId">The account it belongs to.</param>
        /// <param name="installationKey">The key of the installation.</param>
        /// <returns>The secret, or <see langword="null"/> when it was encrypted with another key,
        /// for another account, or is damaged.</returns>
        public static byte[] Unprotect(string text, Guid identityId, byte[] installationKey)
        {
            var nonceLength = AesGcm.NonceByteSizes.MaxSize;
            var tagLength = AesGcm.TagByteSizes.MaxSize;

            if (installationKey is not { Length: >= 32 } || text is null || !text.StartsWith(Version + ".", StringComparison.Ordinal))
            {
                return null;
            }

            try
            {
                var data = Convert.FromBase64String(text[(Version.Length + 1)..]);

                if (data.Length <= nonceLength + tagLength)
                {
                    return null;
                }

                var secret = new byte[data.Length - nonceLength - tagLength];

                using var aes = new AesGcm(DeriveKey(installationKey), tagLength);
                aes.Decrypt
                (
                    data.AsSpan(0, nonceLength),
                    data.AsSpan(nonceLength + tagLength),
                    data.AsSpan(nonceLength, tagLength),
                    secret,
                    identityId.ToByteArray()
                );

                return secret;
            }
            catch (Exception ex) when (ex is FormatException or CryptographicException)
            {
                return null;
            }
        }

        /// <summary>
        /// Hashes a recovery code.
        /// </summary>
        /// <param name="code">The code, digits only.</param>
        /// <param name="factorId">The second factor it stands in for, which salts the hash.</param>
        /// <returns>The hash to store.</returns>
        public static string HashRecoveryCode(string code, Guid factorId)
        {
            return Convert.ToHexString(Rfc2898DeriveBytes.Pbkdf2
            (
                Encoding.UTF8.GetBytes(code ?? string.Empty),
                factorId.ToByteArray(),
                HashRounds,
                HashAlgorithmName.SHA256,
                32
            ));
        }

        /// <summary>
        /// Derives the key secrets are encrypted with from the key of the installation.
        /// </summary>
        /// <param name="installationKey">The key of the installation.</param>
        /// <returns>The key.</returns>
        private static byte[] DeriveKey(byte[] installationKey)
        {
            return HKDF.DeriveKey(HashAlgorithmName.SHA256, installationKey, 32, info: Encoding.UTF8.GetBytes(Purpose));
        }
    }
}
