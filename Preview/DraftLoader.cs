using System.Net;
using FluentCMS.Client;
using Site.Articles;
using Site.Cms;

namespace Site.Preview;

public abstract record DraftState;

public sealed record DraftShown(Article Article, IReadOnlyDictionary<Guid, CmsImage> Images, PreviewSession Session, string Address) : DraftState;

public sealed record DraftElsewhere(string Path) : DraftState;

public sealed record DraftExpired : DraftState;

public sealed class DraftLoader(ArticleReader reader)
{
    // Null when the host refuses the token for this entry and locale. Any other failure is thrown.
    public async Task<Article?> ProveAsync(PreviewSession session, CancellationToken cancellationToken)
    {
        try
        {
            return await reader.GetDraftAsync(session.Token, session.Id, session.Locale, cancellationToken);
        }
        catch (FluentCmsProblemException problem) when (IsRefused(problem))
        {
            return null;
        }
    }

    // Called for a request that carries the preview cookie. The draft is that of the cookie's entry, and it is shown only
    // at its own address.
    public async Task<DraftState> LoadAsync(HttpRequest request, string locale, string slug, CancellationToken cancellationToken)
    {
        if (PreviewCookie.Read(request) is not { } session || await ProveAsync(session, cancellationToken) is not { } article)
        {
            return new DraftExpired();
        }

        var address = session.Address(article.Slug);
        if (session.Locale != locale || address != slug)
        {
            return new DraftElsewhere(ArticlePaths.Article(session.Locale, address));
        }

        // A token reads no media asset, so the assets of the body are read apart, with the key: only the public ones show.
        var images = await reader.ReadBodyImagesAsync(article.Body, locale, cancellationToken);
        return new DraftShown(article, images, session, address);
    }

    // The host answers 401 for a token that is invalid or expired, 400 for a request outside its entry, 404 for an entry
    // that is gone.
    private static bool IsRefused(FluentCmsProblemException problem) =>
        problem.Status is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound;
}
