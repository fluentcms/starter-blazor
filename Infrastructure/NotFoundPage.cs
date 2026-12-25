namespace Site.Infrastructure;

public static class NotFoundPage
{
    // The page for a 4xx or 5xx answer without a body, shown as a GET whatever the method of the request: a page refuses a
    // POST without an antiforgery token with a 400 and a PUT with a 405, which would take the place of the 404. The method
    // is put back for what runs after it, such as the request log.
    public static IApplicationBuilder UseNotFoundPage(this IApplicationBuilder app, string path)
    {
        app.Use(async (context, next) =>
        {
            var method = context.Request.Method;
            try
            {
                await next(context);
            }
            finally
            {
                context.Request.Method = method;
            }
        });
        app.UseStatusCodePagesWithReExecute(path, createScopeForStatusCodePages: true);
        return app.Use(async (context, next) =>
        {
            await next(context);
            if (context.Response.StatusCode >= StatusCodes.Status400BadRequest && !HttpMethods.IsHead(context.Request.Method))
            {
                context.Request.Method = HttpMethods.Get;
            }
        });
    }

    // Routing refuses a method before it compares the whole of a segment such as sitemap-{file}.xml, so that route would make
    // a 405 of a POST to any missing address of one segment. A route with a parameter refuses the method itself instead.
    public static void RefuseMethodsInEndpoint(this IEndpointConventionBuilder endpoints) => endpoints.Finally(endpoint =>
    {
        if (endpoint is not RouteEndpointBuilder { RoutePattern.Parameters.Count: > 0, RequestDelegate: { } serve }
            || endpoint.Metadata.OfType<HttpMethodMetadata>().FirstOrDefault() is not { } methods)
        {
            return;
        }

        endpoint.Metadata.Remove(methods);
        endpoint.RequestDelegate = context =>
        {
            if (methods.HttpMethods.Contains(context.Request.Method))
            {
                return serve(context);
            }

            context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
            context.Response.Headers.Allow = string.Join(", ", methods.HttpMethods);
            return Task.CompletedTask;
        };
    });
}
