## Why

El Área 3 (`Ascenso.Programas`) concentra el mayor número de contratos pendientes hacia las Áreas 4, 5, 6 y 7 según `docs/acuerdos/contratos-interareas-areas6-7.md`, `src/Desembolsos/CONTRATOS-PENDIENTES.md` §2 y `src/GestionDeBecas/CONTRATOS-PENDIENTES.md` §1:

- **Tarea 4.1:** autorización dinámica por permisos D-A7-08 + 2FA + `PersonalInterno` (`IAutorizacion` sin caché entre solicitudes, fail-closed `503`).
- **Tarea 4.3:** emisión de `RegistroDeBitacora` hacia Reportería desde `PublicadorDeIntegracionHttp` sin duplicar filas en `programas.outbox`, con `eventoId` determinista y saneamiento RD-25.
- **Tarea 2.2:** añadir `nombre` del becario a `BecarioHabilitado` (HU-68) y exponer `GET /internos/programas/{programaId}/responsables` (resolviendo nombre/correo contra Administración).
- **Tarea 6.3:** exponer `GET /internos/periodos/{codigo}/en-uso` (CA-78.6).
- **Tarea 5.3:** exponer `GET /internos/auditoria/documentos/{documentoId}` para `CartaDeOtorgamiento` (`becaId`) y `ConvenioConUniversidad` (`convenioId`).
- **Acuerdo §2.2:** emitir `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` de forma idempotente vía outbox autenticado (`PROGRAMAS_GESTION_BECAS_*`) y general (`EVENTOS_DESTINOS`).
- **Área 4 §2:** habilitar rol `Integracion` + filtro `?periodo={AAAA-N}` con `cifras` y `aportesPorDonante` en la raíz en `PresupuestoDeProgramasController`, y habilitar rol `Integracion` en `GET /api/programas/universidades/{id}`.
- **Área 5 §1 (prioridad crítica):** exponer `GET /internos/programas/{programaId}/universidades/{universidadId}/configuracion-academica` alineado byte a byte con `ConfiguracionAcademicaHttp`.

## What Changes

- **Autorización dinámica:** conservar `[RequiereTipoDeUsuario]` en todos los requests (exigido por `ArchitectureTests`) y añadir `[RequierePermiso]`, `IAutorizacion`, `AutorizacionHttp` (scoped, sin caché entre solicitudes), `AutorizacionSimulada` (`Development`/`Testing`), `AutorizacionNoDisponible` (fail-closed `503`) y soporte de `PersonalInterno` y `ServicioInterno`.
- **Bitácora consolidada:** ampliar `PublicadorDeIntegracionHttp` con `IServiceScopeFactory?` y `Uri? destinoBitacora` opcionales para enviar `RegistroDeBitacora` saneado únicamente hacia Reportería.
- **Contactos y nombre:** agregar `Nombre` opcional a `BecarioHabilitado` y añadir `GET /internos/programas/{programaId}/responsables` manteniendo intacto `/responsable` singular.
- **Uso de periodo y auditoría:** añadir `GET /internos/periodos/{codigo}/en-uso` y `GET /internos/auditoria/documentos/{documentoId}`.
- **Aperturas académicas:** agregar `EmisionDeAperturasAcademicas` y `TrabajoEmitirAperturasAcademicas` (Hangfire) emitiendo `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` con `eventoId` determinista e incluirlos en `PublicadorDeEventosAutenticados` hacia Gestión de Becas.
- **Contratos Área 4 y Área 5:** presupuesto por periodo M2M, universidad M2M y endpoint `configuracion-academica`.
- **Compose y entorno:** actualizar bloque `programas` en `docker-compose.yml` y añadir variables vacías en `.env.example`.

## Capabilities

### Modified Capabilities
- `programas-y-fondos`: `nombre` en `BecarioHabilitado`, `/internos/programas/{programaId}/responsables`, `/internos/periodos/{codigo}/en-uso`, `/internos/auditoria/documentos/{documentoId}`, emisión de `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta`, presupuesto/universidad M2M (Área 4) y `configuracion-academica` (Área 5).
- `control-de-acceso`: autorización dinámica por permisos D-A7-08 y 2FA en `Ascenso.Programas`, soporte `PersonalInterno` y acceso M2M `Integracion`/`ServicioInterno` en rutas internas.
- `bitacora-de-auditoria`: emisión de `RegistroDeBitacora` desde `Ascenso.Programas` hacia Reportería con `eventoId` determinista y saneamiento RD-25 sin duplicar `programas.outbox`.

## Impact y no objetivos

- **Alcance permitido:** `src/Programas/**`, `docker-compose.yml` (solo bloque `programas`), `.env.example` (solo variables vacías) y `openspec/`.
- **Sin migraciones EF Core:** no cambia el esquema de base de datos.
- **Estándar de pruebas:** `xUnit + NSubstitute + FluentAssertions` (+ Testcontainers). Prohibido añadir `Moq`.
- **No objetivos:** no modifica código C# de otros microservicios, no modifica `deploy/keycloak/realm-ascenso.json`, no añade secretos ni altera otros changes activos.
