using TcgStockBot.Website.Security;

namespace TcgStockBot.UnitTest.Website;

/// <summary>
/// The content policy: only Holo's own scripts, and no other site can frame it.
/// </summary>
public sealed class SecurityHeadersTests
{
    [Fact]
    public void Policy_AllowsOnlyOwnScripts_AndNoFrames()
    {
        var policy = SecurityHeaders.Policy("abc");

        Assert.Contains("script-src 'self' 'nonce-abc';", policy);
        Assert.Contains("frame-ancestors 'none'", policy);
        Assert.DoesNotContain("unsafe-eval", policy);
    }
}
