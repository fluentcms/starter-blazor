using FluentCMS.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Options;
using Site.Articles;

namespace Site.Components.Pages;

// A page that lists articles, all of them or those of a tag or an author, and its further pages.
public abstract class ArticleListBase : ComponentBase
{
    [Parameter]
    public string Locale { get; set; } = "";

    // Set by the second route of a page only; its first page is the first route.
    [Parameter]
    public int? Page { get; set; }

    [CascadingParameter]
    private HttpContext HttpContext { get; set; } = default!;

    [Inject]
    protected ArticleReader Reader { get; set; } = default!;

    [Inject]
    private IOptions<RenderingOptions> Rendering { get; set; } = default!;

    [Inject]
    private NavigationManager Navigation { get; set; } = default!;

    protected ArticleList? List { get; private set; }

    protected int CurrentPage => Page ?? 1;

    protected SiteTexts Texts => SiteTexts.Of(Locale, Rendering.Value);

    // Null when what the articles are of does not exist.
    protected abstract Task<ArticleList?> ReadAsync(CancellationToken cancellationToken);

    protected override async Task OnInitializedAsync()
    {
        if (!Rendering.Value.Locales.Contains(Locale) || Page < 2)
        {
            Navigation.NotFound();
            return;
        }

        var read = await ReadAsync(HttpContext.RequestAborted);
        if (read is null || (read.Items.Count == 0 && CurrentPage > 1))
        {
            Navigation.NotFound();
            return;
        }

        List = read;
    }
}
