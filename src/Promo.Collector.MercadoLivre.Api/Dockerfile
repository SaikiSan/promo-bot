FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG configuration=Release
WORKDIR /src
COPY ["global.json", "Directory.Build.props", "Directory.Packages.props", ".editorconfig", "./"]
COPY ["src/Promo.Contracts/Promo.Contracts.csproj", "src/Promo.Contracts/"]
COPY ["src/Promo.Collectors.Core/Promo.Collectors.Core.csproj", "src/Promo.Collectors.Core/"]
COPY ["src/Promo.Collector.MercadoLivre.Infrastructure/Promo.Collector.MercadoLivre.Infrastructure.csproj", "src/Promo.Collector.MercadoLivre.Infrastructure/"]
COPY ["src/Promo.Collector.MercadoLivre.Api/Promo.Collector.MercadoLivre.Api.csproj", "src/Promo.Collector.MercadoLivre.Api/"]
RUN dotnet restore "src/Promo.Collector.MercadoLivre.Api/Promo.Collector.MercadoLivre.Api.csproj"
COPY src/ src/
WORKDIR "/src/src/Promo.Collector.MercadoLivre.Api"
RUN dotnet publish "Promo.Collector.MercadoLivre.Api.csproj" -c $configuration -o /app/publish --no-restore /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
USER app
ENTRYPOINT ["dotnet", "Promo.Collector.MercadoLivre.Api.dll"]
