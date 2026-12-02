FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

# Npgsql probes for GSSAPI support on startup; the slim base image omits it,
# which otherwise logs a spurious "cannot open shared object file" error.
RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY ["src/LifePuzzle.Api/LifePuzzle.Api.csproj", "src/LifePuzzle.Api/"]
COPY ["src/LifePuzzle.Application/LifePuzzle.Application.csproj", "src/LifePuzzle.Application/"]
COPY ["src/LifePuzzle.Infrastructure/LifePuzzle.Infrastructure.csproj", "src/LifePuzzle.Infrastructure/"]
COPY ["src/LifePuzzle.Domain/LifePuzzle.Domain.csproj", "src/LifePuzzle.Domain/"]
COPY ["src/LifePuzzle.Contracts/LifePuzzle.Contracts.csproj", "src/LifePuzzle.Contracts/"]
RUN dotnet restore "src/LifePuzzle.Api/LifePuzzle.Api.csproj"

COPY src/ src/
WORKDIR "/src/src/LifePuzzle.Api"
RUN dotnet build "LifePuzzle.Api.csproj" -c $BUILD_CONFIGURATION -o /app/build --no-restore

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "LifePuzzle.Api.csproj" -c $BUILD_CONFIGURATION -o /app/publish --no-restore /p:UseAppHost=false

# EF Core migration bundle, run as a Cloud Run job before deploying a new API revision:
#   docker build --target migrations -t lifepuzzle-migrations .
#   docker run -e MIGRATIONS_CONNECTION_STRING="<direct Neon connection string>" lifepuzzle-migrations
FROM build AS migrations-build
WORKDIR /src
COPY .config/ .config/
RUN dotnet tool restore
RUN dotnet ef migrations bundle \
    --project src/LifePuzzle.Infrastructure \
    --startup-project src/LifePuzzle.Api \
    --self-contained -r linux-x64 \
    -o /app/efbundle

FROM mcr.microsoft.com/dotnet/runtime-deps:10.0 AS migrations
WORKDIR /app
COPY --from=migrations-build /app/efbundle .
ENTRYPOINT ["/bin/sh", "-c", "exec /app/efbundle --connection \"$MIGRATIONS_CONNECTION_STRING\""]

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "LifePuzzle.Api.dll"]
