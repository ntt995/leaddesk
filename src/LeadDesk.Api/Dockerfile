# LeadDesk API. Build from the repository root: docker build -f src/LeadDesk.Api/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

# Restore first, from the project files only, so code changes reuse the cached packages.
COPY src/LeadDesk.Domain/LeadDesk.Domain.csproj src/LeadDesk.Domain/
COPY src/LeadDesk.Application/LeadDesk.Application.csproj src/LeadDesk.Application/
COPY src/LeadDesk.Infrastructure/LeadDesk.Infrastructure.csproj src/LeadDesk.Infrastructure/
COPY src/LeadDesk.Api/LeadDesk.Api.csproj src/LeadDesk.Api/
RUN dotnet restore src/LeadDesk.Api/LeadDesk.Api.csproj

COPY src/ src/
RUN dotnet publish src/LeadDesk.Api/LeadDesk.Api.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# The aspnet image listens on 8080; run as its non-root "app" user.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "LeadDesk.Api.dll"]
