FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY global.json ./
COPY Agilium.Shared/Agilium.Shared.csproj Agilium.Shared/
COPY Agilium.PDV.Domain/Agilium.PDV.Domain.csproj Agilium.PDV.Domain/
COPY Agilium.PDV.Application/Agilium.PDV.Application.csproj Agilium.PDV.Application/
COPY Agilium.PDV.Infrastructure/Agilium.PDV.Infrastructure.csproj Agilium.PDV.Infrastructure/
COPY Agilium.PDV.API/Agilium.PDV.API.csproj Agilium.PDV.API/
RUN dotnet restore Agilium.PDV.API/Agilium.PDV.API.csproj

COPY Agilium.Shared/ Agilium.Shared/
COPY Agilium.PDV.Domain/ Agilium.PDV.Domain/
COPY Agilium.PDV.Application/ Agilium.PDV.Application/
COPY Agilium.PDV.Infrastructure/ Agilium.PDV.Infrastructure/
COPY Agilium.PDV.API/ Agilium.PDV.API/
RUN dotnet publish Agilium.PDV.API/Agilium.PDV.API.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
COPY --from=build /app ./
USER $APP_UID
HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
    CMD curl -fsS http://localhost:8080/health/live || exit 1
ENTRYPOINT ["dotnet", "Agilium.PDV.API.dll"]
