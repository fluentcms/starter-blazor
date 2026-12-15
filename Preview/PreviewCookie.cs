namespace Site.Preview;

// The admin frames the site from another site: only SameSite=None reaches the frame, and Partitioned (CHIPS) keeps the
// cookie where third-party cookies are blocked. Both need Secure, which browsers take from http://localhost too.
public static class PreviewCookie
{
    public static bool IsPresent(HttpRequest request) => request.Cookies.ContainsKey(PreviewSession.CookieName);

    public static PreviewSession? Read(HttpRequest request) =>
        PreviewSession.FromCookie(request.Cookies[PreviewSession.CookieName]);

    public static void Start(HttpResponse response, PreviewSession session) =>
        response.Cookies.Append(PreviewSession.CookieName, session.ToCookie(), Options(session.Lifetime(DateTimeOffset.UtcNow)));

    // Expired with the attributes it was set with, since a partitioned cookie is deleted only so.
    public static void End(HttpResponse response) =>
        response.Cookies.Append(PreviewSession.CookieName, "", Options(null));

    private static CookieOptions Options(TimeSpan? maxAge)
    {
        var options = new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.None,
            Path = "/",
        };

        // CookieOptions has no property for it in .NET 10.
        options.Extensions.Add("Partitioned");
        if (maxAge is { } lifetime)
        {
            options.MaxAge = lifetime;
        }
        else
        {
            options.Expires = DateTimeOffset.UnixEpoch;
        }

        return options;
    }
}
