## Context

Este cambio amplía `src/Web/src/features/seguimiento/` usando `ClienteHttp` (`baseUrl: "/api"`, `cache: "no-store"`, `X-Correlation-Id`), tokens oficiales de `src/Web/src/app/globals.css` y componentes de `src/Web/src/shared/ui/`. Para archivos protegidos (justificante de pausa), la descarga se realiza con `fetch` + cabecera `Authorization` + `Blob`, nunca exponiendo el JWT en la URL.

## Goals / Non-Goals

**Goals:**
- Reflejar con exactitud los estados de reserva presupuestaria de renovaciones (`200`, `202 ReservaEnCurso`, `409 PresupuestoInsuficiente`, `503`) sin bloquear ni perder información.
- Permitir la gestión completa de pausas temporales (solicitud, retiro, descarga segura del justificante, aprobación y rechazo con motivo).

**Non-Goals:**
- No implementar el proceso programado de conclusión automática (HU-58 principal) ni la línea de tiempo (HU-61 va en el último change del Lote 2).
- No modificar backend `.NET`, `docker-compose.yml`, `.env.example` ni usar `Moq` o `Auditor`.

## Decisions

### 1. Contratos HTTP verificados contra `Ascenso.GestionDeBecas.Api`

- **HU-56 (`RenovacionesController`, rol `Becario`):**
  - `becaId` se resuelve automáticamente mediante `GET /api/seguimiento/mi-beca` (con respaldo de `?becaId=` en la URL y selector si el becario tiene más de una beca).
  - `GET /api/seguimiento/becas/{becaId}/renovaciones` → `RenovacionesDeBecaDto { becaId, estadoDeBeca, periodosRestantes, solicitudes: RenovacionDto[], puedeSolicitar, motivoNoElegibilidad, periodoSiguiente, periodoAcademicoId, montoEstimado, moneda, ventana: { desde, hasta, abierta } | null, solicitudExistente }`.
  - `POST /api/seguimiento/becas/{becaId}/renovaciones` → `RenovacionDto` (`409` devuelve `RenovacionDto` directo si es duplicada, sin `ProblemDetails`, mapeado a `ErrorDeApi` con `estado: 409`).
- **HU-57 y HU-58 FA-1 (`RenovacionesController` + `SolicitudesTardiasController`, rol `Coordinador` + 2FA):**
  - `GET /api/seguimiento/renovaciones` → `CasoRenovacion[] { renovacionId, becaId, becarioId, personaId, programaId, periodoActual, periodoSiguiente, periodoAcademicoId, monto, moneda, resultadoDeReserva, reservaEfectiva, permanencia, promedio, promedioMinimo, hayConsecuenciaPendiente, estadoDeEvaluacion, puedeAprobar, puedeRechazar, ultimoDisponibleInformado, disponibleConsultadoEn, historial }`.
  - `POST /api/seguimiento/becas/{becaId}/renovaciones/{renovacionId}/aprobar` → unión discriminada exitosa en `ClienteHttp`: `200 RenovacionDto` o `202 { codigo: "Renovacion.ReservaEnCurso", mensaje, resultadoDeReserva }`; en error `409` llega `{ codigo: "Renovacion.PresupuestoInsuficiente", montoSolicitado, disponible }` (disponibles en `ErrorDeApi.extensiones`) o `503`.
  - `POST /api/seguimiento/becas/{becaId}/renovaciones/{renovacionId}/rechazar` → body `{ motivo }`.
  - `POST /api/seguimiento/becas/{becaId}/solicitud-tardia` → body `{ plazo: ISO8601, justificacion }`.
- **HU-59 (`PausasController`, política `Becario`):**
  - `GET /api/seguimiento/mi-beca/pausas?becaId=` → `MisPausas { becaId, estadoBeca, duracionMaximaDePausaEnDias, maximoDisponible, puedeSolicitar, solicitudes: PausaDto[] }`.
  - `POST /api/seguimiento/mi-beca/pausas?becaId=` (`multipart/form-data`: `motivo`, `inicio`, `fin`, `justificante` único PDF/JPEG/PNG ≤ 10 MiB) → `201 PausaDto` (`413` si supera 10 MiB).
  - `DELETE /api/seguimiento/mi-beca/pausas/{solicitudId}?becaId=` → `204 No Content`.
- **HU-60 (`EvaluacionDePausasController`, política `EvaluarPausas`: `Coordinador` + 2FA):**
  - `GET /api/seguimiento/pausas` → `PausaPorEvaluar[] { solicitudId, becaId, programaId, personaId, motivo, inicio, fin, duracionEnDias, duracionMaximaAplicadaEnDias, justificante, detalleFinancieroDisponible, hayProgramados }`.
  - `GET /api/seguimiento/pausas/{id}/justificante` → descarga binaria autenticada (`Authorization`, `cache: "no-store"`, `Blob`).
  - `POST /api/seguimiento/pausas/{id}/aprobar` y `POST /api/seguimiento/pausas/{id}/rechazar` (`{ motivo }`).

### 2. Autorización por ruta y bitácora

- `/seguimiento/mi-beca/renovaciones` y `/seguimiento/mi-beca/pausas`: `<GuardiaDeRuta rolesPermitidos={["Becario"]}>`.
- `/seguimiento/renovaciones` y `/seguimiento/pausas`: `<GuardiaDeRuta rolesPermitidos={["Coordinador"]} requiereSegundoFactor mensajeSinSegundoFactor="...">`.
- En `navegacionPorRol.ts`, agregar `renovaciones` (`/seguimiento/renovaciones`) y `solicitudes-de-pausa` (`/seguimiento/pausas`) para `["Coordinador"]`.
- Bitácora en backend: `RenovacionSolicitada`, `RenovacionAprobada`, `RenovacionRechazada`, `SolicitudTardiaAutorizada`, `PausaSolicitada`, `SolicitudDePausaRetirada`, `PausaAprobada` y `PausaRechazada`, correlacionados con `X-Correlation-Id`.

## Risks / Trade-offs

- **Token en descarga de justificante:** Un enlace `<a href>` directo no envía `Authorization`. Mitigación: descargar vía `fetch` autenticado a `Blob`, crear Object URL temporal y revocarla inmediatamente después de disparar la descarga.
- **Reserva asíncrona en HU-57:** `aprobar` puede responder `202` (`Renovacion.ReservaEnCurso`). Mitigación: mostrar `Alerta` informativa sin tratarlo como error ni marcar la renovación como aprobada hasta refrescar la bandeja.
