# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY PantryWeb.csproj ./
RUN dotnet restore PantryWeb.csproj

COPY . .
RUN dotnet publish PantryWeb.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_EnableDiagnostics=0

RUN mkdir -p /app/Data /app/App_Data
COPY --from=build /app/publish ./

EXPOSE 8080
ENTRYPOINT ["dotnet", "PantryWeb.dll"]
