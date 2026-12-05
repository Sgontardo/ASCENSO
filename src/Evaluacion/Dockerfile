# Microservicio Ascenso.Evaluacion (Área 2) · integración del microservicio, decisión 2.
# Contexto de construcción: src/Evaluacion (lo usa docker-compose.yml con build: ./src/Evaluacion).

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS compilacion
WORKDIR /src

# Primero solo los proyectos, para aprovechar la caché de la restauración de paquetes.
COPY Directory.Build.props ./
COPY Ascenso.Evaluacion.Domain/Ascenso.Evaluacion.Domain.csproj Ascenso.Evaluacion.Domain/
COPY Ascenso.Evaluacion.Application/Ascenso.Evaluacion.Application.csproj Ascenso.Evaluacion.Application/
COPY Ascenso.Evaluacion.Infrastructure/Ascenso.Evaluacion.Infrastructure.csproj Ascenso.Evaluacion.Infrastructure/
COPY Ascenso.Evaluacion.Api/Ascenso.Evaluacion.Api.csproj Ascenso.Evaluacion.Api/
RUN dotnet restore Ascenso.Evaluacion.Api/Ascenso.Evaluacion.Api.csproj

COPY Ascenso.Evaluacion.Domain/ Ascenso.Evaluacion.Domain/
COPY Ascenso.Evaluacion.Application/ Ascenso.Evaluacion.Application/
COPY Ascenso.Evaluacion.Infrastructure/ Ascenso.Evaluacion.Infrastructure/
COPY Ascenso.Evaluacion.Api/ Ascenso.Evaluacion.Api/
RUN dotnet publish Ascenso.Evaluacion.Api/Ascenso.Evaluacion.Api.csproj -c Release -o /publicado --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS ejecucion
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=compilacion /publicado .
# Usuario sin privilegios que traen las imágenes de .NET 8.
USER $APP_UID
ENTRYPOINT ["dotnet", "Ascenso.Evaluacion.Api.dll"]
