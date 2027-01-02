# FluentCMS Blazor starter

The official Blazor frontend starter for [FluentCMS](https://github.com/fluentcms/FluentCMS), a headless CMS for .NET. It is a Blazor Web App on .NET 10 with static server-side rendering only, reads content through the Delivery API with [`FluentCMS.Client`](https://www.nuget.org/packages/FluentCMS.Client), renders it with [`FluentCMS.Rendering`](https://www.nuget.org/packages/FluentCMS.Rendering), and uses Tailwind CSS v4. It shows the articles of the Blog sample: a paged list, an article page and a page per tag and per author in `en` and `fr`, with responsive images, the SEO tags of the head, a sitemap and `robots.txt`, a draft preview inside the FluentCMS admin, and cache eviction by webhook.

To get it, choose "Use this template" on GitHub and clone your new repository, or clone the starter itself:

```bash
git clone https://github.com/fluentcms/starter-blazor my-site
```

The commands below run on Windows in PowerShell. Where a POSIX shell needs another command, both are given. A value in `<angle brackets>` is yours to fill in.

`my-site`, or the folder of your own clone, is the site folder below.

## Requirements

- The .NET 10 SDK. You need it for the site, for a host from the template, and to make the certificate of the Docker path.
- Git.
- For the Docker path, Docker with Compose.
- Internet access for the first build.

There is no Node.

## Run a FluentCMS host

Take one of the two paths. Keep the host in a folder of its own, beside the site folder and not inside it: start in the folder that holds `my-site`.

### From the template

```bash
dotnet new install FluentCMS.Templates@1.5.0
dotnet new fluentcms -n BlogHost --sample blog
cd BlogHost
dotnet dev-certs https --trust
dotnet run
```

The host runs in the Development environment on `http://localhost:5080` and `https://localhost:5443`. The first start creates the database and the sample content.

In a second terminal, in `BlogHost`, make the first administrator. The command asks for the password twice (at least 12 characters) and prints its log lines around the prompts.

```bash
dotnet tool restore
dotnet fluentcms user create --email you@example.com --role "Super Admin" --no-build --environment Development
```

The admin is at `https://localhost:5443/admin/`.

### From the Docker image

The released image runs in the Production environment and listens on plain HTTP. In Production a webhook to a local `http` address is refused; [A local target](#a-local-target) has the local-only settings. You can sign in to the admin only over HTTPS, so this set-up gives the host the ASP.NET Core development certificate. It is for trying the starter on your machine; see [Run with Docker](https://github.com/fluentcms/FluentCMS/blob/main/docs/docker.md) for production.

In a new folder, export the certificate and choose a password for the file:

```bash
dotnet dev-certs https --trust
dotnet dev-certs https --export-path fluentcms-cert.pfx --password <password>
```

On Linux, `--trust` ends with an error until `SSL_CERT_DIR` includes the folder of the trusted certificate, and the export works either way. On Ubuntu, this before the two commands avoids the error:

```bash
export SSL_CERT_DIR="$HOME/.aspnet/dev-certs/trust:/usr/lib/ssl/certs"
```

On Linux, the export also makes a file that only you can read, and the container runs as another user. Make the file readable before you start the host:

```bash
chmod 644 fluentcms-cert.pfx
```

Put the same password in a file `.env` in that folder:

```ini
CERT_PASSWORD=<password>
```

Add a `compose.yaml` beside it:

```yaml
services:
  cms:
    image: ghcr.io/fluentcms/fluentcms:1.5.0
    ports:
      - "127.0.0.1:8080:8080"
      - "127.0.0.1:8443:8443"
    environment:
      FLUENTCMS_SAMPLE: blog
      FluentCms__PublicOrigin: https://localhost:8443
      FluentCms__Security__AllowGeneratedSigningKey: "true"
      FluentCms__Security__AllowUnencryptedKeyRing: "true"
      FluentCms__Admin__PreviewOrigins__0: http://localhost:5100
      Logging__Console__LogToStandardErrorThreshold: Trace
      ASPNETCORE_HTTPS_PORTS: "8443"
      ASPNETCORE_Kestrel__Certificates__Default__Path: /certs/https.pfx
      ASPNETCORE_Kestrel__Certificates__Default__Password: ${CERT_PASSWORD:?set it in .env}
    volumes:
      - fluentcms-data:/data
      - ./fluentcms-cert.pfx:/certs/https.pfx:ro
volumes:
  fluentcms-data:
```

```bash
docker compose up -d
```

Once `docker compose ps` shows the host as healthy, run:

```bash
docker compose run --rm cms fluentcms user create --email you@example.com --role "Super Admin"
```

It makes the first administrator and asks for the password twice (at least 12 characters). The host is on `http://localhost:8080`, and the admin on `https://localhost:8443/admin/`.

On macOS this path was tried only in part, on Intel with Colima from Homebrew in place of Docker Desktop: the host ran, made the administrator, and the site read it. The certificate's export did not finish there without a person at the machine, so a certificate made with `openssl` took its place. The webhook to the site was not tried on macOS.

#### Where the Docker path differs

| | Template host | Docker image |
| --- | --- | --- |
| Environment | Development | Production |
| Host and admin | `http://localhost:5080`, `https://localhost:5443/admin/` | `http://localhost:8080`, `https://localhost:8443/admin/` |
| Settings | `appsettings.Development.json` | environment variables in `compose.yaml` |
| The `fluentcms` tool | `dotnet fluentcms …` in the project | `docker compose run --rm cms fluentcms …` |
| Type generation | from the project (`--project`) or the running host (`--url`) | from the running host (`--url`) |
| Webhook to a site on your machine | with [one setting](#a-local-target) | [only with local-only settings](#a-local-target) |

A setting of the host is an environment variable here, with `__` between the parts of its name: `FluentCms:Admin:PreviewOrigins:0` is `FluentCms__Admin__PreviewOrigins__0`. The template host takes the same settings from `appsettings.Development.json`. After a change to `compose.yaml`, run `docker compose up -d` again.

## Delivery key and configuration

The site reads the host with a key of the class `delivery`. Its role needs `content.article.read`, `content.author.read` and `content.tag.read`; the `Editor` role of a new host has them.

Template host, in `BlogHost`:

```bash
dotnet fluentcms apikey create --name site --class delivery --role Editor --no-build --environment Development
```

Docker, in the folder of `compose.yaml`:

```bash
docker compose run --rm -T cms fluentcms apikey create --name site --class delivery --role Editor
```

The key is shown once, on a line of its own that starts with `fcms_dk_`.

The site has five settings to fill in, in the section `FluentCms`:

| Setting | Environment variable | Template host | Docker image | Use |
| --- | --- | --- | --- | --- |
| `FluentCms:Url` | `FluentCms__Url` | `http://localhost:5080` | `http://localhost:8080` | the host's origin |
| `FluentCms:Key` | `FluentCms__Key` | `<key>` | `<key>` | the delivery key |
| `FluentCms:Rendering:Webhook:Secret` | `FluentCms__Rendering__Webhook__Secret` | `<secret>` | `<secret>` | the [webhook](#webhook)'s signing secret; empty until you add one, and until then `/api/revalidate` answers 404 |
| `FluentCms:Rendering:Origin` | `FluentCms__Rendering__Origin` | `http://localhost:5100` | `http://localhost:5100` | the site's own public origin, for the canonical links and the sitemap; `appsettings.Development.json` has this value |
| `FluentCms:Rendering:Preview:AdminOrigin` | `FluentCms__Rendering__Preview__AdminOrigin` | `https://localhost:5443` | `https://localhost:8443` | the admin's origin, for [preview](#preview); without it the site has no preview |

Three more have a value in `appsettings.json`, which you change there:

| Setting | Environment variable | Value | Use |
| --- | --- | --- | --- |
| `Site:TimeZone` | `Site__TimeZone` | `UTC` | the time zone of the publish dates, an IANA name such as `Europe/Paris` |
| `Site:PageReadsPerMinute` | `Site__PageReadsPerMinute` | `120` | the [limit](#limit-on-page-reads) of one visitor; `0` for none |
| `FluentCms:Rendering:TitleSuffix` | `FluentCms__Rendering__TitleSuffix` | the name of the starter after a bar | the text after each page's title in `<title>`, with the space it starts with |

`FluentCms:Url`, `FluentCms:Key` and `FluentCms:Rendering:Origin` are required; the site does not start without them, nor with a time zone or a limit that is not valid. The key is sent to `FluentCms:Url` with each read, so outside the Development environment the site logs a warning at start when that address is `http`: use `https`, unless the network between the two is private. The site's locales are in `FluentCms:Rendering:Locales` of `appsettings.json`, the default one first. The other settings of `FluentCms:Rendering` are in the [package's README](https://github.com/fluentcms/FluentCMS/blob/main/src/FluentCMS.Rendering/README.md), such as `MediaUrl`, the address of the images, which is `FluentCms:Url` here unless you set it. On your machine, keep the settings in [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets), which are outside the project folder. Never put the key or the webhook secret in `appsettings.json`.

Every copy of this starter, and every repository made from it, has the same `UserSecretsId` in `Site.csproj`, so two copies on one machine share these values. If you have another copy, change the id before you run the commands below, or they overwrite its values.

In the site folder, for a template host:

```bash
dotnet user-secrets set FluentCms:Url http://localhost:5080
dotnet user-secrets set FluentCms:Key <key>
dotnet user-secrets set FluentCms:Rendering:Preview:AdminOrigin https://localhost:5443
```

For the Docker image:

```bash
dotnet user-secrets set FluentCms:Url http://localhost:8080
dotnet user-secrets set FluentCms:Key <key>
dotnet user-secrets set FluentCms:Rendering:Preview:AdminOrigin https://localhost:8443
```

Restart the site after a change of a setting.

## Run the site

Leave the host running. In another terminal, in the site folder:

```bash
dotnet run
```

Open `http://localhost:5100`. It redirects to `/en/articles`, the list of the sample's articles, ten to a page. Open an article, and switch to `fr` with the language links. Images load in the visitor's browser from `FluentCms:Url`, in the width that fits the page (`srcset`); private media is not shown.

The sample has two published articles in `en` and one in `fr`, so the list has one page until you publish more. The further pages are `/en/articles/page/2` and on, with "Previous" and "Next" links. A page past the last one, an unknown locale or slug, and any other address answer 404 with "Page not found", in the locale of the path. A `HEAD` answers as a `GET` without the body, from the same cache entry. An address that no page has answers 404 to every other method too. A `POST` to the path of a page answers 400 without reading the host: the pages have no form, and ASP.NET Core refuses one without its antiforgery token. When the host does not answer, a page already in the cache is still served, without its images, and any other page answers 500 with "Something went wrong".

An article shows its category, its publish date in the time zone of `Site:TimeZone`, a link to its video, its tags, and its author with the bio and the avatar. The video is a plain link, and only for an `http` or `https` address. Each tag and each author has a page with its articles, ten to a page: `/en/tags/<slug>` and `/en/authors/<slug>`. Tags and authors are the same in every locale, so their pages exist in each, with "No articles yet." where the locale has none.

An article that is published in a locale without a slug of its own there has no page in that locale, and the list shows it without a link. That happens when its title has no letter or digit.

The pages are in the ASP.NET Core output cache for one hour, so a change on the host shows later, or at once with a [webhook](#webhook). The cache entries are tagged `fluentcms:all`, `article`, `author` and `tag`, and the page of an article, an author or a tag also `entry:<id>`, with the id of that entry.

A path of these pages in another letter case or with a slash at the end, such as `/en/Articles/hello/`, redirects (301) to the one that the site links to, `/en/articles/hello`, before the cache and with its query string. A locale keeps the case of the settings, such as `fr-CA`; slugs are lower case in FluentCMS. The address of the sitemap redirects in the same way.

If the host gives an article but not an image or a linked article of its body, the page shows without the image, or with the link's text and no link. Such a page is cached for one minute (`PageCache.IncompleteLifetime`), so it is complete again within a minute after the host recovers, without a webhook. The site cannot tell a failed read from an image that is private or deleted, or a linked article that is not published, so an article with one of those is cached for one minute at a time too.

Every page has a title and a canonical link. An article page also has the tags of its `seo` field, `hreflang` links to its other languages, and its data as JSON-LD (`Components/Articles/ArticleJsonLd.cs`), which a draft does not have. The first page of a list links to the other languages too; a further page does not, since another language may have fewer. `/sitemap.xml` lists the published articles, the tags and the authors, not the list of articles or the further pages. It is cached too, under the tags `sitemap`, `article`, `author` and `tag`. `/robots.txt` names the sitemap and keeps crawlers out of the preview. Outside the Production environment it keeps them out of the whole site, unless `FluentCms:Rendering:Robots:IndexOutsideProduction` is `true`.

Every answer has three headers, from `Infrastructure/SecurityHeaders.cs`: `Content-Security-Policy` with `frame-ancestors`, which lets only the admin of the [preview](#preview) frame the site, or the site itself without one; `X-Content-Type-Options: nosniff`; and `Referrer-Policy: strict-origin-when-cross-origin`, which is `no-referrer` in a preview. The favicon is `wwwroot/favicon.svg`.

### Limit on page reads

A page that is not in the cache reads the host, and an address with an unknown slug never is in the cache. So one visitor can ask for 120 such pages a minute (`Site:PageReadsPerMinute`); past that the site answers 429 with `Retry-After`. A page from the cache does not count, nor do a missing address, the sitemap and the stylesheet. An unknown slug does. The count is per IPv4 address or IPv6 `/64` network, in the memory of one instance.

The address is the one the connection comes from. Behind a proxy that is the proxy's, so all visitors share one limit until the site takes the visitor's address from the proxy: see [Deploy](#deploy). The site does not read `X-Forwarded-For` by default, since a visitor can send it and get a new limit with each request. If the proxy limits requests itself, set the limit to `0`.

### The stylesheet

The build makes the stylesheet: it writes `wwwroot/app.css` from `Styles/app.css`, minified in Release. It uses the standalone CLI of Tailwind CSS. The first build downloads the CLI from its GitHub release into `.tailwind/` and checks its SHA-256; later builds work offline. Tailwind reads class names from `Components/` only. Windows on Arm runs the x64 build of the CLI, and musl Linux gets the musl builds. The site was built on Windows on Arm, Linux x64, Linux arm64, musl Linux (Alpine) on arm64, and macOS on arm64 and x64; musl Linux on x64 was not tried. `dotnet build` needs no host and no settings.

## Preview

A draft of an article shows on the site inside the admin's preview pane. Set two things on the host and one on the site.

1. The host's preview origin, the origin the admin may frame. The Docker set-up above has it. For the template host, add this `FluentCms` object to `BlogHost/appsettings.Development.json`, beside `Logging`. Then stop the host with Ctrl+C and run `dotnet run` again:

   ```json
   "FluentCms": {
     "Admin": {
       "PreviewOrigins": ["http://localhost:5100"]
     }
   }
   ```

2. The preview template of `article`. Sign in to the admin with the administrator you made, open Settings, Site settings, Preview, put this JSON in Templates and save:

   ```json
   { "article": "http://localhost:5100/fluentcms/preview?type=article&id={id}&locale={locale}&token={token:post}" }
   ```

   The admin may show `&` as `\u0026`, which is the same value. For a deployed site, use `https://<site>` in place of `http://localhost:5100`. Name the final address: a redirect in front of the site drops the token.

   With `{token:post}` the admin posts the preview token to the site in a form, so no access log holds it. A host or an admin before FluentCMS 1.4.0 does not know it: use `{token}` there, which puts the token in the address.

3. `FluentCms:Rendering:Preview:AdminOrigin` on the site, which you set above: the admin's origin, `http` or `https`, with no path. The site does not start when the value is not an origin, or is the site's own. Without a value there is no preview, and no other origin may frame the site.

On a CMS with several sites, also set `FluentCms:Rendering:Preview:Site` (`FluentCms__Rendering__Preview__Site`) on the site to the slug or the id of its own site there. The key alone does not tell the preview which site that is, so without the setting a preview token of another site starts a preview here; with it, the start answers 401 and the log says why. It is for the drafts only: every other read goes to the site of the key. Leave it empty for a CMS with one site.

Then, with the host and the site running, open an article in the admin and press Preview. Reload the admin first if the button is not there. The pane shows the draft with a banner, and a save refreshes it. The "Published page" switch shows the published page; the admin then says that the page does not answer the preview, which is expected. "Exit preview" in the banner leaves the preview and goes to the published article, or to the list when there is none. Any other article shows its published page, with a banner that says so. The lists and the pages of tags and authors show published content. The preview link opens in the admin's pane only: in a tab of its own it answers 403.

The preview keeps one cookie, `__Host-fluentcms-preview`, which is `HttpOnly; Secure; SameSite=None; Partitioned` and lives as long as the token, at most 24 hours. A token from the admin lasts 10 minutes by default (`FluentCms:PreviewTokens:DefaultLifetime` on the host); after that the page is the published one, without the banner, or "Page not found" when the article was never published, and Preview in the admin opens the draft again. Whether a browser keeps it in the admin's frame is in [Browsers](#browsers). A site on plain HTTP under a host name other than `localhost` or a name under `.localhost` cannot be previewed.

Limits to know about:

- A request with a well-formed cookie of that name skips the page cache, even when the host does not accept its token. It shows no draft then, but it costs reads of the host.
- With `{token}` in the template, the token is in the query of the preview link. ASP.NET Core's request log records it at the `Information` level, and so does a proxy's access log. The shipped `appsettings.json` keeps `Microsoft.AspNetCore` at `Warning`; keep it there, and redact the query in a proxy's logs.
- The exit link and the published view are plain `GET` links, so another site can end a visitor's preview. It can do nothing else with them.
- After a save that changes the slug, the pane shows no draft until you press its Reload.

### Browsers

The admin is served over HTTPS only and frames the site. The steps above were run on Windows 11 with a template host, the admin on `https://localhost:5443`, and the published site in three places:

- `http://localhost:5100` and `http://site.localhost:5100`. Chrome counts the frame as cross-site under both names, and Firefox only under the second.
- `https://127.0.0.1:5101`, on another site than the admin, with the development certificate and the browser told to accept it.

| Browser | `http://localhost:5100` | `http://site.localhost:5100` | `https` on another site |
| --- | --- | --- | --- |
| Chrome 159 | works | works | works |
| Chrome 159, third-party cookies blocked | works | works | works |
| Firefox 155, Enhanced Tracking Protection on Standard | works | works | works |
| Firefox 155, Enhanced Tracking Protection on Strict | works | works | works |
| Firefox 155, blocking "All cross-site cookies" (Custom) | works | does not work | does not work |
| WebKit 27.2 | does not work | does not work | does not work |

Firefox and WebKit were Playwright's builds, with Firefox's settings set as preferences. Playwright's WebKit for Windows is not Safari. A site deployed on a server was not tried. A public `https` address, the site behind a Cloudflare quick tunnel, gave the same results before the starter moved to `FluentCMS.Rendering`, and was not tried again since.

These runs and those of Safari used a template with `{token}`. With `{token:post}`, a FluentCMS 1.4.0 host and the site on `http://localhost:5100`, preview was tried in Chromium and in Firefox 155 with their default settings, and works in both.

Safari was checked apart, also before that move, on a macOS runner of GitHub (macOS 26.7 on arm64), with Safari 27.2 driven by `safaridriver`. It ran a template host, the admin on `https://localhost:5443`, and the site in two places:

- `http://localhost:5100` with `dotnet run`, as set up above.
- `https://site.example.test:5101`, on another site than the admin: the published site on Kestrel with a certificate the machine trusted, under a name in `/etc/hosts`.

| Browser | `http://localhost:5100` | `https` on another site |
| --- | --- | --- |
| Safari 27.2, automated | does not work | works |

A Safari window under WebDriver starts with no cookies or other website data and does not use the settings of the person's Safari. The state of "Prevent cross-site tracking" could not be read there; what Safari did matches it on, which is its default.

Where preview does not work:

- **Firefox, blocking all cross-site cookies.** It refuses the preview cookie, also as a partitioned one. The pane shows the published page without the banner, or "Page not found" for an article that was never published. Set Enhanced Tracking Protection to Standard or Strict, or preview in another browser.
- **WebKit.** It blocks a plain-HTTP frame in the admin as mixed content, so the pane stays empty: serve the site over HTTPS. Over HTTPS on another site it refused the preview cookie, so the pane showed the published page without the banner. Before the move to `FluentCMS.Rendering`, this build took a cookie in another site's frame only when the site already had a cookie of its own in the browser; with one there, the steps worked. Otherwise, preview in another browser.
- **Safari.** It also blocks the plain-HTTP frame, so the pane stays empty and the admin says that the page does not answer the preview: serve the site over HTTPS, or preview a site on `http://localhost` in Chrome or Firefox. Over HTTPS on another site, it took the preview cookie because it is partitioned, with no earlier cookie of the site, and every step worked, also a new Preview after "Exit preview". It refuses a cookie in that frame that is not partitioned.

## Webhook

A webhook tells the site that content changed. `MapFluentCmsWebhook()` of `FluentCMS.Rendering` takes it, at the address `/api/revalidate` that `FluentCms:Rendering:Webhook:Path` in `appsettings.json` names.

Which events to subscribe to depends on the host's output cache (`FluentCms:Delivery:Cache:OutputCache`):

- **On, the default:** subscribe to `cache.invalidated` only. The host sends it after it has cleared its own cache. In FluentCMS 1.0.0 a content event can arrive before that, and the site then caches the old page for up to an hour ([fluentcms/FluentCMS#4104](https://github.com/fluentcms/FluentCMS/issues/4104)). From 1.1.0 the host sends `content.published`, `content.unpublished`, `content.trashed` and `content.restored` only after it has cleared its cache for that change; `content.purged` does not wait. On a host with several instances and the in-memory output cache, only one instance's copies are cleared, and the others serve theirs for up to `FluentCms:Delivery:Cache:OutputCacheDuration`, one minute by default.
- **Off:** no `cache.invalidated` is sent, so subscribe to the events that change what is published: `content.published`, `content.unpublished`, `content.trashed`, `content.restored`, `content.purged`, `media.updated`, `media.replaced` and `media.deleted`. The site ignores every other event, such as `content.draft_saved` or `media.uploaded`.

The site evicts the pages of each type that a `cache.invalidated` delivery names, in `data.types` or in a type tag of `data.tags`, and the page of each entry that an entry tag names. The sitemap is evicted with the articles, the tags and the authors. From FluentCMS 1.1.0, `data.types` names every content type for a change of the whole site, such as its name, and the types of the entries that named a deleted asset, so such a change shows on the next request. A 1.0.0 host does not send `data.types`; there the site's tag, `site:<id>`, evicts every page and the sitemap. Pages are not tagged with their images, so a change of a media file, such as a new alternative text or a replaced file, evicts every page: that is a `media:<id>` or `media-presets:<site>` tag in `data.tags`, or one of the three media events above. If a page is being rendered when a delivery arrives, the old page can stay cached until the lifetime ends.

### A local target

A loopback or private address is refused in every environment unless `FluentCms:Webhooks:AllowPrivateNetworks` is on. The template host runs in Development, where an `http` target is allowed. Add `Webhooks` to the `FluentCms` object in `BlogHost/appsettings.Development.json`, then stop the host and run it again:

```json
"FluentCms": {
  "Admin": {
    "PreviewOrigins": ["http://localhost:5100"]
  },
  "Webhooks": { "AllowPrivateNetworks": true }
}
```

Leave it off unless every receiver of the host's webhooks is in your own network.

The Docker image runs in Production. There the target must use `https`, so an `http` address is refused with `FCMS1561`. Inside the container, `localhost` is the container itself, and the name of your machine there is `host.docker.internal`. That address is private, so it needs `AllowPrivateNetworks` too, and `http` needs Development.

For local use only, change the `cms` service in `compose.yaml`. Add the two `environment` values below to the ones it has, and on Linux `extra_hosts` at the level of `image`; Docker Desktop knows the name, and the line does no harm there. Then run `docker compose up -d` again.

```yaml
    environment:
      ASPNETCORE_ENVIRONMENT: Development
      FluentCms__Webhooks__AllowPrivateNetworks: "true"
    # Linux only; Docker Desktop on Windows and macOS knows the name
    extra_hosts:
      - "host.docker.internal:host-gateway"
```

With Docker Desktop on Windows, the site can keep listening on `localhost`. With Docker Engine on Linux the request comes in on another address, so the site must listen beyond `localhost`, which also shows it to your network:

```bash
dotnet run -- --urls http://0.0.0.0:5100
```

This was tried with Docker Engine on Ubuntu 24.04 in WSL 2, on arm64.

Do not keep these lines on a deployed host. Keep it in Production, with `AllowPrivateNetworks` off and a public `https` target, such as `https://<site>/api/revalidate`. This was tried with the image above and the published site behind a Cloudflare quick tunnel.

### Add it

1. In the admin, open Settings, Webhooks, and choose "New webhook".
2. Give it a name. As the address, enter `http://localhost:5100/api/revalidate` for the template host, `http://host.docker.internal:5100/api/revalidate` for the Docker image set up as in [A local target](#a-local-target), or `https://<site>/api/revalidate`. The field's hint says `https`; a host in Development accepts `http`.
3. Under Events, select "Cache invalidated" (`cache.invalidated`), then "Create the webhook".
4. The host shows the signing secret once, with buttons to show and copy it. In the site folder, stop the site with Ctrl+C, set the secret and run `dotnet run` again, with the same `--urls` if you used one:

   ```bash
   dotnet user-secrets set FluentCms:Rendering:Webhook:Secret <secret>
   dotnet run
   ```

   A published site does not read user secrets: set `FluentCms__Rendering__Webhook__Secret` as in [Deploy](#deploy) and start it again.

5. Press "Send a ping", then "Refresh". The list of deliveries should say "Delivered", with the answer 200.

Now change an article and publish it: the site shows the change on the next request.

| Answer in the delivery log | Meaning |
| --- | --- |
| 200 | handled, or an event the site ignores |
| 400 | a signed body the site cannot use |
| 401 | missing, wrong or stale signature: check the secret, and the clocks of both machines |
| 404 | `FluentCms:Rendering:Webhook:Secret` is not set on the site, which also says so in its log at start |
| 413 | body over 1 MiB |

The endpoint checks the signature over the raw body before it reads it as JSON, and refuses a signature whose time is more than five minutes from the site's clock. Evicting twice does no harm, so the endpoint is idempotent and keeps no store of `X-FluentCMS-Delivery` ids.

## Your own content types

`Cms/` holds the classes of the Blog sample's schema: one per content type, component and block, with their typed filters and sorts. Do not edit them; generate your host's classes with the `fluentcms` tool, which `.config/dotnet-tools.json` pins. In the site folder:

```bash
dotnet tool restore
```

From a template host project beside the site folder, whether the host runs or not:

```bash
dotnet fluentcms generate csharp --namespace Site.Cms --output Cms --project ../BlogHost
```

Or from a running host, with a key of the class `management`. Use this way for the Docker image. Template host, in `BlogHost`:

```bash
dotnet fluentcms apikey create --name types --class management --role "Super Admin" --no-build --environment Development
```

Docker, in the folder of `compose.yaml`:

```bash
docker compose run --rm -T cms fluentcms apikey create --name types --class management --role "Super Admin"
```

Then, in the site folder. `<host origin>` is `http://localhost:5080` for the template host and `http://localhost:8080` for the Docker image:

```powershell
$env:FLUENTCMS_TOKEN = "<management key>"
dotnet fluentcms generate csharp --namespace Site.Cms --output Cms --url <host origin>
```

```bash
export FLUENTCMS_TOKEN=<management key>
dotnet fluentcms generate csharp --namespace Site.Cms --output Cms --url <host origin>
```

With `--check`, nothing changes, and the command fails when a file is stale.

Content types can also be [defined in the admin](https://github.com/fluentcms/FluentCMS/blob/v1.5.0/docs/runtime-content-types.md) while the host runs. After such a change, generate the classes again from the running host.

The article pages use the classes of the Blog sample. With a schema that has no such types, replace those pages, or the build fails.

To show a type of your own:

1. Set the site's [locales](#locales-and-texts).
2. Add the pages in `Components/Pages/`, with `@attribute [OutputCache(PolicyName = PageCache.Policy)]` to cache them and `@attribute [EnableRateLimiting(PageRateLimit.Policy)]` to [limit](#limit-on-page-reads) their reads. A cached page must not use `[StreamRendering]`.
3. Add its reads as `Articles/ArticleReader.cs` does, and register your class in `Program.cs`. Each read calls `PageCache.AddTags` with `CacheTags.TypeTag` for every type it returns or populates, and with `CacheTags.EntryTag` for the entry a page shows. The webhook can only reach a tagged page.
4. Map the type to its path in `Program.cs`, as `rendering.Routes.Map` does for `article`. Links in rich text, the preview and, with `Sitemap = true`, the sitemap use it. Add its pages to `Articles/CanonicalPaths.cs`, or each letter case of their paths is a cache entry of its own.
5. For a draft preview, read the draft with `IPreviewContext.ReadDraftAsync` before the published entry, and put `PreviewBridge` and the banner on the page, as `ArticleReader.cs` and `ArticlePage.razor` do. Add the type to the preview template of the host.
6. In the admin, under Administration, Roles, give the key's role `content.<type>.read`.

The blocks and nodes of rich text, and the class names of its elements, are in `Components/Articles/ArticleRichText.cs`.

### Locales and texts

The site's locales are in `FluentCms:Rendering:Locales` of `appsettings.json`, the default one first. A delivery key cannot read them from the host.

The texts of the interface, such as "Previous" and "Page not found", are in `Components/SiteTexts.cs`, one set for `en` and one for `fr`. For another locale, add a set and its line in `Sets`; the build fails while a text is missing. A locale without a set takes the one of its language, such as `fr` for `fr-CA`, and else the one of the default locale. The categories of the articles have their names there too, and a category without one shows its value.

## Deploy

```bash
dotnet publish -c Release
```

Copy the folder `bin/Release/net10.0/publish` to the server, which needs the ASP.NET Core 10 runtime, and run the site from inside that folder with the settings as environment variables:

```powershell
$env:ASPNETCORE_URLS = "http://localhost:5100"
$env:FluentCms__Url = "https://<host>"
$env:FluentCms__Key = "<key>"
$env:FluentCms__Rendering__Webhook__Secret = "<secret>"
$env:FluentCms__Rendering__Origin = "https://<site>"
$env:FluentCms__Rendering__Preview__AdminOrigin = "https://<admin host>"
dotnet Site.dll
```

```bash
export ASPNETCORE_URLS=http://localhost:5100
export FluentCms__Url=https://<host>
export FluentCms__Key=<key>
export FluentCms__Rendering__Webhook__Secret=<secret>
export FluentCms__Rendering__Origin=https://<site>
export FluentCms__Rendering__Preview__AdminOrigin=https://<admin host>
dotnet Site.dll
```

Without `ASPNETCORE_URLS` the published site listens on `http://localhost:5000`. A published site does not read user secrets. The build needs no FluentCMS host.

Or build a container image, which has the runtime in it. It listens on port 8080 and runs as a user that is not root:

```bash
docker build -t my-site .
docker run -d -p 127.0.0.1:5100:8080 --env-file <file> my-site
```

The file has the settings above, one `name=value` a line and without quotes, `ASPNETCORE_URLS` left out. Keep it out of the repository; `.gitignore` leaves out `*.env`. In the container, `localhost` is the container itself, so `FluentCms__Url` needs another name for a host on your machine, such as `http://host.docker.internal:5080`, and `FluentCms__Rendering__MediaUrl` the address that your browser loads the images from. `.dockerignore` names the files that the image is built from: add a new folder with code there.

`/health` answers 200 with `Healthy` while the site runs, for a proxy or an orchestrator. It does not read the host, since a site whose host is down still serves its cached pages. The image has no shell and no `HEALTHCHECK`, so let the orchestrator request the address.

- The site speaks plain HTTP here and does not redirect to HTTPS: put it behind a proxy that ends TLS. Webhooks and preview were tried with the published site behind a Cloudflare quick tunnel, which is such a proxy, on the machine of the host, before the starter moved to `FluentCMS.Rendering`. A deployment on a server, or behind IIS, was not tried.
- Behind such a proxy the site sees `http` and the proxy's address in each request. Its own pages do not depend on that: links and redirects are relative, and the canonical links and the sitemap use `FluentCms:Rendering:Origin`. The [limit on page reads](#limit-on-page-reads) needs the visitor's address, and code you add may need the scheme too, such as a sign-in, a redirect to HTTPS or `NavigationManager.NavigateTo`, which redirects to an absolute URL. For that, set `ASPNETCORE_FORWARDEDHEADERS_ENABLED` to `true`: the site then takes the scheme from `X-Forwarded-Proto` and the address from `X-Forwarded-For`. It takes the host from `Host`, which the proxy must pass on, and does not read `X-Forwarded-Host`. The setting trusts these headers from every caller, so it is safe only when nothing but the proxy can reach the site, and the proxy sets the headers itself in place of those a visitor sent. Otherwise leave it off, and call `UseForwardedHeaders` first in `Program.cs` with the proxy's address in `KnownProxies` (see [proxy servers and load balancers](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer)).
- The site expects to be at the root of its address, not under a path.
- For webhooks, the host must reach the site over `https`.
- For preview, the admin must be able to frame the site: set the preview template, the preview origin and `FluentCms:Rendering:Preview:AdminOrigin` to the deployed addresses.
- The visitor's browser loads images from `FluentCms:Url`, so that address must be public. If the site reads the host at a private address, set `FluentCms:Rendering:MediaUrl` to the public one.
- The output cache is in the memory of one instance. A webhook delivery reaches one instance, so the others keep their old pages. Several instances need a shared output cache store (`IOutputCacheStore`, see [output caching](https://learn.microsoft.com/aspnet/core/performance/caching/output)), which this starter does not configure.

## Versions and updates

- Every package is pinned to an exact version in `Directory.Packages.props`, and the `packages.lock.json` of the site and of the tests are committed.
- The `fluentcms` tool is pinned in `.config/dotnet-tools.json`.
- `global.json` asks for the .NET SDK 10.0.100 or a later 10.0 one.
- The Tailwind version and the SHA-256 of each platform's CLI are in `build/Tailwind.targets`.
- The base images of the `Dockerfile` are pinned by tag and digest. Keep the runtime's version the one of `Microsoft.AspNetCore.App.Internal.Assets`, the Blazor script. A server with another patch of ASP.NET Core 10 runs the site too.
- The GitHub actions are pinned by commit.

Dependabot opens pull requests each week for the NuGet packages, the .NET SDK, the base images and the GitHub actions. CI runs these, and so can you:

```bash
dotnet restore --locked-mode
dotnet format --verify-no-changes
dotnet build -c Release -warnaserror
dotnet restore tests/Site.Tests --locked-mode
dotnet format tests/Site.Tests --verify-no-changes
dotnet test --project tests/Site.Tests -c Release
npx --yes markdownlint-cli2@0.25.0 "**/*.md"
```

CI runs on Linux, Windows and macOS. It also starts the published site and requests `/robots.txt`, `/health`, the stylesheet and a missing page, which need no host, and on Linux it builds the image and starts it. The last command needs Node, and CI runs it on Linux only.

The tests start the site in memory on a stub of the FluentCMS host, so they need no host and no settings. The site does not depend on them. To do without them, delete the folder `tests/`, the package versions under "The tests only" in `Directory.Packages.props`, the `test` object in `global.json`, the folder in `.github/dependabot.yml`, and the steps of `.github/workflows/ci.yml` that name `tests/Site.Tests`.

Keep `FluentCMS.Client`, `FluentCMS.Rendering` and the tool at the version of your host, all three the same, and move them by hand once your host has the new version. A pull request of Dependabot for them is a notice only: it may leave out the tool, and it does not generate `Cms/` again. To move them, change the versions in `Directory.Packages.props`, then update the tool and the lock files, commit, and generate `Cms/` again:

```bash
dotnet tool update fluentcms.cli --version <version>
dotnet restore tests/Site.Tests --force-evaluate
```

The restore of the tests writes both lock files. Without the tests, it is `dotnet restore --force-evaluate`.

Dependabot does not see the Tailwind CLI. To move it, set `TailwindVersion` in `build/Tailwind.targets` and replace every `TailwindSha256` with the value from the `sha256sums.txt` of that release:

```powershell
curl.exe -sL https://github.com/tailwindlabs/tailwindcss/releases/download/v<version>/sha256sums.txt
```

```bash
curl -sL https://github.com/tailwindlabs/tailwindcss/releases/download/v<version>/sha256sums.txt
```

## Troubleshooting

**Port 5100 is taken.** The site stops with `Failed to bind to address http://127.0.0.1:5100: address already in use.` Choose another port, and use it in `FluentCms:Rendering:Origin`, the preview origin, the preview template and the webhook's address:

```bash
dotnet run -- --urls http://localhost:5101
```

**The site stops at start with `The setting FluentCms:Url is missing or invalid`, or the same for `FluentCms:Key`.** Set the named setting in user secrets or in its environment variable. User secrets are read in the Development environment only, which `dotnet run` uses.

**The site stops at start with `FluentCms:Rendering:Origin is not set`.** Set `FluentCms__Rendering__Origin` to the public origin of the site. `appsettings.Development.json` has it for `dotnet run` only.

**`docker compose ps` shows the host as unhealthy.** Look in `docker compose logs cms`. `The certificate data cannot be read with the provided password` means that `CERT_PASSWORD` in `.env` is not the password of `fluentcms-cert.pfx`: delete the file, export the certificate again with the password of `.env`, then run `docker compose up -d`. `Access to the path '/certs/https.pfx' is denied` means that the container cannot read the file: run `chmod 644 fluentcms-cert.pfx`, then `docker compose restart`.

**Creating the webhook fails with "The address is not a public one, and the server does not deliver to private networks" (`FCMS1562`).** `AllowPrivateNetworks` is off, or the host was not restarted after you set it.

**Creating the webhook fails with "Enter an absolute https address" (`FCMS1561`).** The host is not in Development, so the address must use `https`. For the Docker image, see [A local target](#a-local-target).

**A page answers 429.** One address asked for more pages than `Site:PageReadsPerMinute` allows. Behind a proxy that is every visitor together: see [Limit on page reads](#limit-on-page-reads).

## Security

[SECURITY.md](SECURITY.md) says how to report a vulnerability of the starter. Replace it with your own policy in your site.

## License

[MIT](LICENSE)
