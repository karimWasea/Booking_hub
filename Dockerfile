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
COPY ["src/BookingHub.Application/BookingHub.Application.csproj", "src/BookingHub.Application/"]
COPY ["src/BookingHub.Domain/BookingHub.Domain.csproj", "src/BookingHub.Domain/"]
COPY ["src/BookingHub.Infrastructure/BookingHub.Infrastructure.csproj", "src/BookingHub.Infrastructure/"]
RUN dotnet restore "src/BookingHub.Api/BookingHub.Api.csproj"

COPY src/BookingHub.Api/ src/BookingHub.Api/
COPY src/BookingHub.Application/ src/BookingHub.Application/
COPY src/BookingHub.Domain/ src/BookingHub.Domain/
COPY src/BookingHub.Infrastructure/ src/BookingHub.Infrastructure/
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
