# AGENTS.md

Instructions for a coding agent working in this project, a site made from [starter-blazor](https://github.com/fluentcms/starter-blazor). [README.md](README.md) covers the same topics in more detail.

It is a Blazor Web App on .NET 10 with static server-side rendering only, styled with Tailwind CSS v4, that reads content of a [FluentCMS](https://github.com/fluentcms/FluentCMS) host through its Delivery API with `FluentCMS.Client`. The package `FluentCMS.Rendering` renders rich text, images and the SEO tags, and serves the sitemap, `robots.txt`, the draft preview and the target of the webhook. The site previews drafts inside the FluentCMS admin and evicts its output cache when the host's webhook says so. It has pages for the articles, the tags and the authors of the Blog sample.

## Layout

| Path | Holds |
| --- | --- |
| `Program.cs` | the services, the paths of the content types, the middleware order and the endpoints |
| `Components/Pages/` | the routable pages: the article list (`ArticleListPage.razor`), the articles of a tag (`TagPage.razor`) and of an author (`AuthorPage.razor`), each with its further pages and on `ArticleListBase.cs`, an article (`ArticlePage.razor`), the home redirect, not found and error |
| `Components/Articles/` | the article's parts: `ArticleView.razor`, the items of a list, the sections, the language links, the JSON-LD (`ArticleJsonLd.cs`) and the rich text's blocks, nodes and class names (`ArticleRichText.cs`) |
| `Components/Preview/` | the preview banner |
| `Components/SiteTexts.cs` | the texts of the interface for each locale |
| `Components/App.razor`, `Components/Routes.razor`, `Components/Layout/`, `Components/_Imports.razor` | the document, the router, the layout with the sizes of its images (`ImageSizes.cs`), and the shared `using` lines |
| `Articles/` | every read of an article, draft or published (`ArticleReader.cs`), the paths of the pages (`ArticlePaths.cs`) and the redirect to them from another letter case or a last slash (`CanonicalPaths.cs`) |
| `Infrastructure/` | the settings of the host and its client, the settings of the site (`SiteOptions.cs`), the locale of a request (`PageLocale.cs`), the limit on page reads (`PageRateLimit.cs`), the output cache policy (`PageCache.cs`), the cache tags (`CacheTags.cs`), the security headers (`SecurityHeaders.cs`) and the page not found for every method (`NotFoundPage.cs`) |
| `Cms/` | the classes generated from the host's schema |
| `Styles/app.css`, `wwwroot/favicon.svg` | the source of the stylesheet, and the favicon |
| `tests/Site.Tests/` | the tests, which run the site in memory on a stub of the host (`SiteFactory.cs`) |
| `build/Tailwind.targets` | downloads the Tailwind CLI and builds `wwwroot/app.css` |
| `Dockerfile`, `.dockerignore` | the container image of the site |
| `SECURITY.md` | how to report a vulnerability of the starter |
| `appsettings.json`, `Properties/launchSettings.json` | the logging levels, the site's time zone, limit, locales and title suffix, and the address `http://localhost:5100` of `dotnet run` |
| `Site.csproj`, `Directory.Packages.props`, `packages.lock.json` | the project, the package versions and their lock file |
| `.config/dotnet-tools.json`, `global.json`, `.markdownlint-cli2.jsonc`, `.github/` | the `fluentcms` tool, the SDK version, the Markdown lint rules, CI and Dependabot |

## Commands

```bash
dotnet restore --locked-mode
dotnet run
dotnet format --verify-no-changes
dotnet build -c Release -warnaserror
dotnet format tests/Site.Tests --verify-no-changes
dotnet test --project tests/Site.Tests -c Release
dotnet tool restore
dotnet fluentcms generate csharp --namespace Site.Cms --output Cms --project <host project folder>
dotnet fluentcms generate csharp --namespace Site.Cms --output Cms --url <host origin>
```

`dotnet run` needs `FluentCms:Url` and `FluentCms:Key`, in user secrets or the environment. The `--url` form reads a management key from `FLUENTCMS_TOKEN`. Add `--check` to fail on a stale file without writing it. The tests need no host and no settings. Run the format checks, the build and the tests before you say a change works, and add a test for a change of behaviour.

## Rules that are easy to break

- `Cms/` is generated. Never edit it; change the content types on the host and generate it again.
- The delivery key and the webhook secret stay on the server. A preview token reaches the browser only in the start of the preview and in an `HttpOnly` cookie. Add nothing interactive without a reason, and never give interactive code a key.
- Every cached page carries the tags of each content type it reads or populates (`CacheTags.cs`), or the webhook cannot reach it. It is cached through the policy of `PageCache.cs`. The package tags every cached page itself, for a change that names no type.
- A cached page must not use `[StreamRendering]`.
- Class names stay in `Components/`, the only folder Tailwind reads.
- Nothing reads the host at build time: `dotnet build` must pass with no settings and no host.
- A draft is read through `IPreviewContext` only, which sends the preview token and never the key with it. The site's code never logs the token.
- The client names no site of the CMS: its key does. On a CMS with several, `FluentCms:Rendering:Preview:Site` names it for the drafts, or a preview token of another site starts a preview.
- Every answer carries `frame-ancestors`, `X-Content-Type-Options` and `Referrer-Policy`, from `SecurityHeaders.cs`; the package sets the first and a stricter `Referrer-Policy` on preview answers only.
- A cached page has one address: `CanonicalPaths.cs` runs before the output cache and redirects every other form of its path. Add a new page there.
- A page that reads the host has `[EnableRateLimiting(PageRateLimit.Policy)]` beside `[OutputCache]`. The limiter runs after the output cache, so that a cached page does not count, and never trusts `X-Forwarded-For` by itself.
- No text of the interface stands in a component: it goes into `SiteTexts.cs`, in every set.
- A link to an article goes through `ArticlePaths.Article(locale, article)`, which is null for an article whose slug fell back to another locale.
- What an author typed as an address becomes a link only when it is `http` or `https`, and JSON-LD goes through `JsonSerializer`, whose escapes keep content inside the script element.
- `/health` never reads the host.
- `.dockerignore` lists what the image is built from: name a new folder with code there. The runtime image has the version of `Microsoft.AspNetCore.App.Internal.Assets`.
- Pages answer `HEAD` through the metadata that `Program.cs` puts on `MapRazorComponents`.
- A change of a media file evicts every page, since pages carry no tag of their images.
- `FluentCMS.Client`, `FluentCMS.Rendering` and the `fluentcms` tool stay at one version, the host's.
- The webhook's endpoint is `MapFluentCmsWebhook()` of the package: its address and its secret are `FluentCms:Rendering:Webhook:Path` and `:Secret`.
- Every dependency is pinned to an exact version, and the `packages.lock.json` of the site and of the tests change with it. Do not add one without saying so.
- Facts about Blazor and ASP.NET Core come from the documentation of .NET 10, not from memory.

## More

- [README.md](README.md) of this project
- [The frontend guide of FluentCMS](https://github.com/fluentcms/FluentCMS/blob/main/docs/agents/frontend.md)
