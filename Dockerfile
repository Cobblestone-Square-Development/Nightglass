# Nightglass: one image serving the game server and the phone/TV web app.
#   docker build -t nightglass .
#   docker run -p 8080:8080 nightglass

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first (cached until a project file changes).
COPY global.json Nightglass.slnx ./
COPY src/Nightglass.Engine/Nightglass.Engine.csproj src/Nightglass.Engine/
COPY src/Nightglass.Contracts/Nightglass.Contracts.csproj src/Nightglass.Contracts/
COPY src/Nightglass.Web/Nightglass.Web.csproj src/Nightglass.Web/
COPY src/Nightglass.Server/Nightglass.Server.csproj src/Nightglass.Server/
RUN dotnet restore src/Nightglass.Server/Nightglass.Server.csproj

COPY src/ src/
RUN dotnet publish src/Nightglass.Server/Nightglass.Server.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_gcServer=0
EXPOSE 8080
# The base image provides a non-root "app" user.
USER $APP_UID
ENTRYPOINT ["dotnet", "Nightglass.Server.dll"]
