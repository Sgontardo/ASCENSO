# Microservicio Ascenso.Comunicaciones (Área 6 — Comunicaciones).
# Contexto de construcción: src/Comunicaciones (lo usa docker-compose.yml con build: ./src/Comunicaciones).

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS compilacion
WORKDIR /src

# Primero solo los proyectos, para aprovechar la caché de la restauración de paquetes.
COPY Directory.Build.props ./
COPY Ascenso.Comunicaciones.Domain/Ascenso.Comunicaciones.Domain.csproj Ascenso.Comunicaciones.Domain/
COPY Ascenso.Comunicaciones.Application/Ascenso.Comunicaciones.Application.csproj Ascenso.Comunicaciones.Application/
COPY Ascenso.Comunicaciones.Infrastructure/Ascenso.Comunicaciones.Infrastructure.csproj Ascenso.Comunicaciones.Infrastructure/
COPY Ascenso.Comunicaciones.Api/Ascenso.Comunicaciones.Api.csproj Ascenso.Comunicaciones.Api/
RUN dotnet restore Ascenso.Comunicaciones.Api/Ascenso.Comunicaciones.Api.csproj

COPY Ascenso.Comunicaciones.Domain/ Ascenso.Comunicaciones.Domain/
COPY Ascenso.Comunicaciones.Application/ Ascenso.Comunicaciones.Application/
COPY Ascenso.Comunicaciones.Infrastructure/ Ascenso.Comunicaciones.Infrastructure/
COPY Ascenso.Comunicaciones.Api/ Ascenso.Comunicaciones.Api/
RUN dotnet publish Ascenso.Comunicaciones.Api/Ascenso.Comunicaciones.Api.csproj -c Release -o /publicado --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS ejecucion
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=compilacion /publicado .
# Usuario sin privilegios que traen las imágenes de .NET 8.
USER $APP_UID
ENTRYPOINT ["dotnet", "Ascenso.Comunicaciones.Api.dll"]
