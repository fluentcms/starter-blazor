using FluentCMS.Client;
using Site.Articles;
using Site.Cms;
using Site.Infrastructure;

namespace Site.Preview;

// The admin opens the template, /api/preview?token=…&id=…&locale=…&slug=…, in its frame for the draft, and the same
// template without `token` for the published page.
public static class PreviewEndpoints
{
    public const string Path = "/api/preview";

    private const string Malformed = "The preview link is malformed.";

    public static IEndpointRouteBuilder MapPreview(this IEndpointRouteBuilder app)
    {
        app.MapGet(Path, StartAsync);
        app.MapGet(Path + "/exit", ExitAsync);
        return app;
    }

    private static async Task<IResult> StartAsync(HttpContext context, DraftLoader drafts, ILoggerFactory loggers)
    {
        context.Response.Headers.CacheControl = "no-store";
        var query = context.Request.Query;
        var locale = query["locale"].ToString();
        if (!query.ContainsKey("token"))
        {
            if (!Locales.IsLocale(locale))
            {
                return Refuse(Malformed, StatusCodes.Status400BadRequest);
            }

            PreviewCookie.End(context.Response);
            var slug = query["slug"].ToString();
            return GoTo(context, PreviewSession.IsSlug(slug) ? ArticlePaths.Article(locale, slug) : ArticlePaths.List(locale), StatusCodes.Status307TemporaryRedirect);
        }

        if (PreviewSession.Parse(query["token"].ToString(), query["id"].ToString(), locale) is not { } session)
        {
            return Refuse(Malformed, StatusCodes.Status400BadRequest);
        }

        Article? article;
        try
        {
            article = await drafts.ProveAsync(session, context.RequestAborted);
        }
        catch (Exception exception) when (!context.RequestAborted.IsCancellationRequested)
        {
            loggers.CreateLogger(typeof(PreviewEndpoints)).LogError("Preview: the token could not be checked against the FluentCMS host: {Cause}.", CauseOf(exception));
            return Refuse("The FluentCMS host could not check the preview. Try again in a moment.", StatusCodes.Status502BadGateway);
        }

        if (article is null)
        {
            return Refuse("The preview token was refused for this entry and locale. Open the preview again from the admin.", StatusCodes.Status401Unauthorized);
        }

        PreviewCookie.Start(context.Response, session);

        // The address comes from the draft the token has just read, not from the `slug` parameter.
        return GoTo(context, ArticlePaths.Article(session.Locale, session.Address(article.Slug)), StatusCodes.Status307TemporaryRedirect);
    }

    // GET, since it is a plain link of the banner inside the admin's frame and only ends the visitor's own preview. It goes
    // to the published article when there is one, otherwise to the list.
    private static async Task<IResult> ExitAsync(HttpContext context, ArticleReader reader)
    {
        context.Response.Headers.CacheControl = "no-store";
        var query = context.Request.Query;
        var locale = query["locale"].ToString();
        var slug = query["slug"].ToString();
        PreviewCookie.End(context.Response);

        var location = ArticlePaths.List(Locales.IsLocale(locale) ? locale : Locales.Default);
        if (Locales.IsLocale(locale) && PreviewSession.IsSlug(slug))
        {
            try
            {
                if (await reader.GetAsync(locale, slug, context.RequestAborted) is not null)
                {
                    location = ArticlePaths.Article(locale, slug);
                }
            }
            catch (Exception) when (!context.RequestAborted.IsCancellationRequested)
            {
            }
        }

        return GoTo(context, location, StatusCodes.Status303SeeOther);
    }

    private static IResult Refuse(string message, int status) =>
        Results.Text(message, "text/plain; charset=utf-8", statusCode: status);

    // A relative Location, so that no Host header can make it absolute; every path here is built from validated values.
    private static IResult GoTo(HttpContext context, string path, int status)
    {
        context.Response.Headers.Location = path;
        return Results.StatusCode(status);
    }

    // What went wrong, for the log: never the token, and never the request's query.
    private static string CauseOf(Exception exception) => exception switch
    {
        FluentCmsProblemException problem => $"the host answered {(int)problem.Status}{(problem.Code is null ? "" : $" ({problem.Code})")}",
        HttpRequestException request => $"{request.GetType().Name}: {request.Message}{(request.HttpRequestError is HttpRequestError.Unknown ? "" : $" ({request.HttpRequestError})")}",
        _ => $"{exception.GetType().Name}: {exception.Message}",
    };
}
