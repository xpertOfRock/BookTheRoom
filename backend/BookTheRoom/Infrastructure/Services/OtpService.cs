using System.Security.Cryptography;
using System.Text;

namespace Infrastructure.Services
{
    /// <summary>
    /// OTP codes stored in the distributed cache (Redis):
    /// - generated with a cryptographic RNG (System.Random is predictable);
    /// - only a salted hash is stored, never the code itself;
    /// - expire after <see cref="Lifetime"/>; at most <see cref="MaxAttempts"/> wrong guesses;
    /// - a new code can be requested once per <see cref="ResendCooldown"/>;
    /// - a valid code is consumed (one-time).
    /// </summary>
    public class OtpService(IDistributedCache cache, TimeProvider timeProvider) : IOtpService
    {
        public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
        public static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
        public const int MaxAttempts = 5;
        private const int CodeLength = 6;

        public async Task<OtpIssueResult> IssueAsync(string key, CancellationToken token = default)
        {
            var now = timeProvider.GetUtcNow();
            var existing = await Read(key, token);

            if (existing is not null)
            {
                var wait = existing.IssuedAt + ResendCooldown - now;
                if (wait > TimeSpan.Zero)
                    return OtpIssueResult.Cooldown((int)Math.Ceiling(wait.TotalSeconds));
            }

            var code = RandomNumberGenerator.GetInt32(0, (int)Math.Pow(10, CodeLength)).ToString($"D{CodeLength}");
            var salt = RandomNumberGenerator.GetBytes(16);

            var entry = new OtpEntry(Convert.ToBase64String(salt), Hash(code, salt), MaxAttempts, now);
            await Write(key, entry, token);

            return OtpIssueResult.Issued(code);
        }

        public async Task<OtpVerifyResult> VerifyAsync(string key, string code, CancellationToken token = default)
        {
            var entry = await Read(key, token);

            if (entry is null) return new OtpVerifyResult(OtpVerifyStatus.Expired);

            if (entry.AttemptsLeft <= 0)
            {
                await cache.RemoveAsync(CacheKey(key), token);
                return new OtpVerifyResult(OtpVerifyStatus.TooManyAttempts);
            }

            var salt = Convert.FromBase64String(entry.Salt);
            var expected = Convert.FromBase64String(entry.Hash);
            var actual = Convert.FromBase64String(Hash((code ?? string.Empty).Trim(), salt));

            if (CryptographicOperations.FixedTimeEquals(expected, actual))
            {
                // One-time: a code that worked can't be replayed.
                await cache.RemoveAsync(CacheKey(key), token);
                return new OtpVerifyResult(OtpVerifyStatus.Valid);
            }

            var attemptsLeft = entry.AttemptsLeft - 1;
            if (attemptsLeft <= 0)
            {
                await cache.RemoveAsync(CacheKey(key), token);
                return new OtpVerifyResult(OtpVerifyStatus.TooManyAttempts);
            }

            await Write(key, entry with { AttemptsLeft = attemptsLeft }, token);
            return new OtpVerifyResult(OtpVerifyStatus.Invalid, attemptsLeft);
        }

        private static string Hash(string code, byte[] salt)
        {
            using var hmac = new HMACSHA256(salt);
            return Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(code)));
        }

        private static string CacheKey(string key) => $"otp:{key}";

        private async Task<OtpEntry?> Read(string key, CancellationToken token)
        {
            var json = await cache.GetStringAsync(CacheKey(key), token);
            return string.IsNullOrEmpty(json) ? null : JsonConvert.DeserializeObject<OtpEntry>(json);
        }

        // The entry lives Lifetime from the moment the code was issued (attempt updates keep that expiry).
        private Task Write(string key, OtpEntry entry, CancellationToken token)
        {
            var expiresAt = entry.IssuedAt + Lifetime;

            // The code expired between reading and writing: a cache rejects expiry in the past.
            if (expiresAt <= timeProvider.GetUtcNow()) return cache.RemoveAsync(CacheKey(key), token);

            return cache.SetStringAsync(
                CacheKey(key),
                JsonConvert.SerializeObject(entry),
                new DistributedCacheEntryOptions { AbsoluteExpiration = expiresAt },
                token);
        }

        private sealed record OtpEntry(string Salt, string Hash, int AttemptsLeft, DateTimeOffset IssuedAt);
    }
}
