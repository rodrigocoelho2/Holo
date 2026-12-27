using System.Security.Cryptography;

namespace TcgStockBot.Website.Security;

/// <summary>
/// The headers that tell the browser what a page of Holo may do: only its own scripts, never inside another site's frame.
/// </summary>
internal static class SecurityHeaders
{
    private const string NonceKey = "csp-nonce";

    /// <summary>
    /// The nonce that lets this page's inline scripts run.
    /// </summary>
    /// <param name="context">The request.</param>
    /// <returns>The nonce.</returns>
    public static string Nonce(HttpContext context)
    {
        if (context.Items[NonceKey] is not string nonce)
        {
            nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
            context.Items[NonceKey] = nonce;
        }

        return nonce;
    }

    /// <summary>
    /// Adds the headers to every answer.
    /// </summary>
    /// <param name="app">The app.</param>
    /// <returns>The app.</returns>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) => app.Use(static (context, next) =>
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        headers.ContentSecurityPolicy = Policy(Nonce(context));
        return next(context);
    });

    /// <summary>
    /// The content policy. Product photos come from the stores, a few of them over plain http; the styles set by the script need
    /// 'unsafe-inline'; Discord is where the sign-in form is sent on to.
    /// </summary>
    /// <param name="nonce">The nonce of the inline scripts.</param>
    /// <returns>The header value.</returns>
    internal static string Policy(string nonce) =>
        $"default-src 'self'; script-src 'self' 'nonce-{nonce}'; style-src 'self' 'unsafe-inline'; img-src 'self' data: https: http:; font-src 'self'; "
        + "connect-src 'self'; worker-src 'self'; manifest-src 'self'; object-src 'none'; base-uri 'self'; frame-ancestors 'none'; form-action 'self' https://discord.com";
}
