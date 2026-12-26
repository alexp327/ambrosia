# The api and migrator run this same image; only the entrypoint differs.
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

# Shared build settings, including warnings-as-errors and the target framework.
COPY Directory.Build.props ./
COPY Ambrosia.Api/Ambrosia.Api.csproj Ambrosia.Api/
RUN dotnet restore Ambrosia.Api/Ambrosia.Api.csproj

COPY Ambrosia.Api/ Ambrosia.Api/
# The OpenAPI document is committed, not shipped, and writing it would boot the
# app inside the build for no benefit.
RUN dotnet publish Ambrosia.Api/Ambrosia.Api.csproj -c Release -o /app \
    -p:GenerateOpenApiDocumentOnBuild=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app

# ICU because comparing a search with its results ignores accents. Without it
# .NET leaves accented letters as they are; the project file turns that into a
# failure to start.
RUN apk add --no-cache curl krb5-libs icu-libs
COPY --from=build /app .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID

ENTRYPOINT ["dotnet", "Ambrosia.Api.dll"]
