# syntax=docker/dockerfile:1

ARG DOTNET_VERSION=10.0
ARG BUILD_CONFIGURATION=Release

FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS restore
WORKDIR /src

COPY ["CineBase.slnx", "./"]
COPY ["backend/FilmAPI/FilmAPI.csproj", "backend/FilmAPI/"]

RUN dotnet restore "backend/FilmAPI/FilmAPI.csproj"

FROM restore AS publish
ARG BUILD_CONFIGURATION=Release

COPY backend/FilmAPI/ backend/FilmAPI/

RUN dotnet publish "backend/FilmAPI/FilmAPI.csproj" \
    -c ${BUILD_CONFIGURATION} \
    -o /app/publish \
    -p:UseAppHost=false \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION} AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=publish /app/publish ./

RUN mkdir -p /app/wwwroot/media/covers \
    && chown -R ${APP_UID}:${APP_UID} /app

EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD ["curl", "--fail", "--silent", "--show-error", "http://127.0.0.1:8080/api/health/ready"]

USER ${APP_UID}

ENTRYPOINT ["dotnet", "FilmAPI.dll"]
