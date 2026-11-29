# Proposal — Integración del microservicio Evaluación (Área 2)

## Why

Con las historias HU-14 a HU-25 completas, el microservicio `Ascenso.Evaluacion` (Área 2) es la plantilla de referencia de los 7 servicios del proyecto, pero aún le faltan ajustes de empaquetado, mensajería multi-destino y compilación estricta para correr dentro de `docker-compose.yml` e interoperar con las Áreas 1, 3, 5 y 6 según el *Plan de implementación de microservicios* y la *Unificación de nombres de eventos* acordados por el equipo.

## What Changes

- **Compilación estricta en SDK .NET 8:** corregir los errores `CS0854` (argumentos opcionales dentro de expresiones lambda) en `Ascenso.Evaluacion.Infrastructure/DependencyInjection.cs` y `tests/.../MisEvaluaciones/DeclararTests.cs`.
- **Puerto `5002`, salud y contenedor Docker:** agregar `Properties/launchSettings.json` en `http://localhost:5002`, exponer `GET /salud` anónimo (`200 OK`), crear `src/Evaluacion/Dockerfile` multi-stage (.NET 8) y activar el bloque `evaluacion` en `docker-compose.yml` conectado a PostgreSQL (`ascenso_evaluacion`), Keycloak y Hangfire.
- **Publicación de eventos a múltiples destinos (`EVENTOS_DESTINOS`):** evolucionar `PublicadorDeIntegracionHttp` para enviar el sobre común del Área 2 por HTTP `POST` a cada URL listada en `EVENTOS_DESTINOS` (separadas por `,` o `;`), manteniendo compatibilidad retroactiva con `EVALUACION_EVENTOS_DESTINO_URL` si `EVENTOS_DESTINOS` no se define y actualizando `.env.example`.
- **Receptor estándar `POST /internos/eventos`:** exponer `POST /internos/eventos` recibiendo el sobre común `{ eventoId, tipo, origen, ocurridoEn, correlacion, contenido }`, protegido por `PoliticaIntegracionDeEventos`, enrutando los eventos de lista de espera (`OfertaRechazada`, `OfertaExpirada`, `BecaRevocada` y `OfertaEmitida`) de forma idempotente por `eventoId` y respondiendo `200 OK` sin error a duplicados o tipos que el Área 2 no maneja. Se conservan las rutas existentes de `IntegracionEventosController` para compatibilidad con pruebas actuales.
- **Unificación documental de eventos:** corregir en `docs/ddd/area-2/13-eventos-de-dominio.md` el origen de `BecaRevocada` hacia Área 5 (*Seguimiento de becas*).

## Capabilities

### New Capabilities
- *(Ninguna: amplía la capacidad existente `evaluacion` del Área 2).*

### Modified Capabilities
- `evaluacion`: añade los requisitos de endpoint técnico de salud (`GET /salud`), publicación HTTP multi-destino (`EVENTOS_DESTINOS`) y recepción estándar de eventos internos (`POST /internos/eventos`) con el sobre común del Área 2.

## Impact

- **Trazabilidad PRD:** cubre RF-10, RF-16 (eventos de lista de espera), RF-26 (Hangfire), RF-29 / RF-31 (despacho de eventos hacia Área 6 y consumidores), RF-35 (bitácora e idempotencia) y RNF de despliegue en contenedores, seguridad JWT e interoperabilidad entre microservicios.
- **Microservicios afectados:** `Ascenso.Evaluacion` (único servicio con cambios de código); interoperabilidad directa con **Área 1** (`Postulación`), **Área 3** (`Programas`), **Área 5** (`Seguimiento`) y **Área 6** (`Comunicaciones` / `Auditoría`).
- **Archivos de infraestructura compartida y docs:** `docker-compose.yml`, `.env.example` y `docs/ddd/area-2/13-eventos-de-dominio.md`.
