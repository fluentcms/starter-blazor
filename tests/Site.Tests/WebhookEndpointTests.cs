using System.Net;
using Shouldly;
using static Site.Tests.SiteFactory;

namespace Site.Tests;

// The endpoint is of FluentCMS.Rendering, which tests it. These tests cover its address and secret on this site, and the
// tags of the pages, which have to be the names it evicts.
public class WebhookEndpointTests
{
    private static readonly string[] Pages = ["/en/articles", "/en/articles/hello", "/en/tags/dotnet", "/en/authors/ada"];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Answers_404_without_a_secret_and_names_the_setting_in_the_log()
    {
        await using var site = new SiteFactory(("FluentCms:Rendering:Webhook:Secret", ""));

        (await DeliverAsync(site.Browser(), Body("ping", "{}"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        site.Log.Lines.ShouldContain(line => line.Message.Contains("FluentCms:Rendering:Webhook:Secret", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Refuses_a_wrong_signature()
    {
        await using var site = new SiteFactory();
        var client = site.Browser();
        await client.GetAsync("/en/articles", Cancellation);

        (await DeliverAsync(client, Published("article", StubHost.ArticleId), secret: "another")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        (await IsCachedAsync(site, client, "/en/articles")).ShouldBeTrue();
    }

    [Theory]
    [InlineData("article")]
    [InlineData("tag")]
    [InlineData("author")]
    public async Task Evicts_every_page_and_the_sitemap_on_a_change_of_a_type_they_read(string type)
    {
        await EvictsAsync(Published(type, Guid.NewGuid()), [.. Pages, "/sitemap.xml"]);
        await EvictsAsync(Body("cache.invalidated", $$"""{ "tags": [], "types": ["{{type}}"] }"""), [.. Pages, "/sitemap.xml"]);
    }

    [Theory]
    [InlineData("""{ "tags": ["entry:0193a0c2-5f4e-7c1d-9a3b-2b8f6e1d4c70"], "types": [] }""", "/en/articles/hello")]
    [InlineData("""{ "tags": ["entry:0193a0c2-5f4e-7c1d-9a3b-2b8f6e1d4c74"], "types": [] }""", "/en/tags/dotnet")]
    [InlineData("""{ "tags": ["entry:0193a0c2-5f4e-7c1d-9a3b-2b8f6e1d4c73"], "types": [] }""", "/en/authors/ada")]
    public async Task Evicts_the_page_of_an_entry_that_a_delivery_names_alone(string data, string page) =>
        await EvictsAsync(Body("cache.invalidated", data), page);

    [Theory]
    [InlineData("media.replaced", """{ "assetId": "0193a0c2-5f4e-7c1d-9a3b-2b8f6e1d4c71", "folderId": null, "fileName": "harbour.png" }""")]
    [InlineData("cache.invalidated", """{ "tags": ["media:0193a0c2-5f4e-7c1d-9a3b-2b8f6e1d4c71"], "types": [] }""")]
    public async Task Evicts_every_page_on_a_change_of_a_media_file(string name, string data) =>
        await EvictsAsync(Body(name, data), Pages);

    [Theory]
    [InlineData("ping", "{}")]
    [InlineData("content.draft_saved", """{ "type": "article", "documentId": "0193a0c2-5f4e-7c1d-9a3b-2b8f6e1d4c70" }""")]
    [InlineData("cache.invalidated", """{ "tags": ["type:global:media"], "types": ["page"] }""")]
    public async Task Leaves_the_pages_on_a_change_that_they_do_not_show(string name, string data) =>
        await EvictsAsync(Body(name, data));

    private static string Body(string name, string data) => $$"""{ "version": 1, "event": "{{name}}", "data": {{data}} }""";

    private static string Published(string type, Guid id) =>
        Body("content.published", $$"""{ "type": "{{type}}", "documentId": "{{id}}" }""");

    // The delivery evicts the pages given and no other.
    private static async Task EvictsAsync(string body, params string[] evicted)
    {
        await using var site = new SiteFactory();
        var client = site.Browser();
        string[] all = [.. Pages, "/sitemap.xml"];
        foreach (var page in all)
        {
            await client.GetAsync(page, Cancellation);
            (await IsCachedAsync(site, client, page)).ShouldBeTrue(page);
        }

        (await DeliverAsync(client, body)).StatusCode.ShouldBe(HttpStatusCode.OK);

        foreach (var page in all)
        {
            (await IsCachedAsync(site, client, page)).ShouldBe(!evicted.Contains(page), page);
        }
    }

    private static async Task<bool> IsCachedAsync(SiteFactory site, HttpClient client, string page)
    {
        var before = site.Host.Reads.Count;
        (await client.GetAsync(page, Cancellation)).StatusCode.ShouldBe(HttpStatusCode.OK);
        return site.Host.Reads.Count == before;
    }
}
