namespace Site.Preview;

public static class PreviewServiceCollectionExtensions
{
    public static IServiceCollection AddPreview(this IServiceCollection services)
    {
        services.AddSingleton<AdminOrigin>();
        services.AddScoped<DraftLoader>();
        services.AddTransient<IStartupFilter, PreviewHeaders>();
        return services;
    }
}
