# Blocks — Blazor Server (.NET 10) on Azure Container Apps
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Blocks.csproj ./
RUN dotnet restore Blocks.csproj
COPY . ./
# No --no-restore: a csproj-only restore drops the framework static web
# assets (_framework/blazor.web.js) from the publish manifest, which
# leaves the Blazor circuit dead. Restore again with the full source
# present (packages are already cached from the layer above).
RUN dotnet publish Blocks.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish ./
# ProjectStore writes App_Data/projects at runtime; the app user must own it
RUN mkdir -p /app/App_Data/projects && chown -R $APP_UID:$APP_UID /app/App_Data
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Blocks.dll"]
