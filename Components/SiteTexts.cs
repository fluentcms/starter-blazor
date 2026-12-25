using FluentCMS.Rendering;

namespace Site.Components;

// The texts of the interface, one set for each locale. What a visitor reads apart from these comes from the host.
public sealed record SiteTexts
{
    private static readonly SiteTexts English = new()
    {
        Articles = "Articles",
        NoArticles = "No articles yet.",
        Previous = "Previous",
        Next = "Next",
        Pagination = "Pagination",
        Language = "Language",
        Tagged = tag => $"Articles tagged {tag}",
        AboutTheAuthor = "About the author",
        WatchTheVideo = "Watch the video",
        Categories = new() { ["news"] = "News", ["opinion"] = "Opinion", ["video"] = "Video" },
        ContentFrom = "Content from",
        PageNotFound = "Page not found",
        GoToTheArticles = "Go to the articles",
        SomethingWentWrong = "Something went wrong",
        PageNotShown = "The page could not be shown. Try again in a moment.",
        RequestId = "Request ID:",
        TooManyRequests = "Too many requests. Try again in a minute.",
        DraftPreview = "You are viewing a draft preview.",
        PublishedInPreview = "This is the published article, not the draft. To see the draft, open its preview again from the admin.",
        ExitPreview = "Exit preview",
    };

    private static readonly SiteTexts French = new()
    {
        Articles = "Articles",
        NoArticles = "Aucun article pour le moment.",
        Previous = "Précédent",
        Next = "Suivant",
        Pagination = "Pagination",
        Language = "Langue",
        Tagged = tag => $"Articles avec le tag {tag}",
        AboutTheAuthor = "À propos de l’auteur",
        WatchTheVideo = "Voir la vidéo",
        Categories = new() { ["news"] = "Actualités", ["opinion"] = "Opinion", ["video"] = "Vidéo" },
        ContentFrom = "Contenu fourni par",
        PageNotFound = "Page introuvable",
        GoToTheArticles = "Voir les articles",
        SomethingWentWrong = "Une erreur est survenue",
        PageNotShown = "La page n’a pas pu être affichée. Réessayez dans un instant.",
        RequestId = "Identifiant de la requête :",
        TooManyRequests = "Trop de requêtes. Réessayez dans une minute.",
        DraftPreview = "Vous consultez l’aperçu d’un brouillon.",
        PublishedInPreview = "Ceci est l’article publié, et non le brouillon. Pour voir le brouillon, rouvrez son aperçu depuis l’administration.",
        ExitPreview = "Quitter l’aperçu",
    };

    private static readonly Dictionary<string, SiteTexts> Sets = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en"] = English,
        ["fr"] = French,
    };

    public required string Articles { get; init; }

    public required string NoArticles { get; init; }

    public required string Previous { get; init; }

    public required string Next { get; init; }

    public required string Pagination { get; init; }

    public required string Language { get; init; }

    public required Func<string, string> Tagged { get; init; }

    public required string AboutTheAuthor { get; init; }

    public required string WatchTheVideo { get; init; }

    // By the value of the field; a category without a text shows its value.
    public required Dictionary<string, string> Categories { get; init; }

    public required string ContentFrom { get; init; }

    public required string PageNotFound { get; init; }

    public required string GoToTheArticles { get; init; }

    public required string SomethingWentWrong { get; init; }

    public required string PageNotShown { get; init; }

    public required string RequestId { get; init; }

    public required string TooManyRequests { get; init; }

    public required string DraftPreview { get; init; }

    public required string PublishedInPreview { get; init; }

    public required string ExitPreview { get; init; }

    // Those of the locale or of its language, such as fr for fr-CA; else those of the site's default locale; else English.
    public static SiteTexts Of(string locale, RenderingOptions site) => Find(locale) ?? Find(site.Locales[0]) ?? English;

    private static SiteTexts? Find(string locale) => Sets.GetValueOrDefault(locale) ?? Sets.GetValueOrDefault(locale.Split('-')[0]);
}
