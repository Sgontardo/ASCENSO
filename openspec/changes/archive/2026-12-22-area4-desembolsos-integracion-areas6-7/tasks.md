# Tasks — `area4-desembolsos-integracion-areas6-7`

## 1. Pruebas TDD (fase roja)

- [x] 1.1 Crear pruebas unitarias en `src/Desembolsos/tests/Ascenso.Desembolsos.Application.Tests/` (nomenclatura `Metodo_Escenario_ResultadoEsperado`) para `ObtenerComprobanteDeAuditoriaHandler`: documento existente devuelve PDF y metadatos, documento ausente devuelve error `*NoEncontrado`.
- [x] 1.2 Crear pruebas de integración en `src/Desembolsos/tests/Ascenso.Desembolsos.Integration.Tests/` (nomenclatura `Metodo_Escenario_ResultadoEsperado`) para:
  - `AuditoriaDocumentosApiTests`: `GET /internos/auditoria/documentos/{documentoId}` sin JWT → `401`, rol distinto o `azp` distinto → `403`, `Guid.Empty` → `400`, desembolso inexistente o no confirmado (`Programado`/`Fallido`/`Detenido`) → `404`, desembolso `Pagado` y pago confirmado `Devuelto` → `200 application/pdf` (`Content-Disposition: attachment`, cabecera `%PDF`, con últimos 4 dígitos enmascarados y sin `NumeroCifrado`, `TitularIdentificacion` ni OTP).
  - Ampliar `ServicioOtpIdentidadTests` y `OtpRegistroTests`: con `DESEMBOLSOS_IDENTIDAD_CLIENT_ID`/`SECRET`, `emitir` y `validar` envían `Authorization: Bearer` obtenido por `client_credentials` sin reintentos; `401`/`403` o fallo de Keycloak devuelven `Otp.ServicioNoDisponible` (nunca `Otp.Incorrecto`); sin credenciales sigue pasando sin cabecera.
  - Pruebas de `AlcanceDeProgramasHttp`, `AlcanceDeAlertasHttp` y `PublicadorDeIntegracionHttp` verificando que encadenan `ManejadorTokenDeServicio` (`DESEMBOLSOS_IDENTIDAD_*` y `DESEMBOLSOS_EVENTOS_*`) sin romper los tests sin M2M.
- [x] 1.3 Ejecutar `dotnet test src/Desembolsos/Ascenso.Desembolsos.sln --no-restore` y confirmar fase roja antes de implementar.

## 2. Comprobante de auditoría PDF (Tarea 5.3)

- [x] 2.1 Crear `ArchivoDeAuditoriaDto`, `IComprobanteDeAuditoriaQueries`, `ObtenerComprobanteDeAuditoria` y su handler en `Ascenso.Desembolsos.Application/Auditoria/` respetando `ReglasDeDependenciaTests`.
- [x] 2.2 Crear `GeneradorComprobanteAuditoriaPdf` (con `QuestPDF`, `LicenseType.Community`) y `ComprobanteDeAuditoriaQueries` (`AsNoTracking()`, solo `PagoCuentaDestinoEnmascarada`, sin `NumeroCifrado` ni `TitularIdentificacion`) en `Ascenso.Desembolsos.Infrastructure/Auditoria/`, y registrarlos en `DependencyInjection.cs`.
- [x] 2.3 Añadir `PoliticaAuditoriaInterna` (`Integracion` + `azp` opcional `DESEMBOLSOS_AUDITORIA_CLIENT_ID`) en `ClaimsDeAscenso.cs` y `ConfiguracionDeSeguridad.cs`, y crear `AuditoriaDocumentosController` (`GET /internos/auditoria/documentos/{documentoId:guid}`).

## 3. Autenticación M2M hacia Administración y bus de eventos (§5.4)

- [x] 3.1 Actualizar `OtpExtensions.AgregarServicioOtp` para invocar `services.AgregarProveedorDeTokenDeServicio(configuracion)` y encadenar `ManejadorTokenDeServicio` (`DESEMBOLSOS_IDENTIDAD_CLIENT_ID`, `DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET`) en `ServicioOtpIdentidad`.
- [x] 3.2 Encadenar `ManejadorTokenDeServicio` (`DESEMBOLSOS_IDENTIDAD_*`) en `AlcanceDeProgramasHttp` (`DependencyInjection.cs`) y en `AlcanceDeAlertasHttp` (`RevisionesExtensions.AgregarTrabajosDeRevision`, llamando `AgregarProveedorDeTokenDeServicio` antes).
- [x] 3.3 Actualizar `MensajeriaExtensions.AgregarMensajeria` para invocar `AgregarProveedorDeTokenDeServicio` y encadenar `ManejadorTokenDeServicio` (`DESEMBOLSOS_EVENTOS_CLIENT_ID`, `DESEMBOLSOS_EVENTOS_CLIENT_SECRET`) en `PublicadorDeIntegracionHttp`.

## 4. Docker Compose y `.env.example`

- [x] 4.1 Actualizar únicamente el bloque `desembolsos` en `docker-compose.yml`: activar `DESEMBOLSOS_PROGRAMAS_EVENTOS_URL: ${DESEMBOLSOS_PROGRAMAS_EVENTOS_URL:-http://programas:8080/internos/eventos}` y añadir `DESEMBOLSOS_IDENTIDAD_CLIENT_ID: ${DESEMBOLSOS_IDENTIDAD_CLIENT_ID:-desembolsos-identidad}`.
- [x] 4.2 Añadir en `.env.example` (vacías, sin secretos y sin duplicar `DESEMBOLSOS_IDENTIDAD_*`) `DESEMBOLSOS_AUDITORIA_CLIENT_ID=`, `DESEMBOLSOS_EVENTOS_CLIENT_ID=` y `DESEMBOLSOS_EVENTOS_CLIENT_SECRET=`.

## 5. Verificación, sincronización y archivado

- [x] 5.1 Ejecutar `dotnet test src/Desembolsos/Ascenso.Desembolsos.sln --nologo` y confirmar 0 fallos en Domain, Application, Architecture e Integration (incluidos `OtpRegistroTests`, `RegistroDeAdaptadoresTests`, `DespachadorDeOutboxTests` y `SerializadorYPublicadorTests`).
- [x] 5.2 Ejecutar `docker compose config --quiet` y comprobar 0 errores.
- [x] 5.3 Verificar que no se añadieron `Moq`, migraciones EF Core, paquetes NuGet externos ni secretos, y que solo se tocaron `src/Desembolsos/**`, `docker-compose.yml`, `.env.example` y `openspec/`.
- [x] 5.4 Ejecutar `openspec validate area4-desembolsos-integracion-areas6-7 --strict` (0 errores), sincronizar delta specs en `openspec/specs/{desembolsos,control-de-acceso}/spec.md` (conservando `## Purpose` y sin `## ADDED Requirements`), marcar todos los checkboxes `[x]`, mover el change a `openspec/changes/archive/2026-12-22-area4-desembolsos-integracion-areas6-7/` y ejecutar `openspec validate --specs`.
