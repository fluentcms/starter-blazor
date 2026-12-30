using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Shouldly;

namespace Site.Tests;

public partial class PageTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("fr")]
    [InlineData("fr-CA")]
    public async Task The_interface_is_in_the_language_of_the_page(string locale)
    {
        await using var site = new SiteFactory();
        site.Host.HasNext = true;
        var client = site.Browser();

        var list = await TextAsync(client, $"/{locale}/articles/page/2");
        list.ShouldContain($"<html lang=\"{locale}\">");
        list.ShouldContain("aria-label=\"Langue\"");
        list.ShouldContain(">Précédent</a>");
        list.ShouldContain(">Suivant</a>");
        list.ShouldContain("<span>Actualités</span>");
        list.ShouldContain("Contenu fourni par");

        site.Host.NoArticles = true;
        (await TextAsync(client, $"/{locale}/articles")).ShouldContain("Aucun article pour le moment.");
    }

    [Theory]
    [InlineData("/fr/articles/unknown", "fr", "Page introuvable", "Voir les articles")]
    [InlineData("/fr/missing/below", "fr", "Page introuvable", "Voir les articles")]
    [InlineData("/fr", "fr", "Page introuvable", "Voir les articles")]
    [InlineData("/en/tags/unknown", "en", "Page not found", "Go to the articles")]
    [InlineData("/missing", "en", "Page not found", "Go to the articles")]
    public async Task The_page_not_found_is_in_the_locale_of_its_path(string path, string locale, string title, string link)
    {
        await using var site = new SiteFactory();

        var answer = await site.Browser().GetAsync(path, Cancellation);

        answer.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var page = WebUtility.HtmlDecode(await answer.Content.ReadAsStringAsync(Cancellation));
        page.ShouldContain($"<html lang=\"{locale}\">");
        page.ShouldContain($"<title>{title} | FluentCMS Blazor starter</title>");
        page.ShouldContain($"<a href=\"/{locale}/articles\" class=\"text-blue-700 underline\">{link}</a>");
    }

    [Fact]
    public async Task The_error_page_is_in_the_locale_of_its_path()
    {
        await using var site = new SiteFactory();
        site.Host.Down = true;

        var answer = await site.Browser().GetAsync("/fr/articles", Cancellation);

        answer.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        var page = WebUtility.HtmlDecode(await answer.Content.ReadAsStringAsync(Cancellation));
        page.ShouldContain("<html lang=\"fr\">");
        page.ShouldContain("Une erreur est survenue");
    }

    [Fact]
    public async Task A_locale_without_texts_has_those_of_the_default_locale()
    {
        await using var site = new SiteFactory(("FluentCms:Rendering:Locales:0", "fr"), ("FluentCms:Rendering:Locales:1", "de"));

        (await TextAsync(site.Browser(), "/de/articles")).ShouldContain("aria-label=\"Langue\"");
    }

    [Theory]
    [InlineData("UTC", "en", "Wednesday, December 2, 2026")]
    [InlineData("America/New_York", "en", "Tuesday, December 1, 2026")]
    [InlineData("America/New_York", "fr", "mardi 1 décembre 2026")]
    public async Task The_publish_date_is_the_day_in_the_time_zone_of_the_site(string zone, string locale, string day)
    {
        await using var site = new SiteFactory(("Site:TimeZone", zone));

        (await TextAsync(site.Browser(), $"/{locale}/articles/hello")).ShouldContain($"<time datetime=\"2026-12-02T04:30:00.0000000Z\">{day}</time>");
    }

    [Theory]
    [InlineData("/articles", "article-list")]
    [InlineData("/tags/dotnet", "tag")]
    [InlineData("/authors/ada", "author")]
    public async Task The_first_page_of_a_list_links_to_the_other_locales(string path, string type)
    {
        await using var site = new SiteFactory();
        site.Host.HasNext = true;
        var client = site.Browser();

        var first = await TextAsync(client, $"/fr{path}");
        first.ShouldContain($"<link rel=\"canonical\" href=\"https://site.example.test/fr{path}\"");
        Alternates(first).ShouldBe(
            [
                ("en", $"https://site.example.test/en{path}"),
                ("fr", $"https://site.example.test/fr{path}"),
                ("fr-CA", $"https://site.example.test/fr-CA{path}"),
                ("x-default", $"https://site.example.test/en{path}"),
            ],
            type);

        var second = await TextAsync(client, $"/fr{path}/page/2");
        second.ShouldContain($"<link rel=\"canonical\" href=\"https://site.example.test/fr{path}/page/2\"");
        second.ShouldContain($"<a href=\"/fr{path}\" rel=\"prev\"");
        second.ShouldContain($"<a href=\"/fr{path}/page/3\" rel=\"next\"");
        Alternates(second).ShouldBeEmpty(type);
    }

    [Theory]
    [InlineData("/en/tags/dotnet", "Articles tagged dotnet", "filter[tags]", "tag")]
    [InlineData("/en/authors/ada", "Ada", "filter[author]", "author")]
    public async Task A_tag_and_an_author_have_a_page_with_their_articles(string path, string title, string filter, string type)
    {
        await using var site = new SiteFactory();

        var page = await TextAsync(site.Browser(), path);

        page.ShouldContain($"<title>{title} | FluentCMS Blazor starter</title>");
        page.ShouldContain("<a href=\"/en/articles/hello\"");
        var id = type == "tag" ? StubHost.TagId : StubHost.AuthorId;
        site.Host.Reads.ShouldContain(read => read.Contains($"/article?", StringComparison.Ordinal) && read.Contains($"{filter}[eq]={id}", StringComparison.Ordinal));
        site.Cache.ShouldHaveSingleItem().Tags.ShouldBe(["fluentcms:all", "article", "author", "tag", $"entry:{id}"], ignoreOrder: true);
    }

    [Theory]
    [InlineData("/en/tags/unknown")]
    [InlineData("/en/authors/unknown")]
    [InlineData("/de/tags/dotnet")]
    [InlineData("/en/tags/dotnet/page/1")]
    public async Task A_tag_or_an_author_that_does_not_exist_is_not_found(string path)
    {
        await using var site = new SiteFactory();

        (await site.Browser().GetAsync(path, Cancellation)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        site.Cache.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_article_shows_its_category_video_author_and_tags()
    {
        await using var site = new SiteFactory();

        var page = await TextAsync(site.Browser(), "/en/articles/hello");

        page.ShouldContain("<span>News</span>");
        page.ShouldContain("<a href=\"https://video.example.test/watch?v=1&t=2\" class=\"text-blue-700 underline\">Watch the video</a>");
        page.ShouldContain("Writes about harbours.");
        page.ShouldContain("rounded-full object-cover");
        page.ShouldContain("<a href=\"/en/authors/ada\"");
        page.ShouldContain("<a href=\"/en/tags/dotnet\"");
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,x")]
    [InlineData("/watch")]
    [InlineData("")]
    public async Task A_video_that_is_no_web_address_is_no_link(string address)
    {
        await using var site = new SiteFactory();
        site.Host.VideoUrl = address;

        (await TextAsync(site.Browser(), "/en/articles/hello")).ShouldNotContain("Watch the video");
    }

    [Fact]
    public async Task The_list_does_not_link_an_article_without_a_slug_of_its_own()
    {
        await using var site = new SiteFactory();
        site.Host.WithoutSlug = "fr";
        var client = site.Browser();

        (await TextAsync(client, "/en/articles")).ShouldContain("href=\"/en/articles/hello\"");
        var page = await TextAsync(client, "/fr/articles");
        page.ShouldContain("Hello");
        page.ShouldNotContain("href=\"/fr/articles/hello\"");
    }

    [Fact]
    public async Task An_article_has_structured_data_that_its_content_cannot_close()
    {
        await using var site = new SiteFactory();
        site.Host.Title = "</script><script>alert('1')</script> & <!-- more";

        var page = await site.Browser().GetStringAsync("/fr/articles/hello", Cancellation);

        var script = JsonLd().Matches(page).ShouldHaveSingleItem().Groups[1].Value;
        script.ShouldNotContain("<");
        using var document = JsonDocument.Parse(script);
        var data = document.RootElement;
        data.GetProperty("@type").GetString().ShouldBe("Article");
        data.GetProperty("headline").GetString().ShouldBe(site.Host.Title);
        data.GetProperty("inLanguage").GetString().ShouldBe("fr");
        data.GetProperty("url").GetString().ShouldBe("https://site.example.test/fr/articles/hello");
        data.GetProperty("image").GetString().ShouldBe($"https://cms.example.test/media/{StubHost.ImageId}/original/harbour.png");
        data.GetProperty("datePublished").GetDateTimeOffset().ShouldBe(new DateTimeOffset(2026, 12, 2, 4, 30, 0, TimeSpan.Zero));
        data.GetProperty("author").GetProperty("url").GetString().ShouldBe("https://site.example.test/fr/authors/ada");
        data.TryGetProperty("description", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task The_sitemap_lists_articles_tags_and_authors()
    {
        await using var site = new SiteFactory();

        var sitemap = await site.Browser().GetStringAsync("/sitemap.xml", Cancellation);

        foreach (var path in new[] { "/en/articles/hello", "/fr/tags/dotnet", "/fr-CA/authors/ada" })
        {
            sitemap.ShouldContain($"<loc>https://site.example.test{path}</loc>");
        }

        sitemap.ShouldNotContain("/articles</loc>");
        site.Cache.ShouldContain(stored => stored.Tags.Contains("tag") && stored.Tags.Contains("author") && stored.Tags.Contains("sitemap"));
    }

    private static async Task<string> TextAsync(HttpClient client, string path) =>
        WebUtility.HtmlDecode(await client.GetStringAsync(path, Cancellation));

    private static List<(string, string)> Alternates(string page) =>
        [.. Alternate().Matches(page).Select(match => (match.Groups[1].Value, match.Groups[2].Value))];

    [GeneratedRegex("<link rel=\"alternate\" hreflang=\"([^\"]+)\" href=\"([^\"]+)\"")]
    private static partial Regex Alternate();

    [GeneratedRegex("<script type=\"application/ld\\+json\">(.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex JsonLd();
}
