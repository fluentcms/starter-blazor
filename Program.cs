using FluentCMS.Rendering;
using Microsoft.Extensions.Options;
using Site.Articles;
using Site.Components;
using Site.Components.Articles;
using Site.Infrastructure;
using Site.Webhooks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents();
builder.Services.AddFluentCms();
builder.Services.AddFluentCmsRendering(rendering =>
{
    // Images load from the host the site reads, unless the settings name another address for the visitor's browser.
    if (string.IsNullOrEmpty(rendering.MediaUrl))
    {
        rendering.MediaUrl = builder.Configuration["FluentCms:Url"];
    }

    rendering.Routes.Map("article", ["slug"], ArticlePaths.Of).Sitemap = true;
    ArticleRichText.Configure(rendering.RichText);
});
builder.Services.AddFrameAncestors();
builder.Services.AddPageCache();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ArticleReader>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseAntiforgery();

app.UsePageCache();

app.MapStaticAssets();
app.MapRazorComponents<App>();
app.MapFluentCmsSitemap();
app.MapFluentCmsRobots();
app.MapWebhook();

// Without the admin's origin the site has no draft preview.
if (app.Services.GetRequiredService<IOptions<RenderingOptions>>().Value.Preview.AdminOrigin is not null)
{
    app.MapFluentCmsPreview();
}

app.Run();
