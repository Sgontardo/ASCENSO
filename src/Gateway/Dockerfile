# Microservicio de borde Ascenso.Gateway.Api (API Gateway YARP) · fase 5.
# Contexto de construcción: src/Gateway (lo usa docker-compose.yml con build: ./src/Gateway).

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS compilacion
WORKDIR /src

# Primero solo el proyecto, para aprovechar la caché de la restauración de paquetes.
COPY Directory.Build.props ./
COPY Ascenso.Gateway.Api/Ascenso.Gateway.Api.csproj Ascenso.Gateway.Api/
RUN dotnet restore Ascenso.Gateway.Api/Ascenso.Gateway.Api.csproj

COPY Ascenso.Gateway.Api/ Ascenso.Gateway.Api/
RUN dotnet publish Ascenso.Gateway.Api/Ascenso.Gateway.Api.csproj -c Release -o /publicado --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS ejecucion
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=compilacion /publicado .
# Usuario sin privilegios que traen las imágenes de .NET 8.
USER $APP_UID
ENTRYPOINT ["dotnet", "Ascenso.Gateway.Api.dll"]
