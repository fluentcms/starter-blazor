using System.Net;
using System.Text.Json;
using FluentCMS.Client;
using FluentCMS.Rendering;
using Microsoft.Extensions.Options;
using Site.Cms;
using Site.Infrastructure;
using static Site.Infrastructure.CacheTags;

namespace Site.Articles;

public sealed record ArticleList(IReadOnlyList<Article> Items, bool HasNext);

// References are the paths and images that the body and the author's bio name by id; Translations the article in each other
// locale, with its slug only.
public sealed record ArticleRead(Article Article, bool IsDraft, ResolvedReferences References, IReadOnlyList<Article> Translations);

public sealed record TagRead(Tag Tag, ArticleList Articles);

public sealed record AuthorRead(Author Author, ResolvedReferences References, ArticleList Articles);

// Every read of the host, with the cache tags of what it reads and the relations it populates.
public sealed class ArticleReader(
    FluentCmsClient cms, IPreviewContext preview, RichTextLoader richText, IOptions<RenderingOptions> site, IHttpContextAccessor httpContextAccessor)
{
    public const int PageSize = 10;

    // The types with pages, each of which reads them all.
    private static readonly string[] TypeTags = [TypeTag("article"), TypeTag("author"), TypeTag("tag")];

    public Task<ArticleList> ListAsync(string locale, int page, CancellationToken cancellationToken) =>
        ListAsync(locale, page, filter: null, cancellationToken);

    public async Task<TagRead?> ListByTagAsync(string locale, string slug, int page, CancellationToken cancellationToken)
    {
        PageCache.AddTags(httpContextAccessor.HttpContext, TypeTags);

        if (await GetPublishedAsync<Tag>(TagFields.Slug, slug, new ContentQuery(), cancellationToken) is not { } tag)
        {
            return null;
        }

        PageCache.AddTags(httpContextAccessor.HttpContext, EntryTag("tag", tag.Id));
        return new TagRead(tag, await ListAsync(locale, page, ArticleFields.Tags.Eq(tag.Id), cancellationToken));
    }

    public async Task<AuthorRead?> ListByAuthorAsync(string locale, string slug, int page, CancellationToken cancellationToken)
    {
        PageCache.AddTags(httpContextAccessor.HttpContext, TypeTags);

        var query = new ContentQuery { Populate = [AuthorFields.Avatar.Path] };
        if (await GetPublishedAsync<Author>(AuthorFields.Slug, slug, query, cancellationToken) is not { } author)
        {
            return null;
        }

        PageCache.AddTags(httpContextAccessor.HttpContext, EntryTag("author", author.Id));

        var references = LoadReferencesAsync(locale, [author.Bio], cancellationToken);
        var articles = ListAsync(locale, page, ArticleFields.Author.Eq(author.Id), cancellationToken);
        return new AuthorRead(author, await references, await articles);
    }

    // The draft at the address of the article that the admin previews, the published article otherwise.
    public async Task<ArticleRead?> GetAsync(string locale, string slug, CancellationToken cancellationToken)
    {
        PageCache.AddTags(httpContextAccessor.HttpContext, TypeTags);

        var query = new ContentQuery
        {
            Locale = locale,
            Populate =
            [
                $"{ArticleFields.Author.Path}.{AuthorFields.Avatar.Path}",
                ArticleFields.Tags.Path,
                ArticleFields.Hero.Path,
                ArticleFields.Sections.Path,
            ],
        };
        var draft = await preview.ReadDraftAsync<Article>(query, cancellationToken);
        if ((draft ?? await GetPublishedAsync<Article>(ArticleFields.Slug, slug, query, cancellationToken)) is not { } article)
        {
            return null;
        }

        PageCache.AddTags(httpContextAccessor.HttpContext, EntryTag("article", article.Id));

        var references = LoadReferencesAsync(locale, [article.Body, article.Author?.Entry?.Bio], cancellationToken);
        var translations = ReadTranslationsAsync(article.Id, locale, cancellationToken);
        return new ArticleRead(article, draft is not null, await references, await translations);
    }

    private async Task<ArticleList> ListAsync(string locale, int page, FieldFilter? filter, CancellationToken cancellationToken)
    {
        PageCache.AddTags(httpContextAccessor.HttpContext, TypeTags);

        try
        {
            var result = await cms.ListAsync<Article>(
                new ContentQuery
                {
                    Locale = locale,
                    Filter = filter,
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

    private async Task<ResolvedReferences> LoadReferencesAsync(string locale, JsonElement?[] values, CancellationToken cancellationToken)
    {
        var named = RichTextReferences.Find(values);
        var references = await richText.LoadAsync(named, locale, cancellationToken);
        if (!IsComplete(named, references))
        {
            PageCache.ShortenLifetime(httpContextAccessor.HttpContext);
        }

        return references;
    }

    // RichTextLoader leaves out an image or a link that it could not read, and does not tell a read that failed, which may
    // work in a moment, from a private image or an unpublished entry.
    private static bool IsComplete(RichTextReferences named, ResolvedReferences references) =>
        named.Media.All(id => references.ImageOf(id) is not null)
        && named.Entries.Where(entries => TypeTags.Contains(TypeTag(entries.Key)))
            .All(entries => entries.Value.All(id => references.PathOf(entries.Key, id) is not null));

    private async Task<T?> GetPublishedAsync<T>(TextField field, string slug, ContentQuery query, CancellationToken cancellationToken)
        where T : Entry
    {
        // The client refuses these two as path segments.
        if (slug is "." or "..")
        {
            return null;
        }

        try
        {
            return await cms.GetByAsync<T>(field.Path, slug, query, cancellationToken);
        }
        catch (FluentCmsProblemException problem) when (IsNotFound(problem) || problem.Code == "FCMS2204")
        {
            // FCMS2204: the value from the URL is not shaped like a slug, so no entry can have it.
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
                return ArticlePaths.Article(other, entry) is null ? null : entry;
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
