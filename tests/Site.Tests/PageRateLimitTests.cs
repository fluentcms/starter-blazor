using System.Net;
using Shouldly;

namespace Site.Tests;

public class PageRateLimitTests
{
    private const string Limit = "Site:PageReadsPerMinute";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Refuses_an_address_past_the_limit_before_the_host_is_read()
    {
        await using var site = new SiteFactory((Limit, "2"));
        var client = site.Browser();

        (await GetAsync(client, "/fr/articles/a", "192.0.2.1")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetAsync(client, "/fr/tags/b", "::ffff:192.0.2.1")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var reads = site.Host.Reads.Count;
        var refused = await GetAsync(client, "/fr/authors/c", "192.0.2.1");

        refused.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        refused.Headers.RetryAfter!.Delta!.Value.ShouldBeInRange(TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1));
        (await refused.Content.ReadAsStringAsync(Cancellation)).ShouldBe("Trop de requêtes. Réessayez dans une minute.");
        site.Host.Reads.Count.ShouldBe(reads);
        (await GetAsync(client, "/fr/articles/a", "192.0.2.2")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Counts_neither_a_cached_page_nor_an_address_without_a_page()
    {
        await using var site = new SiteFactory((Limit, "1"));
        var client = site.Browser();

        foreach (var path in new[] { "/en/articles", "/en/articles", "/en/articles?a=1", "/missing", "/health", "/favicon.svg", "/robots.txt" })
        {
            (await GetAsync(client, path, "192.0.2.1")).StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests, path);
        }

        (await GetAsync(client, "/en/articles/hello", "192.0.2.1")).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await GetAsync(client, "/en/articles", "192.0.2.1")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("2001:db8:0:1::1", "2001:db8:0:1:ffff::2", HttpStatusCode.TooManyRequests)]
    [InlineData("2001:db8:0:1::1", "2001:db8:0:2::1", HttpStatusCode.NotFound)]
    public async Task Counts_an_ipv6_network_as_one_visitor(string first, string second, HttpStatusCode status)
    {
        await using var site = new SiteFactory((Limit, "1"));
        var client = site.Browser();
        await GetAsync(client, "/en/articles/a", first);

        (await GetAsync(client, "/en/articles/a", second)).StatusCode.ShouldBe(status);
    }

    [Fact]
    public async Task Does_not_take_the_address_from_a_header_of_the_visitor()
    {
        await using var site = new SiteFactory((Limit, "1"));
        var client = site.Browser();
        await GetAsync(client, "/en/articles/a", "192.0.2.1", forwardedFor: "198.51.100.1");

        (await GetAsync(client, "/en/articles/a", "192.0.2.1", forwardedFor: "198.51.100.2")).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Zero_is_no_limit()
    {
        await using var site = new SiteFactory((Limit, "0"));
        var client = site.Browser();

        for (var time = 0; time < 3; time++)
        {
            (await GetAsync(client, "/en/articles/a", "192.0.2.1")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
    }

    private static async Task<HttpResponseMessage> GetAsync(HttpClient client, string path, string address, string? forwardedFor = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add(SiteFactory.AddressHeader, address);
        if (forwardedFor is not null)
        {
            request.Headers.Add("X-Forwarded-For", forwardedFor);
        }

        return await client.SendAsync(request, Cancellation);
    }
}
