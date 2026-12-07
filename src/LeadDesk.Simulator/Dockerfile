# Booking-platform simulator. Build from the repository root: docker build -f src/LeadDesk.Simulator/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

COPY src/LeadDesk.Simulator/LeadDesk.Simulator.csproj src/LeadDesk.Simulator/
RUN dotnet restore src/LeadDesk.Simulator/LeadDesk.Simulator.csproj

COPY src/LeadDesk.Simulator/ src/LeadDesk.Simulator/
RUN dotnet publish src/LeadDesk.Simulator/LeadDesk.Simulator.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "LeadDesk.Simulator.dll"]
