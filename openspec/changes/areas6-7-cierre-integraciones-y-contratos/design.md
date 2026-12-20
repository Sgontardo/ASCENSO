# Design

## Context

Las Áreas 6 y 7 son tres microservicios .NET 8 hexagonales (decisión del 2026-12-06, D-A6-10 y D-A7-09):

| Microservicio | Contextos | HU | Puerto | Base |
|---|---|---|---|---|
| `Ascenso.Comunicaciones` | Comunicaciones | HU-62 a HU-66 | 5006 | `ascenso_comunicaciones` |
| `Ascenso.Reporteria` | Reportería e Indicadores, Auditoría, panel (Área 7) | HU-67 a HU-72, HU-80 | 5008 | `ascenso_reporteria` |
| `Ascenso.Administracion` | Identidad y Acceso, Calendario Académico | HU-73 a HU-79 | 5007 | `ascenso_identidad` |

Cada uno sigue la forma de `src/Evaluacion`: Domain, Application (MediatR con behaviors), Infrastructure (EF Core + PostgreSQL, outbox despachado por Hangfire, bandeja `POST /internos/eventos` con el sobre común) y Api (JWT de Keycloak, middleware `SesionConDosPasosMiddleware`).

Estado real de las interfaces al cierre de las HU:
- **Comunicaciones:** `CatalogoDePlazos` ya tiene los tipos de plazo del reporte académico, la renovación y la revocación, pero nada los abre todavía. `DirectorioDeDestinatarios:UsarSimulado` resuelve contactos en desarrollo. `Canal.Sms` existe en el dominio sin adaptador. `CalendarioDeDiasHabiles` solo descuenta fines de semana. Adjuntos en `bytea`.
- **Reportería:** consolida `RegistroDeBitacora` de Postulaciones, Evaluación, Comunicaciones y Administración. PDF de impacto y ZIP de auditoría en `bytea`, con enlace propio que vence. Documentos de soporte sin contrato (todos a `faltantes.csv`). Consulta `/internos/autorizacion/contexto` de Administración.
- **Administración:** publica `UsuarioDesactivado`, expone `/internos/usuarios/{id}/contacto`, `/internos/autorizacion/{contexto,decidir,accesos-denegados}` y `GET /api/calendario/*`. La consulta de uso de un periodo (CA-78.6) solo existe simulada: fuera de desarrollo no se elimina ningún periodo Futuro.
- **Otras áreas:** autorizan por rol, no tienen el middleware de dos pasos y no consumen `UsuarioDesactivado` (Evaluación). Evaluación ya envía `loteId` en `EvaluadorAsignado` (`area2-cierre-integraciones-y-contratos`).

## Goals / Non-Goals

**Goals:**
- Cerrar los escenarios de HU-62 a HU-80 que quedaron dependientes de otras áreas o postergados, sin cambiar los specs ya archivados.
- Dejar documentados los contratos que cada área debe cumplir con las Áreas 6 y 7.

**Non-Goals:**
- Pantallas del portal (van en las ramas de frontend de cada HU).
- Cambiar el código de otras áreas sin acuerdo con su dueño: este change lista lo que se les pide.

## Decisions

1. **Contactos por HTTP con caché corta.** Comunicaciones consulta `/internos/usuarios/{id}/contacto` (Administración) con JWT de servicio; el directorio simulado queda solo para `Development`.
2. **Lote de asignación.** Si `EvaluadorAsignado` trae `loteId`, el aviso se agrupa por lote; sin él se mantiene la ventana de 1 minuto para eventos históricos.
3. **Almacenamiento de archivos.** Un adaptador `IAlmacenDeArchivos` con Firebase Storage reemplaza las columnas `bytea`; las descargas siguen pasando por la API para conservar la autorización y la bitácora.
4. **Segundo factor y permisos en otras áreas.** Se ofrece copiar `SesionConDosPasosMiddleware` y un cliente de `/internos/autorizacion/decidir`; un paquete compartido queda descartado mientras exija cambiar el contexto de construcción de los Dockerfile.
5. **Pruebas de carga** con un proyecto aparte (k6 o NBomber) contra Docker Compose, fuera de la suite de pruebas unitarias.
6. **Desactivación de usuario en Comunicaciones (tarea 1.1).** El evento `UsuarioDesactivado` (`usuarioId`, `tipo`, `clase`, `motivo`, `ocurridoEn`) entra por la bandeja de eventos recibidos existente. Se agrega una acción de anulación por responsable en la capa anticorrupción de plazos: se buscan todos los `Plazo` de tipo `RevisionDelComite` en estado `Pendiente` con `ResponsableId = usuarioId` (todos los programas/ciclos), se llama a `Plazo.Anular` en cada uno y la unidad de trabajo registra `PlazoAnulado` en la bitácora y el outbox del servicio. No requiere endpoint ni migración nueva. Es idempotente por `eventos_recibidos` y porque `Anular` no cambia un plazo que ya no está `Pendiente`. Un payload sin `usuarioId` se devuelve como error de validación para que la bandeja lo descarte sin reintentar indefinidamente.

## Risks / Trade-offs

- [Depende de otras áreas] → Mitigación: cada contrato queda en la sección "Pendiente" del README del servicio y en `docs/ddd/area-6/20` y `docs/ddd/area-7/19`.
- [Firebase sin credenciales en desarrollo] → Mitigación: adaptador en memoria para `Development`, como el directorio simulado.
