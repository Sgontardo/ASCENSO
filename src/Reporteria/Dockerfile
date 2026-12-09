# Microservicio Ascenso.Reporteria (Área 6 — Reportería e Indicadores + Auditoría y Cumplimiento).
# Contexto de construcción: src/Reporteria (lo usa docker-compose.yml con build: ./src/Reporteria).

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS compilacion
WORKDIR /src

# Primero solo los proyectos, para aprovechar la caché de la restauración de paquetes.
COPY Directory.Build.props ./
COPY Ascenso.Reporteria.Domain/Ascenso.Reporteria.Domain.csproj Ascenso.Reporteria.Domain/
COPY Ascenso.Reporteria.Application/Ascenso.Reporteria.Application.csproj Ascenso.Reporteria.Application/
COPY Ascenso.Reporteria.Infrastructure/Ascenso.Reporteria.Infrastructure.csproj Ascenso.Reporteria.Infrastructure/
COPY Ascenso.Reporteria.Api/Ascenso.Reporteria.Api.csproj Ascenso.Reporteria.Api/
RUN dotnet restore Ascenso.Reporteria.Api/Ascenso.Reporteria.Api.csproj

COPY Ascenso.Reporteria.Domain/ Ascenso.Reporteria.Domain/
COPY Ascenso.Reporteria.Application/ Ascenso.Reporteria.Application/
COPY Ascenso.Reporteria.Infrastructure/ Ascenso.Reporteria.Infrastructure/
COPY Ascenso.Reporteria.Api/ Ascenso.Reporteria.Api/
RUN dotnet publish Ascenso.Reporteria.Api/Ascenso.Reporteria.Api.csproj -c Release -o /publicado --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS ejecucion
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=compilacion /publicado .
# Usuario sin privilegios que traen las imágenes de .NET 8.
USER $APP_UID
ENTRYPOINT ["dotnet", "Ascenso.Reporteria.Api.dll"]
