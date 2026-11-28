# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/BookingHub.Api/BookingHub.Api.csproj", "src/BookingHub.Api/"]
COPY ["src/BookingHub.Application/BookingHub.Application.csproj", "src/BookingHub.Application/"]
COPY ["src/BookingHub.Domain/BookingHub.Domain.csproj", "src/BookingHub.Domain/"]
COPY ["src/BookingHub.Infrastructure/BookingHub.Infrastructure.csproj", "src/BookingHub.Infrastructure/"]
RUN dotnet restore "src/BookingHub.Api/BookingHub.Api.csproj"

COPY . .
RUN dotnet publish "src/BookingHub.Api/BookingHub.Api.csproj" \
    --configuration Release \
    --output /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS final
WORKDIR /app
EXPOSE 8080

ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_RUNNING_IN_CONTAINER=true \
    DOTNET_NOLOGO=true

COPY --from=build /app/publish .
USER $APP_UID

ENTRYPOINT ["dotnet", "BookingHub.Api.dll"]
