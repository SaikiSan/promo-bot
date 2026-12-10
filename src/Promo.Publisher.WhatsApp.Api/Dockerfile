FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG configuration=Release
WORKDIR /src
COPY ["global.json", "Directory.Build.props", "Directory.Packages.props", ".editorconfig", "./"]
COPY ["src/Promo.Contracts/Promo.Contracts.csproj", "src/Promo.Contracts/"]
COPY ["src/Promo.Publisher.WhatsApp.Domain/Promo.Publisher.WhatsApp.Domain.csproj", "src/Promo.Publisher.WhatsApp.Domain/"]
COPY ["src/Promo.Publisher.WhatsApp.Application/Promo.Publisher.WhatsApp.Application.csproj", "src/Promo.Publisher.WhatsApp.Application/"]
COPY ["src/Promo.Publisher.WhatsApp.Infrastructure/Promo.Publisher.WhatsApp.Infrastructure.csproj", "src/Promo.Publisher.WhatsApp.Infrastructure/"]
COPY ["src/Promo.Publisher.WhatsApp.Api/Promo.Publisher.WhatsApp.Api.csproj", "src/Promo.Publisher.WhatsApp.Api/"]
RUN dotnet restore "src/Promo.Publisher.WhatsApp.Api/Promo.Publisher.WhatsApp.Api.csproj"
COPY src/ src/
WORKDIR "/src/src/Promo.Publisher.WhatsApp.Api"
RUN dotnet publish "Promo.Publisher.WhatsApp.Api.csproj" -c $configuration -o /app/publish --no-restore /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
USER app
ENTRYPOINT ["dotnet", "Promo.Publisher.WhatsApp.Api.dll"]
