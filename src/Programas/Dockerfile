# Microservicio Ascenso.Programas (Área 3) · cambio técnico, design decisión 9.
# Contexto de construcción: src/Programas (lo usa docker-compose.yml con build: ./src/Programas).

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS compilacion
WORKDIR /src

# Primero solo los proyectos, para aprovechar la caché de la restauración de paquetes.
COPY Directory.Build.props ./
COPY Ascenso.Programas.Domain/Ascenso.Programas.Domain.csproj Ascenso.Programas.Domain/
COPY Ascenso.Programas.Application/Ascenso.Programas.Application.csproj Ascenso.Programas.Application/
COPY Ascenso.Programas.Infrastructure/Ascenso.Programas.Infrastructure.csproj Ascenso.Programas.Infrastructure/
COPY Ascenso.Programas.Api/Ascenso.Programas.Api.csproj Ascenso.Programas.Api/
RUN dotnet restore Ascenso.Programas.Api/Ascenso.Programas.Api.csproj

COPY Ascenso.Programas.Domain/ Ascenso.Programas.Domain/
COPY Ascenso.Programas.Application/ Ascenso.Programas.Application/
COPY Ascenso.Programas.Infrastructure/ Ascenso.Programas.Infrastructure/
COPY Ascenso.Programas.Api/ Ascenso.Programas.Api/
RUN dotnet publish Ascenso.Programas.Api/Ascenso.Programas.Api.csproj -c Release -o /publicado --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS ejecucion
WORKDIR /app
# Docker hereda el propietario de esta carpeta al inicializar el volumen local de documentos.
RUN mkdir -p /tmp/ascenso-programas-documentos \
    && chown $APP_UID:$APP_UID /tmp/ascenso-programas-documentos
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=compilacion /publicado .
# Usuario sin privilegios que traen las imágenes de .NET 8.
USER $APP_UID
ENTRYPOINT ["dotnet", "Ascenso.Programas.Api.dll"]
