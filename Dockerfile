FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/Prescription.Domain/Prescription.Domain.csproj src/Prescription.Domain/
COPY src/Prescription.Application/Prescription.Application.csproj src/Prescription.Application/
COPY src/Prescription.Infrastructure/Prescription.Infrastructure.csproj src/Prescription.Infrastructure/
COPY src/Prescription.Api/Prescription.Api.csproj src/Prescription.Api/
RUN dotnet restore src/Prescription.Api/Prescription.Api.csproj

COPY src/Prescription.Domain/ src/Prescription.Domain/
COPY src/Prescription.Application/ src/Prescription.Application/
COPY src/Prescription.Infrastructure/ src/Prescription.Infrastructure/
COPY src/Prescription.Api/ src/Prescription.Api/
RUN dotnet publish src/Prescription.Api/Prescription.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .

USER $APP_UID
ENTRYPOINT ["dotnet", "Prescription.Api.dll"]
