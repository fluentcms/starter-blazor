using FluentCMS.Rendering;
using Microsoft.Extensions.Options;
using Site.Articles;
using Site.Components;
using Site.Components.Articles;
using Site.Infrastructure;
using Site.Webhooks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents();
builder.Services.AddSiteOptions();
builder.Services.AddFluentCms();
builder.Services.AddFluentCmsRendering(rendering =>
{
    rendering.Routes.Map("article", ["slug"], ArticlePaths.Of).Sitemap = true;
    rendering.Routes.Map("author", ["slug"], entry => ArticlePaths.Author(entry.Locale, entry["slug"]!)).Sitemap = true;
    rendering.Routes.Map("tag", ["slug"], entry => ArticlePaths.Tag(entry.Locale, entry["slug"]!)).Sitemap = true;
    rendering.Routes.Map(ArticleListEntry.TypeName, [], entry => ArticlePaths.List(entry.Locale));
    ArticleRichText.Configure(rendering.RichText);
});

// Images load from the host the site reads, unless the settings name another address for the visitor's browser. The checked
// options are read here, so that a wrong FluentCms:Url is not reported as a wrong MediaUrl.
builder.Services.AddOptions<RenderingOptions>().Configure<IOptions<FluentCmsOptions>>((rendering, cms) =>
{
    if (string.IsNullOrEmpty(rendering.MediaUrl))
    {
        rendering.MediaUrl = cms.Value.Url;
    }
});
builder.Services.AddSecurityHeaders();
builder.Services.AddPageCache();
builder.Services.AddPageRateLimit();
builder.Services.AddHealthChecks();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ArticleReader>();

var app = builder.Build();

app.WarnOfUnencryptedKey();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseNotFoundPage("/not-found");

app.UseAntiforgery();

app.UseCanonicalPaths();

app.UsePageCache();

app.UseRateLimiter();

app.MapStaticAssets();

// Razor components map GET and POST only; a HEAD is answered as a GET, and the server leaves the body out.
app.MapRazorComponents<App>().WithMetadata(new HttpMethodMetadata([HttpMethods.Get, HttpMethods.Head, HttpMethods.Post]));

app.MapFluentCmsSitemap().RefuseMethodsInEndpoint();
app.MapFluentCmsRobots();
app.MapWebhook();

// Says that the site runs, and does not read the host: a site whose host is down still serves its cached pages.
app.MapHealthChecks("/health");

// Without the admin's origin the site has no draft preview.
if (app.Services.GetRequiredService<IOptions<RenderingOptions>>().Value.Preview.AdminOrigin is not null)
{
    app.MapFluentCmsPreview();
}

app.Run();
