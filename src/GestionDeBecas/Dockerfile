FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY Ascenso.GestionDeBecas.Domain/Ascenso.GestionDeBecas.Domain.csproj Ascenso.GestionDeBecas.Domain/
COPY Ascenso.GestionDeBecas.Application/Ascenso.GestionDeBecas.Application.csproj Ascenso.GestionDeBecas.Application/
COPY Ascenso.GestionDeBecas.Infrastructure/Ascenso.GestionDeBecas.Infrastructure.csproj Ascenso.GestionDeBecas.Infrastructure/
COPY Ascenso.GestionDeBecas.Api/Ascenso.GestionDeBecas.Api.csproj Ascenso.GestionDeBecas.Api/

RUN dotnet restore Ascenso.GestionDeBecas.Api/Ascenso.GestionDeBecas.Api.csproj

COPY Ascenso.GestionDeBecas.Domain/ Ascenso.GestionDeBecas.Domain/
COPY Ascenso.GestionDeBecas.Application/ Ascenso.GestionDeBecas.Application/
COPY Ascenso.GestionDeBecas.Infrastructure/ Ascenso.GestionDeBecas.Infrastructure/
COPY Ascenso.GestionDeBecas.Api/ Ascenso.GestionDeBecas.Api/

RUN dotnet publish Ascenso.GestionDeBecas.Api/Ascenso.GestionDeBecas.Api.csproj \
    -c Release \
    -o /app/publish \
    /p:UseAppHost=false \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

RUN mkdir -p /app/reportes-locales \
    && chown -R $APP_UID:$APP_UID /app/reportes-locales

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish ./
USER $APP_UID

ENTRYPOINT ["dotnet", "Ascenso.GestionDeBecas.Api.dll"]
