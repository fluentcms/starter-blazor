namespace Site.Infrastructure;

// The locales of your FluentCMS site. A delivery key cannot read them from the host, so they are listed here.
public static class Locales
{
    public const string Default = "en";

    public static IReadOnlyList<string> All { get; } = ["en", "fr"];

    public static bool IsLocale(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}
