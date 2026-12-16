# AGENTS.md

Instructions for a coding agent working in this project, a site made from [starter-blazor](https://github.com/fluentcms/starter-blazor). [README.md](README.md) covers the same topics in more detail.

It is a Blazor Web App on .NET 10 with static server-side rendering only, styled with Tailwind CSS v4, that reads content of a [FluentCMS](https://github.com/fluentcms/FluentCMS) host through its Delivery API with `FluentCMS.Client`. It previews drafts inside the FluentCMS admin and evicts its output cache when the host's webhook says so. It has pages for the articles of the Blog sample.

## Layout

| Path | Holds |
| --- | --- |
| `Program.cs` | the services, the middleware order and the endpoints |
| `Components/Pages/` | the routable pages: the article list and its further pages (`ArticleListPage.razor`), an article (`ArticlePage.razor`), the home redirect, not found and error |
| `Components/Articles/` | the article's parts: `ArticleView.razor`, the sections, the images, the language links and the rich text (`RichText.cs`) |
| `Components/Preview/` | the draft article, the preview banner and the script of the bridge |
| `Components/App.razor`, `Components/Routes.razor`, `Components/Layout/`, `Components/_Imports.razor` | the document, the router, the layout and the shared `using` lines |
| `Articles/` | every read of the host (`ArticleReader.cs`), the images' URLs (`CmsMedia.cs`) and the article's paths (`ArticlePaths.cs`) |
| `Infrastructure/` | the settings and the two HTTP clients, the output cache policy (`PageCache.cs`), the cache tags (`CacheTags.cs`) and the locales (`Locales.cs`) |
| `Preview/` | `/api/preview` and `/api/preview/exit` (`PreviewEndpoints.cs`), the session and its cookie, the response headers (`PreviewHeaders.cs`), `AdminOrigin.cs` and `DraftLoader.cs` |
| `Webhooks/` | `POST /api/revalidate` (`WebhookEndpoint.cs`) and the signature check (`WebhookSignature.cs`) |
| `Cms/` | the classes generated from the host's schema |
| `wwwroot/preview-bridge.js` | the page's side of the admin's preview messages |
| `Styles/app.css` | the source of the stylesheet |
| `build/Tailwind.targets` | downloads the Tailwind CLI and builds `wwwroot/app.css` |
| `appsettings.json`, `Properties/launchSettings.json` | the logging levels, and the address `http://localhost:5100` of `dotnet run` |
| `Site.csproj`, `Directory.Packages.props`, `packages.lock.json` | the project, the package versions and their lock file |
| `.config/dotnet-tools.json`, `global.json`, `.markdownlint-cli2.jsonc`, `.github/` | the `fluentcms` tool, the SDK version, the Markdown lint rules, CI and Dependabot |

## Commands

```bash
dotnet restore --locked-mode
dotnet run
dotnet format --verify-no-changes
dotnet build -c Release -warnaserror
dotnet tool restore
dotnet fluentcms generate csharp --namespace Site.Cms --output Cms --project <host project folder>
dotnet fluentcms generate csharp --namespace Site.Cms --output Cms --url <host origin>
```

`dotnet run` needs `FluentCms:Url` and `FluentCms:Key`, in user secrets or the environment. The `--url` form reads a management key from `FLUENTCMS_TOKEN`. Add `--check` to fail on a stale file without writing it. There are no tests; run the format check and the build before you say a change works.

## Rules that are easy to break

- `Cms/` is generated. Never edit it; change the content types on the host and generate it again.
- The delivery key and the webhook secret stay on the server. A preview token reaches the browser only in the preview link and in an `HttpOnly` cookie. Add nothing interactive without a reason, and never give interactive code a key.
- Every cached page carries the tags of each content type it reads or populates (`CacheTags.cs`), or the webhook cannot reach it. It is cached through the policy of `PageCache.cs`, which adds `*`, the tag that evicts every page.
- A cached page must not use `[StreamRendering]`.
- Nothing reads the host at build time: `dotnet build` must pass with no settings and no host.
- The preview endpoint proves the token by reading the draft before it sets the cookie. A preview token is never sent together with the key, and the site's code never logs it.
- The webhook endpoint checks the signature over the raw bytes before it parses them.
- Every dependency is pinned to an exact version, and `packages.lock.json` changes with it. Do not add one without saying so.
- Facts about Blazor and ASP.NET Core come from the documentation of .NET 10, not from memory.

## More

- [README.md](README.md) of this project
- [The frontend guide of FluentCMS](https://github.com/fluentcms/FluentCMS/blob/main/docs/agents/frontend.md)
