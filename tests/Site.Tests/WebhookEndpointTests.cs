using System.Net;
using Shouldly;
using static Site.Tests.SiteFactory;

namespace Site.Tests;

public class WebhookEndpointTests
{
    private static readonly string Entry = $$"""{ "type": "article", "documentId": "{{StubHost.ArticleId}}" }""";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Answers_404_without_a_secret_and_says_so_once_in_the_log()
    {
        await using var site = new SiteFactory(("FluentCms:WebhookSecret", ""));
        var client = site.Browser();

        (await DeliverAsync(client, Body("content.published", Entry))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DeliverAsync(client, Body("content.published", Entry))).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        site.Log.Lines.Count(line => line.Message.Contains("WebhookSecret", StringComparison.Ordinal)).ShouldBe(1);
    }

    [Fact]
    public async Task Refuses_a_wrong_a_stale_and_a_missing_signature()
    {
        await using var site = new SiteFactory();
        var client = site.Browser();
        var body = Body("content.published", Entry);
        await client.GetAsync("/en/articles", Cancellation);

        (await DeliverAsync(client, body, secret: "another")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await DeliverAsync(client, body, at: DateTimeOffset.UtcNow.AddMinutes(-6))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PostAsync("/api/revalidate", new StringContent(body), Cancellation)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        (await IsCachedAsync(site, client, "/en/articles")).ShouldBeTrue();
    }

    [Theory]
    [InlineData("content.published")]
    [InlineData("content.unpublished")]
    [InlineData("content.trashed")]
    [InlineData("content.restored")]
    [InlineData("content.purged")]
    public async Task Evicts_on_an_event_that_changes_what_is_published(string name) =>
        await DeliveryAsync(Body(name, Entry), evicts: true);

    [Theory]
    [InlineData("content.draft_saved")]
    [InlineData("content.draft_discarded")]
    [InlineData("content.version_restored")]
    [InlineData("content.scheduled")]
    [InlineData("content.schedule_cancelled")]
    [InlineData("content.stage_changed")]
    [InlineData("content.assigned")]
    [InlineData("ping")]
    public async Task Leaves_the_cache_alone_on_another_event(string name) =>
        await DeliveryAsync(Body(name, Entry), evicts: false);

    [Theory]
    [InlineData("media.updated", true)]
    [InlineData("media.replaced", true)]
    [InlineData("media.deleted", true)]
    [InlineData("media.uploaded", false)]
    [InlineData("media.moved", false)]
    public async Task Evicts_on_a_media_event_that_changes_what_a_page_shows(string name, bool evicts) =>
        await DeliveryAsync(Body(name, $$"""{ "assetId": "{{StubHost.ImageId}}", "folderId": null, "fileName": "harbour.png" }"""), evicts);

    [Theory]
    [InlineData("""{ "tags": [], "types": ["article"] }""", true)]
    [InlineData("""{ "tags": [], "types": ["tag"] }""", true)]
    [InlineData("""{ "tags": [], "types": ["author"] }""", true)]
    [InlineData("""{ "tags": ["type:0193a0c2-5f4e-7c1d-9a3b-2b8f6e1d4c72:article"] }""", true)]
    [InlineData("""{ "tags": ["media:0193a0c2-5f4e-7c1d-9a3b-2b8f6e1d4c71"], "types": [] }""", true)]
    [InlineData("""{ "tags": ["media-presets:0193a0c2-5f4e-7c1d-9a3b-2b8f6e1d4c72"], "types": [] }""", true)]
    [InlineData("""{ "tags": ["type:global:media"], "types": ["page"] }""", false)]
    [InlineData("""{ "tags": ["entry:0193a0c2-5f4e-7c1d-9a3b-2b8f6e1d4c70"], "types": [] }""", false)]
    public async Task Evicts_what_a_cache_invalidated_delivery_names(string data, bool evicts) =>
        await DeliveryAsync(Body("cache.invalidated", data), evicts);

    [Fact]
    public async Task Evicts_every_page_and_the_sitemap_past_100_types()
    {
        await using var site = new SiteFactory();

        var answer = await DeliverAsync(
            site.Browser(), Body("cache.invalidated", $$"""{ "types": [{{string.Join(',', Enumerable.Range(0, 101).Select(index => $"\"type{index}\""))}}] }"""));

        (await answer.Content.ReadAsStringAsync(Cancellation)).ShouldBe("""{"revalidated":["*","sitemap"]}""");
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{ "data": {} }""")]
    [InlineData("""{ "event": "content.published", "data": { "type": "article" } }""")]
    [InlineData("""{ "event": "cache.invalidated", "data": {} }""")]
    public async Task Answers_400_to_a_signed_body_it_cannot_use(string body)
    {
        await using var site = new SiteFactory();

        (await DeliverAsync(site.Browser(), body)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private static string Body(string name, string data) => $$"""{ "version": 1, "event": "{{name}}", "data": {{data}} }""";

    private static async Task DeliveryAsync(string body, bool evicts)
    {
        await using var site = new SiteFactory();
        var client = site.Browser();
        string[] pages = ["/en/articles", "/en/articles/hello", "/en/tags/dotnet", "/en/authors/ada"];
        foreach (var page in pages)
        {
            await client.GetAsync(page, Cancellation);
            (await IsCachedAsync(site, client, page)).ShouldBeTrue();
        }

        (await DeliverAsync(client, body)).StatusCode.ShouldBe(HttpStatusCode.OK);

        foreach (var page in pages)
        {
            (await IsCachedAsync(site, client, page)).ShouldBe(!evicts, page);
        }
    }

    private static async Task<bool> IsCachedAsync(SiteFactory site, HttpClient client, string page)
    {
        var before = site.Host.Reads.Count;
        (await client.GetAsync(page, Cancellation)).StatusCode.ShouldBe(HttpStatusCode.OK);
        return site.Host.Reads.Count == before;
    }
}
