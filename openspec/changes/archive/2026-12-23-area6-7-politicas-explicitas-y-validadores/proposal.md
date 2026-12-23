## Why

La Auditoría al 100 % (corte 21-12-2026, §3.1, §3.2 y §6) deja dos hallazgos abiertos en las Áreas 6 y 7 que siguen vigentes en `develop` (`e139453`):

- **13 endpoints solo con `[Authorize]`** (exigen token pero ningún rol), con el control delegado al handler:
  - `Comunicaciones`: `ConsultasController` (`Abrir`, `Mias`, `Obtener`, `Escribir`, `Cerrar`, `Adjunto`) y `NotificacionesController` (`Mias`, `MarcarLeida`).
  - `Reporteria`: `ConsentimientoController` (`MisBecas`, `Ver`, `Otorgar`, `Retirar`).
  - `Administracion`: `MisPermisosController.Obtener`.
  Hoy una cuenta de servicio M2M (rol `Integracion`/`ServicioInterno`) puede abrir consultas, leer notificaciones o decidir un consentimiento si conoce la ruta, y la matriz Roles × Endpoints no puede declarar qué rol usa cada método.
- **Validación de entrada desigual:** `Reporteria` no tiene ningún validador FluentValidation y `Comunicaciones` tiene uno; las reglas de forma (formato, rangos de fechas, ids vacíos, paginación) viven dentro de los handlers, fuera del aspecto `ValidacionBehavior`.

## What Changes

- **Trazabilidad:** RF-32 / HU-65, HU-66 (consultas), RF-29 / HU-62 (notificaciones), RF-33 / HU-67, HU-68 (consentimiento e impacto), RF-34 / HU-69, RF-35 / HU-71, RF-36 / HU-72, RF-40 / HU-80 y RF-37 / HU-76, HU-77 (permisos de la sesión).
- **Políticas explícitas por rol** (sin tocar la regla de propietario por `sub`, que sigue en el handler):
  - `PoliticaSolicitante` (`Postulante`, `Becario`, `BecarioA`) en `Abrir`, `Mias` y `Escribir` de consultas.
  - `PoliticaUsuarioDelPortal` (roles humanos del realm: `Postulante`, `Becario`, `BecarioA`, `Coordinador`, `MiembroDelComite`, `AdministradorFinanciero`, `Direccion`, `PersonalInterno`) en `Obtener`, `Cerrar` y `Adjunto` de consultas, en `NotificacionesController` y en `MisPermisosController`.
  - `PoliticaBecario` (`Becario`, `BecarioA`) en `ConsentimientoController`.
  - Las cuentas de servicio reciben `403`; sin token, `401`.
- **Validadores FluentValidation** en el pipeline:
  - `Comunicaciones` (8): `AbrirConsulta`, `EscribirEnConsulta`, `ResponderConsulta`, `DerivarConsulta`, `ObtenerMisNotificaciones`, `MarcarNotificacionLeida`, `CambiarDiasSinRespuestaDelPrograma`, `CambiarAntelacionesDelComite`.
  - `Reporteria` (15): `BuscarEnBitacora`, `ExportarBitacora`, `ConsultarLineaDeTiempoDeBeca`, `OtorgarConsentimiento`, `RetirarConsentimiento`, `VerMiConsentimiento`, `EstimarPaqueteDeAuditoria`, `SolicitarExportacionParaAuditoria`, `GenerarReporteDeImpacto`, `ProgramarReporteDeImpacto`, `ConsultarPanelDeIndicadores`, `VerDetalleDeIndicador`, `ConsultarConsolidadoInstitucional`, `ExportarConsolidadoInstitucional`.
  - Las reglas de forma que hoy están en los handlers se mueven al validador (refactor), conservando el mismo código de error (`Validacion.*`) y el mismo mensaje.
- `ValidacionBehavior` de ambos servicios conserva el código `Validacion.*` que declare el validador (`WithErrorCode`) en lugar de reemplazarlo siempre por `Validacion.Datos`.

## Capabilities

### Modified Capabilities

- `control-de-acceso`
- `contratos-interareas-areas6-7`

## Impact

- **Código:** `Ascenso.Comunicaciones` (Api y Application), `Ascenso.Reporteria` (Api y Application), `Ascenso.Administracion` (Api). Sin migraciones, sin cambios en Keycloak, Compose ni `.env.example`.
- **Portal:** sin cambios; `usePermisosDeLaSesion` llama a `mis-permisos` con usuarios humanos.
- **Otras áreas:** ninguna. Ningún servicio llama a estas rutas con token M2M (verificado con `git grep` sobre `develop`).
