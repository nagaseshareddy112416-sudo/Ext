FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY Reproduce.slnx ./
COPY src/Reproduce.Domain/Reproduce.Domain.csproj src/Reproduce.Domain/
COPY src/Reproduce.Application/Reproduce.Application.csproj src/Reproduce.Application/
COPY src/Reproduce.Infrastructure/Reproduce.Infrastructure.csproj src/Reproduce.Infrastructure/
COPY src/Reproduce.API/Reproduce.API.csproj src/Reproduce.API/
RUN dotnet restore src/Reproduce.API/Reproduce.API.csproj

COPY src/ src/
RUN dotnet publish src/Reproduce.API/Reproduce.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/playwright/dotnet:v1.49.0-jammy AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 10000
ENTRYPOINT ["dotnet", "Reproduce.API.dll"]
