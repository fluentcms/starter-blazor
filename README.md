# FluentCMS Blazor starter

The official Blazor frontend starter for [FluentCMS](https://github.com/fluentcms/FluentCMS), a headless CMS for .NET. It is a Blazor Web App on .NET 10 with static server-side rendering only, reads published content through the Delivery API with [`FluentCMS.Client`](https://www.nuget.org/packages/FluentCMS.Client), and is styled with Tailwind CSS v4 through its standalone CLI, with no Node.

It shows the articles of the Blog sample in two locales, cached in the output cache. Draft preview and revalidation by webhook come next ([fluentcms/FluentCMS#4091](https://github.com/fluentcms/FluentCMS/issues/4091)).

## Requirements

- The .NET 10 SDK.
- A FluentCMS host, for example one made with `dotnet new fluentcms --sample blog` from the `FluentCMS.Templates` package, and an API key of the class `delivery`.

`dotnet build` needs neither the host nor any setting. The first build downloads the Tailwind CSS CLI from its GitHub release into `.tailwind/` and checks its SHA-256; later builds work offline.

## Run it

Make a delivery key in the host project's folder:

```bash
dotnet fluentcms apikey create --name site --class delivery --role Editor
```

Then, in this folder:

```bash
dotnet user-secrets set FluentCms:Url http://localhost:5080
dotnet user-secrets set FluentCms:Key <key>
dotnet run
```

The site is on `http://localhost:5100`. Without `FluentCms:Url` or `FluentCms:Key` it stops at start with a message that names the missing setting.

## Settings

| Setting | Environment variable | Use |
| --- | --- | --- |
| `FluentCms:Url` | `FluentCms__Url` | origin of the FluentCMS host |
| `FluentCms:Key` | `FluentCms__Key` | key of the class `delivery` |
| `FluentCms:WebhookSecret` | `FluentCms__WebhookSecret` | signing secret of the webhook |
| `FluentCms:AdminOrigin` | `FluentCms__AdminOrigin` | origin of the admin, for preview |

Keep the key and the webhook secret out of `appsettings.json`: in development in user secrets, elsewhere in the environment. Nothing the browser downloads holds them.

## Generated classes

`Cms/` holds the classes that `dotnet fluentcms generate csharp` writes from the host's schema, one per content type, component and block, with their typed filters and sorts. Do not edit them; generate them again after each change of the content types. The tool is pinned in `.config/dotnet-tools.json`:

```bash
dotnet tool restore
```

From a host project on this machine:

```bash
dotnet fluentcms generate csharp --namespace Site.Cms --output Cms --project <host project folder>
```

From a running host, with a management key in `FLUENTCMS_TOKEN`:

```bash
FLUENTCMS_TOKEN=<management key> dotnet fluentcms generate csharp --namespace Site.Cms --output Cms --url <host origin>
```

Add `--check` to fail on a stale file without writing.

## Build

```bash
dotnet restore --locked-mode
dotnet format --verify-no-changes
dotnet build -c Release -warnaserror
```

Every package, tool and action is pinned to an exact version, and `packages.lock.json` is committed. The Tailwind version and the SHA-256 of each platform's CLI are in `build/Tailwind.targets`; `Styles/app.css` is the source, and the build writes `wwwroot/app.css` from it, minified in Release.

## License

[MIT](LICENSE)
