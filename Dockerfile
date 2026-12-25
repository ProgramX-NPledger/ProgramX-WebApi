FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src
COPY Directory.Packages.props global.json ./
COPY src-webapi/ ./src-webapi/
RUN dotnet restore src-webapi/ProgramX.sln
RUN dotnet publish src-webapi/src/ProgramX.Api/ProgramX.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS final
RUN apk add --no-cache icu-libs icu-data-full tzdata
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false
USER $APP_UID
ENTRYPOINT ["dotnet", "ProgramX.Api.dll"]
