# syntax=docker/dockerfile:1

# The rules engine. Rule Studio has Dockerfile.studio, its database migrations Dockerfile.migrate.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

# Project files first, so that restored packages are cached until a dependency changes.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/RulesEngine.Domain/RulesEngine.Domain.csproj src/RulesEngine.Domain/
COPY src/RulesEngine.Application/RulesEngine.Application.csproj src/RulesEngine.Application/
COPY src/RulesEngine.Rules/RulesEngine.Rules.csproj src/RulesEngine.Rules/
COPY src/RulesEngine.Infrastructure/RulesEngine.Infrastructure.csproj src/RulesEngine.Infrastructure/
COPY src/RulesEngine.Api/RulesEngine.Api.csproj src/RulesEngine.Api/
RUN dotnet restore src/RulesEngine.Api/RulesEngine.Api.csproj

# The engine's sources only: a change to Rule Studio leaves this image as it is.
COPY src/RulesEngine.Domain/ src/RulesEngine.Domain/
COPY src/RulesEngine.Application/ src/RulesEngine.Application/
COPY src/RulesEngine.Rules/ src/RulesEngine.Rules/
COPY src/RulesEngine.Infrastructure/ src/RulesEngine.Infrastructure/
COPY src/RulesEngine.Api/ src/RulesEngine.Api/
RUN dotnet publish src/RulesEngine.Api/RulesEngine.Api.csproj \
    --configuration Release --no-restore --output /publish -p:UseAppHost=false

# Chiseled: no shell and no package manager, so there is no HEALTHCHECK. Probe /health/live and /health/ready.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled AS final
WORKDIR /app
COPY --from=build /publish ./

# The rule sets are baked in; mount a folder over /app/rulesets to replace them.
# TLS ends at the API gateway. This port must not be reachable except through it.
# ASPNETCORE_ENVIRONMENT=Development accepts unproven callers (DevAuth): local use only.
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

# The non-root user that the .NET images define.
USER $APP_UID
ENTRYPOINT ["dotnet", "RulesEngine.Api.dll"]
