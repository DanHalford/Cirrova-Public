# syntax=docker/dockerfile:1

# ---- Build ------------------------------------------------------------------
# Runs on the build machine's architecture and cross-publishes for the target one, so
# multi-arch builds do not compile under emulation.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src

# Restore first, from the project files alone, so the layer is cached until a dependency changes.
COPY Directory.Build.props ./
COPY src/Cirrova.Core/Cirrova.Core.csproj                     src/Cirrova.Core/
COPY src/Cirrova.Infrastructure/Cirrova.Infrastructure.csproj src/Cirrova.Infrastructure/
COPY src/Cirrova.Api/Cirrova.Api.csproj                       src/Cirrova.Api/
RUN dotnet restore src/Cirrova.Api/Cirrova.Api.csproj --arch "$TARGETARCH"

COPY src/ src/
RUN dotnet publish src/Cirrova.Api/Cirrova.Api.csproj \
        --configuration Release --no-restore --arch "$TARGETARCH" --self-contained false \
        --output /app /p:UseAppHost=false

# ---- Runtime ----------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

COPY --from=build /app .

# Report files are written under /app/data (Cirrova:Storage:LocalPath = data/reports).
# Mount a volume there so they survive container replacement.
RUN mkdir -p /app/data/reports && chown -R "$APP_UID" /app/data
VOLUME /app/data

# Run as the image's unprivileged "app" user.
USER $APP_UID

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "Cirrova.Api.dll"]
