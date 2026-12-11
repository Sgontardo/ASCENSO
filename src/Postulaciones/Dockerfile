FROM mcr.microsoft.com/dotnet/sdk:8.0 AS compilacion
WORKDIR /src

COPY Directory.Build.props ./
COPY Ascenso.Postulaciones.Domain/Ascenso.Postulaciones.Domain.csproj Ascenso.Postulaciones.Domain/
COPY Ascenso.Postulaciones.Application/Ascenso.Postulaciones.Application.csproj Ascenso.Postulaciones.Application/
COPY Ascenso.Postulaciones.Infrastructure/Ascenso.Postulaciones.Infrastructure.csproj Ascenso.Postulaciones.Infrastructure/
COPY Ascenso.Postulaciones.Api/Ascenso.Postulaciones.Api.csproj Ascenso.Postulaciones.Api/
RUN dotnet restore Ascenso.Postulaciones.Api/Ascenso.Postulaciones.Api.csproj

COPY Ascenso.Postulaciones.Domain/ Ascenso.Postulaciones.Domain/
COPY Ascenso.Postulaciones.Application/ Ascenso.Postulaciones.Application/
COPY Ascenso.Postulaciones.Infrastructure/ Ascenso.Postulaciones.Infrastructure/
COPY Ascenso.Postulaciones.Api/ Ascenso.Postulaciones.Api/
RUN dotnet publish Ascenso.Postulaciones.Api/Ascenso.Postulaciones.Api.csproj -c Release -o /publicado --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS ejecucion
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=compilacion /publicado .
USER $APP_UID
ENTRYPOINT ["dotnet", "Ascenso.Postulaciones.Api.dll"]
