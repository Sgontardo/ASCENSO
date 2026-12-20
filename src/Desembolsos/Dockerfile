FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY Ascenso.Desembolsos.Domain/Ascenso.Desembolsos.Domain.csproj Ascenso.Desembolsos.Domain/
COPY Ascenso.Desembolsos.Application/Ascenso.Desembolsos.Application.csproj Ascenso.Desembolsos.Application/
COPY Ascenso.Desembolsos.Infrastructure/Ascenso.Desembolsos.Infrastructure.csproj Ascenso.Desembolsos.Infrastructure/
COPY Ascenso.Desembolsos.Api/Ascenso.Desembolsos.Api.csproj Ascenso.Desembolsos.Api/

RUN dotnet restore Ascenso.Desembolsos.Api/Ascenso.Desembolsos.Api.csproj

COPY Ascenso.Desembolsos.Domain/ Ascenso.Desembolsos.Domain/
COPY Ascenso.Desembolsos.Application/ Ascenso.Desembolsos.Application/
COPY Ascenso.Desembolsos.Infrastructure/ Ascenso.Desembolsos.Infrastructure/
COPY Ascenso.Desembolsos.Api/ Ascenso.Desembolsos.Api/

RUN dotnet publish Ascenso.Desembolsos.Api/Ascenso.Desembolsos.Api.csproj \
    -c Release \
    -o /app/publish \
    /p:UseAppHost=false \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# libfontconfig1 requerida por QuestPDF/SkiaSharp en Linux para renderizar PDFs (HU-50).
RUN apt-get update \
    && apt-get install -y --no-install-recommends libfontconfig1 \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /app/claves \
    && chown -R $APP_UID:$APP_UID /app/claves

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish ./
USER $APP_UID

ENTRYPOINT ["dotnet", "Ascenso.Desembolsos.Api.dll"]
