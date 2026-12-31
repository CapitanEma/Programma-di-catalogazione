FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY src/MagicCatalog.Web/MagicCatalog.Web.csproj src/MagicCatalog.Web/
RUN dotnet restore src/MagicCatalog.Web
COPY src/ src/
RUN dotnet publish src/MagicCatalog.Web -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# La cartella esiste già con il proprietario giusto, così il volume è scrivibile senza essere root.
RUN mkdir -p /data/keys /data/images && chown -R $APP_UID /data
ENV DataProtection__KeysPath=/data/keys
ENV Images__Path=/data/images
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "MagicCatalog.Web.dll"]
