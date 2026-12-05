# syntax=docker/dockerfile:1

FROM node:22-alpine AS web-build
WORKDIR /web

COPY src/BookingHub.Web/package.json src/BookingHub.Web/package-lock.json ./
RUN npm ci

COPY src/BookingHub.Web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/BookingHub.Api/BookingHub.Api.csproj", "src/BookingHub.Api/"]
COPY ["src/BuildingBlocks/BuildingBlocks.Domain/BuildingBlocks.Domain.csproj", "src/BuildingBlocks/BuildingBlocks.Domain/"]
COPY ["src/BuildingBlocks/BuildingBlocks.Application/BuildingBlocks.Application.csproj", "src/BuildingBlocks/BuildingBlocks.Application/"]
COPY ["src/BuildingBlocks/BuildingBlocks.Infrastructure/BuildingBlocks.Infrastructure.csproj", "src/BuildingBlocks/BuildingBlocks.Infrastructure/"]
COPY ["src/BuildingBlocks/BuildingBlocks.Web/BuildingBlocks.Web.csproj", "src/BuildingBlocks/BuildingBlocks.Web/"]
COPY ["src/Modules/Catalog/Catalog.Domain/Catalog.Domain.csproj", "src/Modules/Catalog/Catalog.Domain/"]
COPY ["src/Modules/Catalog/Catalog.Application/Catalog.Application.csproj", "src/Modules/Catalog/Catalog.Application/"]
COPY ["src/Modules/Catalog/Catalog.Infrastructure/Catalog.Infrastructure.csproj", "src/Modules/Catalog/Catalog.Infrastructure/"]
COPY ["src/Modules/Catalog/Catalog.Contracts/Catalog.Contracts.csproj", "src/Modules/Catalog/Catalog.Contracts/"]
COPY ["src/Modules/Catalog/Catalog.Api/Catalog.Api.csproj", "src/Modules/Catalog/Catalog.Api/"]
COPY ["src/Modules/Booking/Booking.Domain/Booking.Domain.csproj", "src/Modules/Booking/Booking.Domain/"]
COPY ["src/Modules/Booking/Booking.Application/Booking.Application.csproj", "src/Modules/Booking/Booking.Application/"]
COPY ["src/Modules/Booking/Booking.Infrastructure/Booking.Infrastructure.csproj", "src/Modules/Booking/Booking.Infrastructure/"]
COPY ["src/Modules/Booking/Booking.Contracts/Booking.Contracts.csproj", "src/Modules/Booking/Booking.Contracts/"]
COPY ["src/Modules/Booking/Booking.Api/Booking.Api.csproj", "src/Modules/Booking/Booking.Api/"]
COPY ["src/Modules/Search/Search.Domain/Search.Domain.csproj", "src/Modules/Search/Search.Domain/"]
COPY ["src/Modules/Search/Search.Application/Search.Application.csproj", "src/Modules/Search/Search.Application/"]
COPY ["src/Modules/Search/Search.Infrastructure/Search.Infrastructure.csproj", "src/Modules/Search/Search.Infrastructure/"]
COPY ["src/Modules/Search/Search.Contracts/Search.Contracts.csproj", "src/Modules/Search/Search.Contracts/"]
COPY ["src/Modules/Search/Search.Api/Search.Api.csproj", "src/Modules/Search/Search.Api/"]
COPY ["src/Modules/Notifications/Notifications.Domain/Notifications.Domain.csproj", "src/Modules/Notifications/Notifications.Domain/"]
COPY ["src/Modules/Notifications/Notifications.Application/Notifications.Application.csproj", "src/Modules/Notifications/Notifications.Application/"]
COPY ["src/Modules/Notifications/Notifications.Infrastructure/Notifications.Infrastructure.csproj", "src/Modules/Notifications/Notifications.Infrastructure/"]
COPY ["src/Modules/Notifications/Notifications.Contracts/Notifications.Contracts.csproj", "src/Modules/Notifications/Notifications.Contracts/"]
COPY ["src/Modules/Notifications/Notifications.Api/Notifications.Api.csproj", "src/Modules/Notifications/Notifications.Api/"]
COPY ["src/Modules/Tenants/Tenants.Domain/Tenants.Domain.csproj", "src/Modules/Tenants/Tenants.Domain/"]
COPY ["src/Modules/Tenants/Tenants.Application/Tenants.Application.csproj", "src/Modules/Tenants/Tenants.Application/"]
COPY ["src/Modules/Tenants/Tenants.Infrastructure/Tenants.Infrastructure.csproj", "src/Modules/Tenants/Tenants.Infrastructure/"]
COPY ["src/Modules/Tenants/Tenants.Contracts/Tenants.Contracts.csproj", "src/Modules/Tenants/Tenants.Contracts/"]
COPY ["src/Modules/Tenants/Tenants.Api/Tenants.Api.csproj", "src/Modules/Tenants/Tenants.Api/"]
RUN dotnet restore "src/BookingHub.Api/BookingHub.Api.csproj"

COPY src/BookingHub.Api/ src/BookingHub.Api/
COPY src/BuildingBlocks/ src/BuildingBlocks/
COPY src/Modules/ src/Modules/
RUN dotnet publish "src/BookingHub.Api/BookingHub.Api.csproj" \
    --configuration Release \
    --output /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS final
WORKDIR /app
EXPOSE 8080

ENV DOTNET_RUNNING_IN_CONTAINER=true \
    DOTNET_NOLOGO=true

COPY --from=build /app/publish .
COPY --from=web-build /web/dist/bookinghub-web/browser ./wwwroot
USER $APP_UID

ENTRYPOINT ["dotnet", "BookingHub.Api.dll"]
