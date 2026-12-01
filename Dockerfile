FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY .editorconfig global.json Directory.Build.props Directory.Packages.props Saas.Prescription.sln ./
COPY src/Prescription.Domain/Prescription.Domain.csproj src/Prescription.Domain/
COPY src/Prescription.Application/Prescription.Application.csproj src/Prescription.Application/
COPY src/Prescription.Infrastructure/Prescription.Infrastructure.csproj src/Prescription.Infrastructure/
COPY src/Prescription.Api/Prescription.Api.csproj src/Prescription.Api/
COPY tests/Prescription.UnitTests/Prescription.UnitTests.csproj tests/Prescription.UnitTests/
COPY tests/Prescription.IntegrationTests/Prescription.IntegrationTests.csproj tests/Prescription.IntegrationTests/
RUN dotnet restore Saas.Prescription.sln

COPY src/ src/
COPY protos/ protos/
COPY tests/ tests/
RUN dotnet build Saas.Prescription.sln --configuration Release --no-restore

FROM build AS test
RUN dotnet test tests/Prescription.UnitTests/Prescription.UnitTests.csproj --configuration Release --no-build --verbosity normal

FROM build AS publish
RUN dotnet publish src/Prescription.Api/Prescription.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=publish /app/publish .

USER $APP_UID
ENTRYPOINT ["dotnet", "Prescription.Api.dll"]
