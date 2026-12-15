using Site.Articles;
using Site.Components;
using Site.Infrastructure;
using Site.Preview;
using Site.Webhooks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents();
builder.Services.AddFluentCms();
builder.Services.AddPageCache();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<CmsMedia>();
builder.Services.AddScoped<ArticleReader>();
builder.Services.AddPreview();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseAntiforgery();

app.UsePageCache();

app.MapStaticAssets();
app.MapPreview();
app.MapRazorComponents<App>();
app.MapWebhook();

app.Run();
