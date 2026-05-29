# syntax=docker/dockerfile:1

ARG DOTNET_VERSION=10.0
ARG BUILD_CONFIGURATION=Release

FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS restore
WORKDIR /src

COPY ["CineBase.slnx", "./"]
COPY ["backend/FilmAPI/FilmAPI.csproj", "backend/FilmAPI/"]
COPY ["backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj", "backend/scripts/FilmApiSeeder/"]

RUN dotnet restore "backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj"

FROM restore AS publish
ARG BUILD_CONFIGURATION=Release

COPY backend/FilmAPI/ backend/FilmAPI/
COPY backend/scripts/FilmApiSeeder/ backend/scripts/FilmApiSeeder/

RUN dotnet publish "backend/scripts/FilmApiSeeder/FilmApiSeeder.csproj" \
    -c ${BUILD_CONFIGURATION} \
    -o /app/publish \
    -p:UseAppHost=false \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION} AS final
WORKDIR /app

ENV DB_USE_AUTODETECT=false \
    DB_SERVER_VERSION=10.11.0-mariadb \
    SEED_SOURCE_MODE=snapshot \
    SEED_SNAPSHOT_FILE=/app/data/catalog-snapshot.json

COPY --from=publish /app/publish ./

RUN chown -R ${APP_UID}:${APP_UID} /app

USER ${APP_UID}

ENTRYPOINT ["dotnet", "FilmApiSeeder.dll"]
