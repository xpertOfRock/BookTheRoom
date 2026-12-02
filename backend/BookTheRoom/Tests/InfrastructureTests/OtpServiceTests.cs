using Application.Interfaces;
using Infrastructure.Services;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;

namespace Tests.InfrastructureTests
{
    // OTP codes for password reset, against a real in-memory distributed cache.
    public class OtpServiceTests
    {
        private sealed class FakeTime : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
            public override DateTimeOffset GetUtcNow() => Now;
        }

        private readonly FakeTime _time = new();
        private readonly IDistributedCache _cache =
            new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        private readonly OtpService _otp;

        public OtpServiceTests()
        {
            _otp = new OtpService(_cache, _time);
        }

        [Fact]
        public async Task Issue_ReturnsSixDigitCode_AndStoresOnlyAHash()
        {
            var result = await _otp.IssueAsync("password-reset:A@B.COM");

            Assert.True(result.IsIssued);
            Assert.Matches(@"^\d{6}$", result.Code!);

            var stored = await _cache.GetStringAsync("otp:password-reset:A@B.COM");
            Assert.NotNull(stored);
            Assert.DoesNotContain(result.Code!, stored);
        }

        [Fact]
        public async Task ValidCode_IsAccepted_OnlyOnce()
        {
            var code = (await _otp.IssueAsync("k")).Code!;

            Assert.True((await _otp.VerifyAsync("k", code)).IsValid);
            Assert.Equal(OtpVerifyStatus.Expired, (await _otp.VerifyAsync("k", code)).Status);
        }

        [Fact]
        public async Task WrongCode_ReducesAttempts_ThenLocksTheCode()
        {
            var code = (await _otp.IssueAsync("k")).Code!;
            var wrong = code == "000000" ? "111111" : "000000";

            for (var left = OtpService.MaxAttempts - 1; left > 0; left--)
            {
                var r = await _otp.VerifyAsync("k", wrong);
                Assert.Equal(OtpVerifyStatus.Invalid, r.Status);
                Assert.Equal(left, r.AttemptsLeft);
            }

            Assert.Equal(OtpVerifyStatus.TooManyAttempts, (await _otp.VerifyAsync("k", wrong)).Status);
            // Even the right code doesn't work after the limit: a new one must be requested.
            Assert.False((await _otp.VerifyAsync("k", code)).IsValid);
        }

        [Fact]
        public async Task NewCode_CanOnlyBeRequestedAfterCooldown()
        {
            var first = await _otp.IssueAsync("k");

            _time.Now += TimeSpan.FromSeconds(10);
            var tooSoon = await _otp.IssueAsync("k");
            Assert.False(tooSoon.IsIssued);
            Assert.InRange(tooSoon.RetryAfterSeconds, 49, 50);

            _time.Now += OtpService.ResendCooldown;
            var again = await _otp.IssueAsync("k");
            Assert.True(again.IsIssued);

            // Requesting a new code invalidates the previous one (unless they happen to match).
            if (again.Code != first.Code)
                Assert.False((await _otp.VerifyAsync("k", first.Code!)).IsValid);
        }

        [Fact]
        public async Task CodeIsTrimmed_AndKeysAreIndependent()
        {
            var a = (await _otp.IssueAsync("a")).Code!;
            await _otp.IssueAsync("b");

            Assert.True((await _otp.VerifyAsync("a", $" {a} ")).IsValid);
            Assert.Equal(OtpVerifyStatus.Expired, (await _otp.VerifyAsync("c", a)).Status);
        }

        [Fact]
        public async Task Verify_WhenCodeExpiresMidway_DoesNotThrow()
        {
            var code = (await _otp.IssueAsync("k")).Code!;
            var wrong = code == "000000" ? "111111" : "000000";

            // The stored entry is still readable, but its lifetime is over on our clock.
            _time.Now += OtpService.Lifetime + TimeSpan.FromSeconds(1);

            var result = await _otp.VerifyAsync("k", wrong);

            Assert.False(result.IsValid);
        }
    }
}
