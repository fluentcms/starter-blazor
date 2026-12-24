using System.Net.Http.Headers;
using FluentCMS.Client;
using Microsoft.Extensions.Options;

namespace Site.Infrastructure;

public static class FluentCmsServiceCollectionExtensions
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public static IServiceCollection AddFluentCms(this IServiceCollection services)
    {
        services.AddOptions<FluentCmsOptions>()
            .BindConfiguration(FluentCmsOptions.Section)
            .Validate(options => IsHttpUrl(options.Url), Missing("Url", "the origin of the FluentCMS host, an absolute http or https URL"))
            .Validate(options => !string.IsNullOrWhiteSpace(options.Key), Missing("Key", "an API key of the class delivery"))
            .ValidateOnStart();

        services.AddHttpClient<FluentCmsClient>((provider, http) =>
        {
            var options = provider.GetRequiredService<IOptions<FluentCmsOptions>>().Value;
            http.BaseAddress = new Uri(options.Url!);
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("ApiKey", options.Key);
            http.Timeout = Timeout;
        });

        return services;
    }

    // Not refused: a host on the same private network is a fair setup.
    public static void WarnOfUnencryptedKey(this WebApplication app)
    {
        var url = app.Services.GetRequiredService<IOptions<FluentCmsOptions>>().Value.Url!;
        if (!app.Environment.IsDevelopment() && new Uri(url).Scheme == Uri.UriSchemeHttp)
        {
            app.Logger.LogWarning("FluentCms:Url is an http address, so the site sends FluentCms:Key to the host unencrypted. Use https unless the network between them is private.");
        }
    }

    private static bool IsHttpUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static string Missing(string name, string what) =>
        $"The setting {FluentCmsOptions.Section}:{name} is missing or invalid: set it to {what}, in user secrets or in the environment variable {FluentCmsOptions.Section}__{name}";
}
