FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/Services/Bundles/EShopService.Bundles.Domain/EShopService.Bundles.Domain.csproj", "src/Services/Bundles/EShopService.Bundles.Domain/"]
COPY ["src/Services/Bundles/EShopService.Bundles.Application/EShopService.Bundles.Application.csproj", "src/Services/Bundles/EShopService.Bundles.Application/"]
COPY ["src/Services/Bundles/EShopService.Bundles.Infrastructure/EShopService.Bundles.Infrastructure.csproj", "src/Services/Bundles/EShopService.Bundles.Infrastructure/"]
COPY ["src/Services/Bundles/EShopService.Bundles.Presentation/EShopService.Bundles.Presentation.csproj", "src/Services/Bundles/EShopService.Bundles.Presentation/"]

RUN dotnet restore "src/Services/Bundles/EShopService.Bundles.Presentation/EShopService.Bundles.Presentation.csproj"

COPY ["src/Services/Bundles/", "src/Services/Bundles/"]
RUN dotnet publish "src/Services/Bundles/EShopService.Bundles.Presentation/EShopService.Bundles.Presentation.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
USER $APP_UID
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "EShopService.Bundles.Presentation.dll"]

