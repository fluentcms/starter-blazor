using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Shouldly;

namespace Site.Tests;

public class RequestTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/not-found", HttpStatusCode.NotFound)]
    [InlineData("/Error", HttpStatusCode.InternalServerError)]
    public async Task The_status_pages_have_their_own_status_when_requested_directly(string path, HttpStatusCode status)
    {
        await using var site = new SiteFactory();

        (await site.Browser().GetAsync(path, Cancellation)).StatusCode.ShouldBe(status);
    }

    [Fact]
    public async Task A_page_answers_500_when_the_host_is_down()
    {
        await using var site = new SiteFactory();
        site.Host.Down = true;

        var answer = await site.Browser().GetAsync("/en/articles", Cancellation);

        answer.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await answer.Content.ReadAsStringAsync(Cancellation)).ShouldContain("Something went wrong");
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/en/articles")]
    [InlineData("/en/articles/hello")]
    [InlineData("/en/articles/unknown")]
    [InlineData("/missing")]
    public async Task Head_answers_as_get(string path)
    {
        await using var site = new SiteFactory();
        var client = site.Browser();

        // Twice, so that the second is replayed from the cache where the page has one.
        for (var time = 0; time < 2; time++)
        {
            var get = await client.GetAsync(path, Cancellation);
            var head = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, path), Cancellation);

            head.StatusCode.ShouldBe(get.StatusCode);
            Names(head).ShouldBe(Names(get), ignoreOrder: true);
            head.Content.Headers.ContentType.ShouldBe(get.Content.Headers.ContentType);
            head.Headers.Location.ShouldBe(get.Headers.Location);
        }

        static IEnumerable<string> Names(HttpResponseMessage answer) => answer.Headers.Select(header => header.Key);
    }

    [Theory]
    [InlineData("/en/Articles/hello", "/en/articles/hello")]
    [InlineData("/en/articles/hello/", "/en/articles/hello")]
    [InlineData("/EN/ARTICLES/HELLO/", "/en/articles/hello")]
    [InlineData("/en/articles/%C3%89t%C3%A9", "/en/articles/%C3%A9t%C3%A9")]
    [InlineData("/en/articles/A%2FB", "/en/articles/a%252fb")]
    [InlineData("/en/articles/", "/en/articles")]
    [InlineData("/en/Articles/page/2/", "/en/articles/page/2")]
    [InlineData("/fr-ca/articles", "/fr-CA/articles")]
    [InlineData("/fr-ca/Articles/hello?a=1&b=%2F", "/fr-CA/articles/hello?a=1&b=%2F")]
    public async Task Another_case_or_a_last_slash_redirects_to_the_canonical_path(string path, string canonical)
    {
        await using var site = new SiteFactory();
        var client = site.Browser();

        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Head })
        {
            var answer = await client.SendAsync(new HttpRequestMessage(method, path), Cancellation);
            answer.StatusCode.ShouldBe(HttpStatusCode.MovedPermanently);
            answer.Headers.Location!.OriginalString.ShouldBe(canonical);
        }

        site.Host.Reads.ShouldBeEmpty();
        site.Cache.ShouldBeEmpty();

        (await client.GetAsync(canonical, Cancellation)).StatusCode.ShouldNotBe(HttpStatusCode.MovedPermanently);
    }

    [Theory]
    [InlineData("/fr-CA/articles", HttpStatusCode.OK)]
    [InlineData("/fr-CA/articles/hello", HttpStatusCode.OK)]
    [InlineData("/en/articles/page/2", HttpStatusCode.OK)]
    [InlineData("/en/articles/page/1", HttpStatusCode.NotFound)]
    [InlineData("/de/Articles", HttpStatusCode.NotFound)]
    public async Task Any_other_path_does_not_redirect(string path, HttpStatusCode status)
    {
        await using var site = new SiteFactory();

        (await site.Browser().GetAsync(path, Cancellation)).StatusCode.ShouldBe(status);
    }

    [Theory]
    [InlineData("POST", "/missing")]
    [InlineData("POST", "/missing/below")]
    [InlineData("PUT", "/missing")]
    [InlineData("DELETE", "/missing/below")]
    public async Task Any_method_answers_404_at_an_address_that_does_not_exist(string method, string path)
    {
        await using var site = new SiteFactory();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");

        var answer = await site.Browser().SendAsync(request, Cancellation);

        answer.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await answer.Content.ReadAsStringAsync(Cancellation)).ShouldContain("Page not found");
    }

    [Theory]
    [InlineData("/en/articles")]
    [InlineData("/robots.txt")]
    [InlineData("/sitemap.xml")]
    [InlineData("/sitemap-1.xml")]
    public async Task A_method_that_an_address_does_not_take_answers_405(string path)
    {
        await using var site = new SiteFactory();

        (await site.Browser().DeleteAsync(path, Cancellation)).StatusCode.ShouldBe(HttpStatusCode.MethodNotAllowed);
    }

    [Fact]
    public async Task The_home_page_redirects_to_a_relative_address()
    {
        await using var site = new SiteFactory();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Add("X-Forwarded-Proto", "https");

        var answer = await site.Browser().SendAsync(request, Cancellation);

        answer.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        answer.Headers.Location!.OriginalString.ShouldBe("/en/articles");
    }

    [Theory]
    [InlineData("/en/articles")]
    [InlineData("/missing")]
    [InlineData("/Error")]
    [InlineData("/favicon.svg")]
    [InlineData("/robots.txt")]
    public async Task Every_answer_has_the_security_headers(string path)
    {
        await using var site = new SiteFactory();
        var client = site.Browser();

        for (var time = 0; time < 2; time++)
        {
            var headers = (await client.GetAsync(path, Cancellation)).Headers;
            headers.GetValues("Content-Security-Policy").ShouldBe(["frame-ancestors 'self'"]);
            headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
            headers.GetValues("Referrer-Policy").ShouldBe(["strict-origin-when-cross-origin"]);
        }
    }

    [Fact]
    public async Task An_answer_of_a_preview_keeps_the_stricter_referrer_policy()
    {
        await using var site = new SiteFactory(("FluentCms:Rendering:Preview:AdminOrigin", "https://admin.example.test"));

        var answer = await PreviewAsync(site);

        answer.Headers.GetValues("Referrer-Policy").ShouldBe(["no-referrer"]);
        (await answer.Content.ReadAsStringAsync(Cancellation)).ShouldContain("Exit preview");
    }

    [Fact]
    public async Task A_preview_cookie_shows_no_banner_on_a_site_without_preview()
    {
        await using var site = new SiteFactory();

        var answer = await PreviewAsync(site);

        answer.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await answer.Content.ReadAsStringAsync(Cancellation)).ShouldNotContain("Exit preview");
    }

    [Fact]
    public async Task The_favicon_is_linked_and_served()
    {
        await using var site = new SiteFactory();
        var client = site.Browser();

        (await client.GetStringAsync("/en/articles", Cancellation)).ShouldContain("<link rel=\"icon\" href=\"favicon.");
        var answer = await client.GetAsync("/favicon.svg", Cancellation);
        answer.StatusCode.ShouldBe(HttpStatusCode.OK);
        answer.Content.Headers.ContentType.ShouldBe(new MediaTypeHeaderValue("image/svg+xml"));
    }

    // A token of the right shape that the host does not take, so the page is the published one.
    private static Task<HttpResponseMessage> PreviewAsync(SiteFactory site)
    {
        var cookie = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(
            $$"""{ "token": "aaaaaaaa.bbbbbbbb.cccccccc", "type": "article", "id": "{{StubHost.ArticleId}}", "locale": "en" }"""));
        var request = new HttpRequestMessage(HttpMethod.Get, "/en/articles/hello");
        request.Headers.Add("Cookie", $"__Host-fluentcms-preview={cookie}");
        return site.Browser().SendAsync(request, Cancellation);
    }
}
