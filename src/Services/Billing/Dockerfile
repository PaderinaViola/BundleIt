FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/Services/Billing/EShopService.Billing.Domain/EShopService.Billing.Domain.csproj", "src/Services/Billing/EShopService.Billing.Domain/"]
COPY ["src/Services/Billing/EShopService.Billing.Application/EShopService.Billing.Application.csproj", "src/Services/Billing/EShopService.Billing.Application/"]
COPY ["src/Services/Billing/EShopService.Billing.Infrastructure/EShopService.Billing.Infrastructure.csproj", "src/Services/Billing/EShopService.Billing.Infrastructure/"]
COPY ["src/Services/Billing/EShopService.Billing.Presentation/EShopService.Billing.Presentation.csproj", "src/Services/Billing/EShopService.Billing.Presentation/"]

RUN dotnet restore "src/Services/Billing/EShopService.Billing.Presentation/EShopService.Billing.Presentation.csproj"

COPY ["src/Services/Billing/", "src/Services/Billing/"]
RUN dotnet publish "src/Services/Billing/EShopService.Billing.Presentation/EShopService.Billing.Presentation.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
USER $APP_UID
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "EShopService.Billing.Presentation.dll"]

