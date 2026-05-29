# syntax=docker/dockerfile:1

ARG DOTNET_VERSION=10.0
ARG NODE_VERSION=20
ARG BUILD_CONFIGURATION=Release

FROM node:${NODE_VERSION}-bookworm-slim AS assets
WORKDIR /src/frontend/CineBase.Web

ENV PLAYWRIGHT_SKIP_BROWSER_DOWNLOAD=1

COPY ["frontend/CineBase.Web/package.json", "frontend/CineBase.Web/package-lock.json", "./"]

RUN npm ci

COPY ["frontend/CineBase.Web/tailwind.config.cjs", "frontend/CineBase.Web/tailwind.input.css", "frontend/CineBase.Web/copy-static-assets.mjs", "./"]
COPY ["frontend/CineBase.Web/wwwroot/", "./wwwroot/"]

RUN npm run build:assets

FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS restore
WORKDIR /src

COPY ["CineBase.slnx", "./"]
COPY ["frontend/CineBase.Web/CineBase.Web.csproj", "frontend/CineBase.Web/"]

RUN dotnet restore "frontend/CineBase.Web/CineBase.Web.csproj"

FROM restore AS publish
ARG BUILD_CONFIGURATION=Release

COPY frontend/CineBase.Web/ frontend/CineBase.Web/
COPY --from=assets /src/frontend/CineBase.Web/wwwroot/css/tailwind.css frontend/CineBase.Web/wwwroot/css/tailwind.css
COPY --from=assets /src/frontend/CineBase.Web/wwwroot/vendor frontend/CineBase.Web/wwwroot/vendor

RUN dotnet publish "frontend/CineBase.Web/CineBase.Web.csproj" \
    -c ${BUILD_CONFIGURATION} \
    -o /app/publish \
    -p:UseAppHost=false \
    --no-restore

RUN rm -f /app/publish/package.json \
    /app/publish/package-lock.json \
    /app/publish/copy-static-assets.mjs \
    /app/publish/tailwind.config.cjs \
    /app/publish/tailwind.input.css

FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION} AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=publish /app/publish ./

RUN chown -R ${APP_UID}:${APP_UID} /app

EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD ["curl", "--fail", "--silent", "--show-error", "http://127.0.0.1:8080/healthz"]

USER ${APP_UID}

ENTRYPOINT ["dotnet", "CineBase.Web.dll"]
