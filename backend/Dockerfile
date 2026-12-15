# Build stage: restore before copying the code, so the package layer is reused until the project file changes.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ExamSphere.Api.csproj ./
RUN dotnet restore
COPY . ./
RUN dotnet publish --configuration Release --no-restore --output /app -p:UseAppHost=false

# Runtime stage: the ASP.NET Core runtime only, running as the image's non-root "app" user on port 8080.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
# curl: the runtime image has no HTTP client, and the health checks need one.
# tini: as process 1, a crashed .NET process keeps running at full CPU; under tini it exits and the container stops.
RUN apt-get update \
    && apt-get install --yes --no-install-recommends curl tini \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app ./
USER $APP_UID
EXPOSE 8080
# Liveness: the process answers. Readiness (/health/ready) also needs the database and is left to the orchestrator.
HEALTHCHECK --interval=30s --timeout=3s --start-period=30s \
    CMD curl --fail --silent http://localhost:8080/health/live || exit 1
ENTRYPOINT ["tini", "--", "dotnet", "ExamSphere.Api.dll"]
