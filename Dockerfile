# 1. Build Stage with .NET 10 SDK
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy project file and restore dependencies
COPY ["MyApi.csproj", "./"]
RUN dotnet restore "MyApi.csproj"

# Copy full source and publish
COPY . .
RUN dotnet publish "MyApi.csproj" -c Release -o /app/publish /p:UseAppHost=false

# 2. Runtime Stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Ensure non-root or standard app directories exist
RUN mkdir -p /app/Data /app/Logs /app/Config

COPY --from=build /app/publish .

# Render exposes and passes PORT dynamically
ENV PORT=8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "MyApi.dll", "--ignore-instance-check"]
