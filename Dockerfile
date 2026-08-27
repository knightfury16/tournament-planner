# Single-image deployment. The Angular bundle is compiled here and then served by
# the ASP.NET host itself, so the app and the API share one origin. That is what
# keeps the Identity auth cookie first-party; split across two domains it would
# need SameSite=None, which Safari and Firefox block, breaking login.

# ---------------------------------------------------------------------------
# Stage 1 - build the Angular front end
# ---------------------------------------------------------------------------
FROM node:22-alpine AS frontend
WORKDIR /src

# Manifests first, so the dependency layer is cached independently of source
# changes. npm ci installs exactly what package-lock.json pins.
COPY TournamentPlanner.Interactor/package.json TournamentPlanner.Interactor/package-lock.json ./
RUN npm ci

COPY TournamentPlanner.Interactor/ ./

# Production configuration swaps in environment.prod.ts, whose API base URL is
# the relative /api that the same-origin deployment requires.
RUN npx ng build --configuration production

# ---------------------------------------------------------------------------
# Stage 2 - build and publish the .NET API
# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend
WORKDIR /src

# Restore from the project files alone so that editing source does not
# invalidate the slow NuGet restore layer.
COPY tournament-planner.sln ./
COPY TournamentPlanner.Api/TournamentPlanner.Api.csproj                       TournamentPlanner.Api/
COPY TournamentPlanner.Application/TournamentPlanner.Application.csproj       TournamentPlanner.Application/
COPY TournamentPlanner.DataModeling/TournamentPlanner.DataModeling.csproj     TournamentPlanner.DataModeling/
COPY TournamentPlanner.Domain/TournamentPlanner.Domain.csproj                 TournamentPlanner.Domain/
COPY TournamentPlanner.Identity/TournamentPlanner.Identity.csproj             TournamentPlanner.Identity/
COPY TournamentPlanner.Identity.Model/TournamentPlanner.Identity.Model.csproj TournamentPlanner.Identity.Model/
COPY TournamentPlanner.Infrastructure/TournamentPlanner.Infrastructure.csproj TournamentPlanner.Infrastructure/
COPY TournamentPlanner.Mediator/TournamentPlanner.Mediator.csproj             TournamentPlanner.Mediator/
RUN dotnet restore TournamentPlanner.Api/TournamentPlanner.Api.csproj

# Only the projects the API actually needs. The test project is deliberately
# absent: it is not part of the runtime image and it expects a test database.
COPY TournamentPlanner.Api/            TournamentPlanner.Api/
COPY TournamentPlanner.Application/    TournamentPlanner.Application/
COPY TournamentPlanner.DataModeling/   TournamentPlanner.DataModeling/
COPY TournamentPlanner.Domain/         TournamentPlanner.Domain/
COPY TournamentPlanner.Identity/       TournamentPlanner.Identity/
COPY TournamentPlanner.Identity.Model/ TournamentPlanner.Identity.Model/
COPY TournamentPlanner.Infrastructure/ TournamentPlanner.Infrastructure/
COPY TournamentPlanner.Mediator/       TournamentPlanner.Mediator/

# Drop the compiled front end into wwwroot so dotnet publish carries it along.
COPY --from=frontend /src/dist/tournament-planner.interactor/browser/ TournamentPlanner.Api/wwwroot/

RUN dotnet publish TournamentPlanner.Api/TournamentPlanner.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

# ---------------------------------------------------------------------------
# Stage 3 - runtime
# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

# Run as the image's non-root user rather than as root.
USER $APP_UID

COPY --from=backend /app/publish ./

ENV ASPNETCORE_ENVIRONMENT=Production
# Most hosts inject the port to listen on as PORT. 8080 matches the aspnet image
# default and acts as the fallback.
ENV PORT=8080
EXPOSE 8080

# sh -c is required so ${PORT} is expanded at container start, which is when the
# platform has actually set it. exec keeps dotnet as PID 1 so it receives SIGTERM
# and shuts down cleanly.
ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://+:${PORT} exec dotnet TournamentPlanner.Api.dll"]
