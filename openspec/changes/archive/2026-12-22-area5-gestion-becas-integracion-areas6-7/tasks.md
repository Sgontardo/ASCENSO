# Tasks — `area5-gestion-becas-integracion-areas6-7`

## 1. Pruebas TDD (fase roja)

- [x] 1.1 Crear pruebas unitarias en `src/GestionDeBecas/tests/Ascenso.GestionDeBecas.Application.Tests/` (nomenclatura `Metodo_Escenario_ResultadoEsperado`) para `ConsultarUsoDePeriodoQueryHandler`: código inválido devuelve error de validación (`400`), periodo ligado devuelve `enUso: true` con motivo, periodo libre devuelve `enUso: false`, y fallo de lectura devuelve error transitorio (`503`).
- [x] 1.2 Crear pruebas de integración en `src/GestionDeBecas/tests/Ascenso.GestionDeBecas.Integration.Tests/` (nomenclatura `Metodo_Escenario_ResultadoEsperado`) para:
  - `PeriodosEnUsoApiTests`: `GET /internos/periodos/{codigo}/en-uso` sin JWT → `401`, rol distinto a `Integracion`/`ServicioInterno` → `403`, `codigo` con formato inválido → `400`, beca/renovación/seguimiento/ventana ligada → `200 { enUso: true }`, periodo libre → `200 { enUso: false }`.
  - Ampliar `ServicioOtpRevocacionTests` (o un nuevo `ServicioOtpIdentidadTests`): con `GESTION_BECAS_IDENTIDAD_CLIENT_ID`/`SECRET`, `emitir` y `validar` envían `Authorization: Bearer` obtenido por `client_credentials` sin reintentos; `401`/`403` o fallo de Keycloak devuelven `Otp.ServicioNoDisponible` (nunca `Otp.Incorrecto`); sin credenciales sigue pasando sin cabecera.
  - `SeguimientoTests` (despachador de outbox): `ReporteAcademicoTardio` se entrega a Reportería aunque no haya Comunicaciones; `ProyeccionAcademicaCertificada` se entrega a Reportería re-etiquetada `ReporteAcademicoRecibido` con `escalaMaxima: 20`.
- [x] 1.3 Ejecutar `dotnet test src/GestionDeBecas/Ascenso.GestionDeBecas.sln --no-restore` y confirmar fase roja antes de implementar.

## 2. Uso de periodo (Tarea 6.3 / CA-78.6, §8.1)

- [x] 2.1 Crear `UsoDePeriodoDto`, `IConsultaUsoDePeriodo`, `ConsultarUsoDePeriodoQuery` y su handler en `Ascenso.GestionDeBecas.Application/Periodos/` (consulta de solo lectura, sin transacción).
- [x] 2.2 Crear `ConsultaUsoDePeriodo` (`AsNoTracking()`) en `Ascenso.GestionDeBecas.Infrastructure/Persistencia/` que devuelva `true` si existe una beca (en cualquier estado, incluidas Concluida/Revocada), renovación, seguimiento académico o ventana de renovación ligada al código normalizado `AAAA-N`.
- [x] 2.3 Crear `PeriodosEnUsoController` (`GET /internos/periodos/{codigo}/en-uso`, `[Authorize(Policy = PoliticasDeAutorizacion.Integracion)]`, `[ApiExplorerSettings(IgnoreApi = true)]`), registrar el puerto en `DependencyInjection.cs` y añadir el mapeo `Periodo.NoDisponible` → `503` en `ResultadoHttp.Clasificar`.

## 3. Autenticación M2M hacia Administración (§5.4)

- [x] 3.1 Crear `ManejadorDeTokenDeServicio` (`DelegatingHandler`) en `Ascenso.GestionDeBecas.Infrastructure/Seguridad/` que reutilice `CredencialesDeServicio` para obtener/cachear `client_credentials` (`GESTION_BECAS_IDENTIDAD_CLIENT_ID`/`_SECRET`), invalide en `401` y deje pasar sin cabecera cuando no haya credenciales.
- [x] 3.2 Registrar el cliente de token en `DependencyInjection.cs` y encadenar `.AddHttpMessageHandler(...)` al cliente `IServicioOtp` (`ServicioOtpIdentidad`). Sin reintentos en `emitir`/`validar`.

## 4. Despachador de outbox (§2.3.1 y §2.6)

- [x] 4.1 En `OutboxYDespachador.cs`, incluir `reporteria is not null` en la condición `WHEN 'ReporteAcademicoTardio'` para que el mensaje se seleccione aunque no haya Comunicaciones.
- [x] 4.2 En `UnidadDeTrabajo.cs`, añadir `escalaMaxima = 20` al contenido del mensaje `ProyeccionAcademicaCertificada` (que el despachador re-etiqueta `ReporteAcademicoRecibido` hacia Reportería).

## 5. Docker Compose

- [x] 5.1 Añadir en el bloque `gestion-de-becas` de `docker-compose.yml` la variable `GESTION_BECAS_IDENTIDAD_CLIENT_ID: ${GESTION_BECAS_IDENTIDAD_CLIENT_ID:-gestion-becas-identidad}` (sin tocar otros bloques; las variables vacías `GESTION_BECAS_IDENTIDAD_*` ya existen en `.env.example`).

## 6. Verificación, sincronización y archivado

- [x] 6.1 Ejecutar `dotnet test src/GestionDeBecas/Ascenso.GestionDeBecas.sln --nologo` y confirmar 0 fallos en Domain, Application, Architecture e Integration.
- [x] 6.2 Ejecutar `docker compose config --quiet` y comprobar 0 errores.
- [x] 6.3 Verificar que no se añadieron `Moq`, migraciones EF Core, paquetes NuGet externos ni secretos, y que solo se tocaron `src/GestionDeBecas/**`, `docker-compose.yml` (solo bloque `gestion-de-becas`) y `openspec/`.
- [x] 6.4 Ejecutar `openspec validate area5-gestion-becas-integracion-areas6-7 --strict` (0 errores), sincronizar delta specs en `openspec/specs/{seguimiento,control-de-acceso}/spec.md` (conservando `## Purpose` y sin `## ADDED Requirements`), marcar todos los checkboxes `[x]`, mover el change a `openspec/changes/archive/2026-12-22-area5-gestion-becas-integracion-areas6-7/` y ejecutar `openspec validate --specs`.
