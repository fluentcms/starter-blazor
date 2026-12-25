# syntax=docker/dockerfile:1
# The site. Build it in this folder; it needs no FluentCMS host and no settings:
#   docker build -t my-site .

# The SDK runs on the build machine and the site is the same on every architecture, so no emulation is needed for another.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0.405@sha256:20ea3ff66cb468380b277c332b64cf816a385e44179a11f43fbd9385de4b0f60 AS build
WORKDIR /src

COPY global.json Directory.Packages.props Site.csproj packages.lock.json ./
COPY build/ build/
RUN dotnet restore --locked-mode

COPY . .
RUN dotnet publish -c Release --no-restore -o /app -p:UseAppHost=false

# Chiseled: no shell, no package manager, a non-root user. The extra variant has the ICU and time zone data that the dates
# of the pages need. The runtime has the version of Microsoft.AspNetCore.App.Internal.Assets in Directory.Packages.props.
FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble-chiseled-extra@sha256:d423e62cc92855b5bfcd0ddde7d03d11731d5e689ec82f7e93a1756302a400a8
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Site.dll"]
