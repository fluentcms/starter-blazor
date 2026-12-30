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
}
