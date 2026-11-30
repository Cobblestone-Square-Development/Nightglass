# Nightglass: one image serving the game server and the phone/TV web app.
# Published as ghcr.io/cobblestone-square-development/nightglass (see .github/workflows/release.yml).
#   docker run -d -p 8080:8080 ghcr.io/cobblestone-square-development/nightglass
# or build it yourself:
#   docker build -t nightglass .

# The build output is platform-independent (.NET IL + WebAssembly), so the SDK stage always runs on the
# builder's own architecture; only the small runtime stage differs per platform. No emulation needed.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first (cached until a project file changes).
COPY global.json Nightglass.slnx Directory.Build.props ./
COPY src/Nightglass.Engine/Nightglass.Engine.csproj src/Nightglass.Engine/
COPY src/Nightglass.Contracts/Nightglass.Contracts.csproj src/Nightglass.Contracts/
COPY src/Nightglass.Web/Nightglass.Web.csproj src/Nightglass.Web/
COPY src/Nightglass.Server/Nightglass.Server.csproj src/Nightglass.Server/
RUN dotnet restore src/Nightglass.Server/Nightglass.Server.csproj

COPY src/ src/
# Set by the release workflow from the git tag, e.g. --build-arg VERSION=1.2.3
ARG VERSION=0.0.0-dev
RUN dotnet publish src/Nightglass.Server/Nightglass.Server.csproj -c Release -o /app --no-restore -p:Version=$VERSION

FROM mcr.microsoft.com/dotnet/aspnet:10.0
LABEL org.opencontainers.image.source="https://github.com/Cobblestone-Square-Development/Nightglass" \
      org.opencontainers.image.description="Nightglass: a one-night hidden-role party game for phones and a TV."
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_gcServer=0
EXPOSE 8080
# The base image provides a non-root "app" user.
USER $APP_UID
ENTRYPOINT ["dotnet", "Nightglass.Server.dll"]
