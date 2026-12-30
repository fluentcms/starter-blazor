using System.Net;
using Shouldly;
using Site.Infrastructure;

namespace Site.Tests;

public class PageCacheTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Stores_a_page_for_an_hour_under_the_tags_of_what_it_reads()
    {
        await using var site = new SiteFactory();
        var client = site.Browser();

        var first = await client.GetStringAsync("/en/articles/hello", Cancellation);
        var reads = site.Host.Reads.Count;
        var second = await client.GetStringAsync("/en/articles/hello?utm_source=test", Cancellation);

        first.ShouldContain($"/media/{StubHost.ImageId}/original/harbour.png");
        first.ShouldContain("href=\"/en/articles/hello\"");
        second.ShouldBe(first);
        site.Host.Reads.Count.ShouldBe(reads);
        var stored = site.Cache.ShouldHaveSingleItem();
        stored.Lifetime.ShouldBe(PageCache.Lifetime);
        stored.Tags.ShouldBe(["fluentcms:all", "article", "author", "tag", $"entry:{StubHost.ArticleId}"], ignoreOrder: true);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Stores_an_article_without_its_image_or_links_for_a_minute(bool mediaDown, bool linksDown)
    {
        await using var site = new SiteFactory();
        site.Host.MediaDown = mediaDown;
        site.Host.LinksDown = linksDown;

        (await site.Browser().GetAsync("/en/articles/hello", Cancellation)).StatusCode.ShouldBe(HttpStatusCode.OK);

        site.Cache.ShouldHaveSingleItem().Lifetime.ShouldBe(PageCache.IncompleteLifetime);
    }

    [Theory]
    [InlineData("/en/articles/unknown")]
    [InlineData("/de/articles")]
    public async Task Does_not_store_a_page_not_found(string path)
    {
        await using var site = new SiteFactory();

        (await site.Browser().GetAsync(path, Cancellation)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        site.Cache.ShouldBeEmpty();
    }

    [Fact]
    public async Task Shows_a_changed_alternative_text_after_the_delivery()
    {
        await using var site = new SiteFactory();
        var client = site.Browser();
        await client.GetAsync("/en/articles/hello", Cancellation);
        site.Host.Alt = "A lighthouse";
        (await client.GetStringAsync("/en/articles/hello", Cancellation)).ShouldContain("A harbour");

        await SiteFactory.DeliverAsync(client, $$"""{ "event": "cache.invalidated", "data": { "tags": ["media:{{StubHost.ImageId}}"], "types": [] } }""");

        (await client.GetStringAsync("/en/articles/hello", Cancellation)).ShouldContain("A lighthouse");
    }
}
