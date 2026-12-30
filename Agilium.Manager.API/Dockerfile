FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY global.json ./
COPY Agilium.Shared/Agilium.Shared.csproj Agilium.Shared/
COPY Agilium.Manager.Domain/Agilium.Manager.Domain.csproj Agilium.Manager.Domain/
COPY Agilium.Manager.Application/Agilium.Manager.Application.csproj Agilium.Manager.Application/
COPY Agilium.Manager.Infrastructure/Agilium.Manager.Infrastructure.csproj Agilium.Manager.Infrastructure/
COPY Agilium.Manager.API/Agilium.Manager.API.csproj Agilium.Manager.API/
RUN dotnet restore Agilium.Manager.API/Agilium.Manager.API.csproj

COPY Agilium.Shared/ Agilium.Shared/
COPY Agilium.Manager.Domain/ Agilium.Manager.Domain/
COPY Agilium.Manager.Application/ Agilium.Manager.Application/
COPY Agilium.Manager.Infrastructure/ Agilium.Manager.Infrastructure/
COPY Agilium.Manager.API/ Agilium.Manager.API/
RUN dotnet publish Agilium.Manager.API/Agilium.Manager.API.csproj -c Release -o /app --no-restore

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
ENTRYPOINT ["dotnet", "Agilium.Manager.API.dll"]
