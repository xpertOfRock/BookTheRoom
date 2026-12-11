using System.Security.Cryptography;
using System.Text;
using Application.Assistant;
using Application.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.Ai
{
    public class AssistantSecurity : IAssistantSecurity
    {
        public const int MinOperatorKeyLength = 64;
        private const int MaxKeyLength = 512;

        // Derived from the JWT key, so there is no other secret to keep; a different purpose gives a different key.
        private readonly byte[] _signingKey;
        // Only the hash is kept: equal lengths make the comparison take the same time whatever the guess.
        private readonly byte[]? _operatorKeyHash;

        public AssistantSecurity(IOptions<JwtSettings> jwt, IOptions<ClaudeSettings> claude, ILogger<AssistantSecurity> logger)
        {
            if (string.IsNullOrEmpty(jwt.Value.Key)) throw new InvalidOperationException("Jwt:Key is not configured.");

            _signingKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(jwt.Value.Key), 32, info: Encoding.UTF8.GetBytes("assistant-answers"));

            var operatorKey = claude.Value.OperatorKey?.Trim();
            if (string.IsNullOrEmpty(operatorKey)) return;

            if (operatorKey.Length < MinOperatorKeyLength || operatorKey.Length > MaxKeyLength)
            {
                logger.LogWarning("Claude:OperatorKey must be {Min} to {Max} characters long; the operator mode is switched off.", MinOperatorKeyLength, MaxKeyLength);
                return;
            }

            _operatorKeyHash = SHA256.HashData(Encoding.UTF8.GetBytes(operatorKey));
        }

        public string Sign(string answer) => Convert.ToBase64String(HMACSHA256.HashData(_signingKey, Encoding.UTF8.GetBytes(answer)));

        public bool IsSigned(string answer, string? signature)
        {
            if (string.IsNullOrEmpty(signature)) return false;

            var expected = HMACSHA256.HashData(_signingKey, Encoding.UTF8.GetBytes(answer));
            var actual = new byte[expected.Length + 1];

            return Convert.TryFromBase64String(signature, actual, out var length) && length == expected.Length &&
                   CryptographicOperations.FixedTimeEquals(actual.AsSpan(0, length), expected);
        }

        public bool IsOperator(string? key) =>
            _operatorKeyHash is not null && key is { Length: > 0 and <= MaxKeyLength } &&
            CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(key.Trim())), _operatorKeyHash);
    }
}
