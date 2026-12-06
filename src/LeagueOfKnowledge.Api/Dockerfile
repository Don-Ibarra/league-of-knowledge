# Build multi-stage de la Api (spec §10.5). Contexto: la raíz del repositorio.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

# Primero solo los proyectos: el restore queda en cache mientras no cambien las dependencias.
COPY global.json ./
COPY src/LeagueOfKnowledge.Domain/LeagueOfKnowledge.Domain.csproj src/LeagueOfKnowledge.Domain/
COPY src/LeagueOfKnowledge.Application/LeagueOfKnowledge.Application.csproj src/LeagueOfKnowledge.Application/
COPY src/LeagueOfKnowledge.Infrastructure/LeagueOfKnowledge.Infrastructure.csproj src/LeagueOfKnowledge.Infrastructure/
COPY src/LeagueOfKnowledge.Api/LeagueOfKnowledge.Api.csproj src/LeagueOfKnowledge.Api/
RUN dotnet restore src/LeagueOfKnowledge.Api/LeagueOfKnowledge.Api.csproj

COPY src/ src/
RUN dotnet publish src/LeagueOfKnowledge.Api/LeagueOfKnowledge.Api.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "LeagueOfKnowledge.Api.dll"]
