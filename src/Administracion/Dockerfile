# Microservicio Ascenso.Administracion (Área 7).
# Contexto de construcción: src/Administracion (lo usa docker-compose.yml con build: ./src/Administracion).

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS compilacion
WORKDIR /src

# Primero solo los proyectos, para aprovechar la caché de la restauración de paquetes.
COPY Directory.Build.props ./
COPY Ascenso.Administracion.Domain/Ascenso.Administracion.Domain.csproj Ascenso.Administracion.Domain/
COPY Ascenso.Administracion.Application/Ascenso.Administracion.Application.csproj Ascenso.Administracion.Application/
COPY Ascenso.Administracion.Infrastructure/Ascenso.Administracion.Infrastructure.csproj Ascenso.Administracion.Infrastructure/
COPY Ascenso.Administracion.Api/Ascenso.Administracion.Api.csproj Ascenso.Administracion.Api/
RUN dotnet restore Ascenso.Administracion.Api/Ascenso.Administracion.Api.csproj

COPY Ascenso.Administracion.Domain/ Ascenso.Administracion.Domain/
COPY Ascenso.Administracion.Application/ Ascenso.Administracion.Application/
COPY Ascenso.Administracion.Infrastructure/ Ascenso.Administracion.Infrastructure/
COPY Ascenso.Administracion.Api/ Ascenso.Administracion.Api/
RUN dotnet publish Ascenso.Administracion.Api/Ascenso.Administracion.Api.csproj -c Release -o /publicado --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS ejecucion
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=compilacion /publicado .
# Usuario sin privilegios que traen las imágenes de .NET 8.
USER $APP_UID
ENTRYPOINT ["dotnet", "Ascenso.Administracion.Api.dll"]
