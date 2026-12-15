using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FluentCMS.Client;
using Site.Cms;
using Site.Infrastructure;
using static Site.Infrastructure.CacheTags;

namespace Site.Articles;

public sealed record ArticleList(IReadOnlyList<Article> Items, bool HasNext);

// Images are those of the media nodes of the body, by asset id; Alternates the slug of the article in each other locale.
public sealed record ArticleRead(Article Article, IReadOnlyDictionary<Guid, CmsImage> Images, IReadOnlyDictionary<string, string> Alternates);

// Every read of the host, with the cache tags of what it reads and the relations it populates.
public sealed class ArticleReader(FluentCmsClient cms, CmsMedia media, IHttpContextAccessor httpContextAccessor, IHttpClientFactory httpClientFactory)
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

    public async Task<ArticleRead?> GetAsync(string locale, string slug, CancellationToken cancellationToken)
    {
        PageCache.AddTags(httpContextAccessor.HttpContext, TypeTags);

        // The client refuses these two as path segments.
        if (slug is "." or "..")
        {
            return null;
        }

        Article article;
        try
        {
            article = await cms.GetByAsync<Article>(
                ArticleFields.Slug.Path,
                slug,
                new ContentQuery
                {
                    Locale = locale,
                    Populate = [ArticleFields.Author.Path, ArticleFields.Tags.Path, ArticleFields.Hero.Path, ArticleFields.Sections.Path],
                },
                cancellationToken);
        }
        catch (FluentCmsProblemException problem) when (IsNotFound(problem) || problem.Code == "FCMS2204")
        {
            // FCMS2204: the value from the URL is not shaped like a slug, so no article can have it.
            return null;
        }

        PageCache.AddTags(httpContextAccessor.HttpContext, EntryTag("article", article.Id));

        var images = ReadBodyImagesAsync(article.Body, locale, cancellationToken);
        var alternates = ReadAlternatesAsync(article.Id, locale, cancellationToken);
        return new ArticleRead(article, await images, await alternates);
    }

    // A preview token reads the draft of its one entry and locale, on a client without the key: the host refuses a request
    // that carries both. Not cached, so it adds no tag.
    public async Task<Article> GetDraftAsync(string token, Guid id, string locale, CancellationToken cancellationToken)
    {
        using var http = httpClientFactory.CreateClient(FluentCmsServiceCollectionExtensions.PreviewClient);
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Preview", token);
        return await new FluentCmsClient(http).GetAsync<Article>(
            id,
            new ContentQuery
            {
                Locale = locale,
                Status = QueryStatus.Draft,
                Populate = [ArticleFields.Author.Path, ArticleFields.Tags.Path, ArticleFields.Hero.Path, ArticleFields.Sections.Path],
            },
            cancellationToken);
    }

    // A media node of rich text holds only the id of its asset, so each asset is read for its URL, with the key.
    public async Task<IReadOnlyDictionary<Guid, CmsImage>> ReadBodyImagesAsync(JsonElement? body, string locale, CancellationToken cancellationToken)
    {
        HashSet<Guid> ids = [];
        if (body is { ValueKind: JsonValueKind.Object } root)
        {
            CollectMediaIds(root, ids);
        }

        var read = await Task.WhenAll(ids.Select(async id =>
        {
            try
            {
                var asset = await cms.GetAsync<MediaAsset>("media", id, new ContentQuery { Locale = locale }, cancellationToken);
                return (Id: id, Image: media.ToImage(asset));
            }
            catch (FluentCmsProblemException problem) when (problem.Status is HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
            {
                // A private asset is not delivered to the key.
                return (Id: id, Image: null);
            }
        }));
        return read.Where(item => item.Image is not null).ToDictionary(item => item.Id, item => item.Image!);
    }

    private static void CollectMediaIds(JsonElement node, HashSet<Guid> ids)
    {
        if (node.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String && type.GetString() == "media"
            && node.TryGetProperty("attrs", out var attrs) && attrs.ValueKind == JsonValueKind.Object
            && attrs.TryGetProperty("mediaId", out var mediaId) && mediaId.ValueKind == JsonValueKind.String
            && Guid.TryParse(mediaId.GetString(), out var id))
        {
            ids.Add(id);
        }

        if (node.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in content.EnumerateArray().Where(child => child.ValueKind == JsonValueKind.Object))
            {
                CollectMediaIds(child, ids);
            }
        }
    }

    // A slug that fell back to another locale is no translation.
    private async Task<IReadOnlyDictionary<string, string>> ReadAlternatesAsync(Guid id, string locale, CancellationToken cancellationToken)
    {
        var read = await Task.WhenAll(Locales.All.Where(other => other != locale).Select(async other =>
        {
            try
            {
                var entry = await cms.GetAsync<Article>(id, new ContentQuery { Locale = other, Fields = [ArticleFields.Slug.Path] }, cancellationToken);
                return (Locale: other, Slug: string.IsNullOrEmpty(entry.Slug) || entry.Fallbacks?.Slug is not null ? null : entry.Slug);
            }
            catch (FluentCmsProblemException problem) when (IsNotFound(problem))
            {
                return (Locale: other, Slug: null);
            }
        }));
        return read.Where(item => item.Slug is not null).ToDictionary(item => item.Locale, item => item.Slug!);
    }

    // The code tells a problem of the API from the 404 of a wrong FluentCms:Url, which must show as an error.
    private static bool IsNotFound(FluentCmsProblemException problem) => problem.Status == HttpStatusCode.NotFound && problem.Code is not null;
}
