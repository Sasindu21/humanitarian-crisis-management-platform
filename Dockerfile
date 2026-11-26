# HUMANAID production image: React frontend + ASP.NET Core API in one container.
# Build:  docker build -t humanaid:local .
# Secrets are NEVER baked into the image; supply them at runtime (see deploy/.env.example).

# ---- 1. Frontend build ------------------------------------------------------------------------
FROM node:24-alpine AS frontend
WORKDIR /src/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY frontend/ ./
RUN npm run build

# ---- 2. API build and publish ------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS backend
WORKDIR /src
COPY backend/HumanitarianCrisis.Api.csproj backend/
RUN dotnet restore backend/HumanitarianCrisis.Api.csproj
COPY backend/ backend/
RUN dotnet publish backend/HumanitarianCrisis.Api.csproj -c Release -o /app --no-restore \
 && rm -f /app/appsettings.Development.json \
 && rm -rf /app/wwwroot
COPY --from=frontend /src/frontend/dist /app/wwwroot

# ---- 3. Runtime --------------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    DataProtection__KeysPath=/var/lib/humanaid/keys \
    DOTNET_gcServer=0
COPY --from=backend /app ./
RUN mkdir -p /var/lib/humanaid/keys && chown -R app:app /var/lib/humanaid
# The aspnet image's non-root "app" user; the API never needs root.
USER app
EXPOSE 8080
# Probes: GET /health/live (process) and GET /health/ready (database). The runtime image has no curl, so
# configure them in the orchestrator or reverse proxy rather than with a Dockerfile HEALTHCHECK.
ENTRYPOINT ["dotnet", "HumanitarianCrisis.Api.dll"]
