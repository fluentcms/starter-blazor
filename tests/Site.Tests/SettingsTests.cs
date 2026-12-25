using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shouldly;
using Site.Infrastructure;

namespace Site.Tests;

public class SettingsTests
{
    [Theory]
    [InlineData("")]
    [InlineData("localhost:5080")]
    [InlineData("example.test")]
    [InlineData("ftp://example.test")]
    public async Task A_wrong_url_of_the_host_stops_the_site_with_its_own_message(string url)
    {
        await using var site = new SiteFactory(("FluentCms:Url", url));

        Should.Throw<OptionsValidationException>(site.Browser).Message.ShouldStartWith("The setting FluentCms:Url is missing or invalid");
    }

    [Theory]
    [InlineData("Site:TimeZone", "Nowhere")]
    [InlineData("Site:TimeZone", "")]
    [InlineData("Site:TimeZone", "Romance Standard Time")]
    [InlineData("Site:PageReadsPerMinute", "-1")]
    public void A_wrong_setting_of_the_site_stops_it_with_the_name_of_the_setting(string name, string value)
    {
        // Not through SiteFactory: a site that stops as it starts may be disposed before the factory has read its error.
        var settings = new ConfigurationBuilder().AddInMemoryCollection([new(name, value)]).Build();
        using var services = new ServiceCollection().AddSingleton<IConfiguration>(settings).AddSiteOptions().BuildServiceProvider();

        Should.Throw<OptionsValidationException>(services.GetRequiredService<IStartupValidator>().Validate).Message.ShouldStartWith($"The setting {name} is");
    }

    [Theory]
    [InlineData("Production", "http://cms.example.test", 1)]
    [InlineData("Production", "https://cms.example.test", 0)]
    [InlineData("Development", "http://cms.example.test", 0)]
    public async Task An_unencrypted_address_of_the_host_is_a_warning_outside_development(string environment, string url, int warnings)
    {
        await using var site = new SiteFactory(("FluentCms:Url", url)) { Environment = environment };
        site.Browser();

        site.Log.Lines.Count(line => line.Level == LogLevel.Warning && line.Message.Contains("unencrypted", StringComparison.Ordinal)).ShouldBe(warnings);
    }

    [Fact]
    public async Task A_read_of_the_host_writes_no_line_in_the_log()
    {
        await using var site = new SiteFactory();
        await site.Browser().GetAsync("/en/articles", TestContext.Current.CancellationToken);

        site.Host.Reads.ShouldNotBeEmpty();
        site.Log.Lines.ShouldNotContain(line => line.Category.StartsWith("System.Net.Http.HttpClient", StringComparison.Ordinal));
    }
}
