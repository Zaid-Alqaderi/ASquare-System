# Production Host image — multi-stage build, runs the published DLL directly.
# Build context: repository root
#   docker build -f src/A.Square.InternalSystem.Host/docker/Dockerfile .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props global.json ./
COPY src/ ./src/

RUN dotnet restore src/A.Square.InternalSystem.Host/A.Square.InternalSystem.Host.csproj
RUN dotnet publish src/A.Square.InternalSystem.Host/A.Square.InternalSystem.Host.csproj \
	-c Release \
	-o /app/publish \
	--no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://0.0.0.0:8080
EXPOSE 8080

# curl only: needed for the HEALTHCHECK below (the aspnet runtime image ships neither curl nor wget).
RUN apt-get update \
	&& apt-get install -y --no-install-recommends curl \
	&& rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

USER $APP_UID

HEALTHCHECK --interval=30s --timeout=5s --start-period=15s --retries=3 \
	CMD curl -f http://127.0.0.1:8080/health/live || exit 1

ENTRYPOINT ["dotnet", "A.Square.InternalSystem.Host.dll"]
