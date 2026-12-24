using System.Net;
using FluentCMS.Client;
using FluentCMS.Rendering;
using Microsoft.Extensions.Options;
using Site.Cms;
using Site.Infrastructure;
using static Site.Infrastructure.CacheTags;

namespace Site.Articles;

public sealed record ArticleList(IReadOnlyList<Article> Items, bool HasNext);

// References are the paths and images that the body names by id; Translations the article in each other locale, with its
// slug only.
public sealed record ArticleRead(Article Article, bool IsDraft, ResolvedReferences References, IReadOnlyList<Article> Translations);

// Every read of the host, with the cache tags of what it reads and the relations it populates.
public sealed class ArticleReader(
    FluentCmsClient cms, IPreviewContext preview, RichTextLoader richText, IOptions<RenderingOptions> site, IHttpContextAccessor httpContextAccessor)
{
    public const int PageSize = 10;

    private static readonly string[] TypeTags = [TypeTag("article"), TypeTag("author"), TypeTag("tag")];

    public async Task<ArticleList> ListAsync(string locale, int page, CancellationToken cancellationToken)
    {
        PageCache.AddTags(httpContextAccessor.HttpContext, TypeTags);

        try
        {
            var result = await cms.ListAsync<Article>(
                new ContentQuery
                {
                    Locale = locale,
                    Sort = [ArticleFields.PublishedOn.Descending()],
                    Page = page,
                    PageSize = PageSize,
                    Populate = [ArticleFields.Author.Path, ArticleFields.Tags.Path, ArticleFields.Hero.Path],
                },
                cancellationToken);
            return new ArticleList(result.Items, result.NextCursor is not null);
        }
        catch (FluentCmsProblemException problem) when (problem.Code == "FCMS2207" && problem.Errors.Any(error => error.Path == "page"))
        {
            // FCMS2207 on `page`: the page is deeper than the host reads, so it counts as one past the last.
            return new ArticleList([], HasNext: false);
        }
    }

    // The draft at the address of the article that the admin previews, the published article otherwise.
    public async Task<ArticleRead?> GetAsync(string locale, string slug, CancellationToken cancellationToken)
    {
        PageCache.AddTags(httpContextAccessor.HttpContext, TypeTags);

        var query = new ContentQuery
        {
            Locale = locale,
            Populate = [ArticleFields.Author.Path, ArticleFields.Tags.Path, ArticleFields.Hero.Path, ArticleFields.Sections.Path],
        };
        var draft = await preview.ReadDraftAsync<Article>(query, cancellationToken);
        if ((draft ?? await GetPublishedAsync(slug, query, cancellationToken)) is not { } article)
        {
            return null;
        }

        PageCache.AddTags(httpContextAccessor.HttpContext, EntryTag("article", article.Id));

        var named = RichTextReferences.Find(article.Body);
        var references = richText.LoadAsync(named, locale, cancellationToken);
        var translations = ReadTranslationsAsync(article.Id, locale, cancellationToken);
        var read = new ArticleRead(article, draft is not null, await references, await translations);
        if (!IsComplete(named, read.References))
        {
            PageCache.ShortenLifetime(httpContextAccessor.HttpContext);
        }

        return read;
    }

    // RichTextLoader leaves out an image or a link that it could not read, and does not tell a read that failed, which may
    // work in a moment, from a private image or an unpublished article.
    private static bool IsComplete(RichTextReferences named, ResolvedReferences references) =>
        named.Media.All(id => references.ImageOf(id) is not null)
        && (!named.Entries.TryGetValue("article", out var articles) || articles.All(id => references.PathOf("article", id) is not null));

    private async Task<Article?> GetPublishedAsync(string slug, ContentQuery query, CancellationToken cancellationToken)
    {
        // The client refuses these two as path segments.
        if (slug is "." or "..")
        {
            return null;
        }

        try
        {
            return await cms.GetByAsync<Article>(ArticleFields.Slug.Path, slug, query, cancellationToken);
        }
        catch (FluentCmsProblemException problem) when (IsNotFound(problem) || problem.Code == "FCMS2204")
        {
            // FCMS2204: the value from the URL is not shaped like a slug, so no article can have it.
            return null;
        }
    }

    // A slug that fell back to another locale is no translation.
    private async Task<IReadOnlyList<Article>> ReadTranslationsAsync(Guid id, string locale, CancellationToken cancellationToken)
    {
        var read = await Task.WhenAll(site.Value.Locales.Where(other => other != locale).Select(async other =>
        {
            try
            {
                var entry = await cms.GetAsync<Article>(id, new ContentQuery { Locale = other, Fields = [ArticleFields.Slug.Path] }, cancellationToken);
                return string.IsNullOrEmpty(entry.Slug) || entry.Fallbacks?.Slug is not null ? null : entry;
            }
            catch (FluentCmsProblemException problem) when (IsNotFound(problem))
            {
                return null;
            }
        }));
        return [.. read.OfType<Article>()];
    }

    // The code tells a problem of the API from the 404 of a wrong FluentCms:Url, which must show as an error.
    private static bool IsNotFound(FluentCmsProblemException problem) => problem.Status == HttpStatusCode.NotFound && problem.Code is not null;
}
