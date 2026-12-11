# Design: HU-45 Suspender una beca y detener sus desembolsos

## Context

Ver `proposal.md` y `specs/desembolsos/spec.md`. Abarca tres microservicios desacoplados (acuerdo A1/A2):
- `Ascenso.GestionDeBecas`: expone el comando directo del Coordinador `SuspenderBeca` sobre el agregado `Beca` (implementando `Beca.Suspender` para que HU-55 lo reutilice) y publica `BecaSuspendida` por outbox.
- `Ascenso.Desembolsos`: esta HU extiende el flujo existente de eventos de beca para aplicar la suspensión; HU-47 y HU-48 reutilizan el mismo flujo. Modelo: `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md` (INV-CAL-10) y `10-eventos-de-dominio.md`.

- `Ascenso.Comunicaciones` publica los avisos en el centro de notificaciones.

Restricción: no hay transacciones compartidas entre microservicios. `Ascenso.GestionDeBecas` es el único dueño del estado de la beca; `Ascenso.Desembolsos` reacciona de forma asíncrona e idempotente.

## Goals / Non-Goals

**Goals:**
- Endpoint y handler `SuspenderBeca` en `Ascenso.GestionDeBecas` (con `Beca.Suspender`, `IAutorizacionDeSuspension` y `ContextoDeDecision`).
- `DetenerProgramados` en el agregado.
- Manejador de `BecaSuspendida` idempotente y tolerante a desorden.
- Contrato de los eventos de estado de la beca que consume este servicio.

**Non-Goals:**
- La alerta diaria de revisión (HU-46).
- Liberar presupuesto (la suspensión no lo hace).

## Decisions

### 1. `DetenerProgramados` en `CalendarioDeDesembolsos`
`Result DetenerProgramados(DateTimeOffset ahora)`: cada desembolso Programado pasa a Detenido; los demás no cambian; registra `DesembolsoDetenido` por cada uno. Sin Programados, devuelve éxito sin eventos.

### 2. Contrato de los eventos de estado (de Seguimiento)
Se amplía el sobre HTTP existente (`eventoId`, `tipo`, `origen`, `ocurridoEn`, `correlacion`, `contenido`), con origen `Ascenso.GestionDeBecas`. En el contenido, todos incluyen `becaId`, `versionDeEstado` (entero creciente por beca) e `instante` (payload alineado con `docs/ddd/area-4/10-eventos-de-dominio.md` y `docs/ddd/area-5/10-eventos-de-dominio.md`).
| Evento | Datos adicionales |
|---|---|
| `BecaOtorgada` | `ofertaId`, `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo`, `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `moneda`, `duracionEnPeriodos`, `compromisoExigido` |
| `BecaActivada` | `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo`, `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `moneda`, `compromisoExigido` |
| `BecaSuspendida` | `suspensionId`, `becarioId`, `personaId`, `programaId`, `tipo`, `motivo`, `accionEsperada`, `fechaDeRevision` (`null` si indefinida), `revisionIndefinida` (bool) |
| `BecaReactivada` | `becarioId`, `personaId`, `programaId`, `periodoVigente`, `periodoAcademicoId` |
| `BecaRevocada` | `becarioId`, `personaId`, `programaId`, `causa`, `motivo` |
| `BecaConcluida` | `becarioId`, `personaId`, `programaId`, `periodo`, `periodoAcademicoId`, `causa`, `motivo` |
| `BecaRenovada` | `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo`, `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `moneda`, `compromisoExigido` |

### 3. Idempotencia y orden
Extender el receptor y adaptador de eventos de beca y reutilizar la réplica y el registro de idempotencia existentes. Serializar la aplicación por beca. Cada transición financiera posterior a la base de otorgamiento y activación publica `versionFinancieraAnterior`, con la versión de la última transición financiera de la beca. La renovación también usa este contrato cuando se incorpore su publicador, para que su proyección no adelante transiciones pendientes. El receptor conserva de forma duradera un evento cuyo predecesor financiero todavía no se ha aplicado y lo reintenta al aplicar el predecesor. Una modificación de fecha de revisión puede incrementar la versión de estado sin ser un predecesor financiero. Una versión ya aplicada o un evento duplicado se ignoran. Para becas existentes, partir de la versión financiera registrada por el proyector actual; si falta la base, recuperarla mediante el flujo de otorgamiento y activación antes de avanzar. Registrar como procesado únicamente tras confirmar la réplica, los efectos sobre todos los calendarios, la bitácora y el outbox en la misma transacción local.

Al aplicar `BecaSuspendida`, guardar `suspensionId` y los datos de la suspensión en la réplica, detener los Programados de todos los calendarios y ejecutar el conciliador de pagos existente de HU-43 con el `instante` de la suspensión.

### 4. Notificación a finanzas
Desembolsos registra un `DesembolsoDetenido` por transición y guarda un único resumen `DesembolsosDetenidosPorSuspension` en el mismo commit. El resumen identifica la suspensión, la beca y el programa. Por cada desembolso incluye calendario, identificador, fecha programada, monto y moneda. Con cero detenciones se omite el resumen. Comunicaciones crea un aviso por cuenta activa del rol global `AdministradorFinanciero`.

El aviso al becario nace de `BecaSuspendida`, incluso sin calendario. El directorio obtiene la cuenta mediante la proyección de `BecarioHabilitado`. Ambos avisos reutilizan el índice único por hecho, destinatario y tipo con `suspensionId` como identificador del hecho.

### 5. Lado de `Beca` en `Ascenso.GestionDeBecas` (acuerdo A2)
- Endpoint: `POST /api/seguimiento/becas/{becaId}/suspender` (`Coordinador` + 2FA + alcance por programa). Payload: `{ motivo, accionEsperada, fechaDeRevision?, revisionIndefinida }`.
- Handler `SuspenderBeca`: verifica conflicto de interés (`IAutorizacionDeSuspension`), bloquea `Beca`, construye `FechaDeRevision` (fecha futura o indefinida, INV-BEC-03) y `ContextoDeDecision`, invoca `Beca.Suspender(TipoDeSuspension.PorIncumplimientoORevision, ...)` (operación compartida con HU-55) y guarda con bitácora y outbox (`BecaSuspendida`).

## Risks / Trade-offs

- [Mientras llega `BecaSuspendida`, el Administrador podría confirmar un pago] → la HU-43 hace una consulta síncrona a Seguimiento y concilia los pagos posteriores al cambio de estado.
- [La versión de estado depende de que Seguimiento la publique siempre] → es un requisito del contrato; sin ella el desorden no se puede detectar.
- [Eventos perdidos] → entrega "al menos una vez" desde el outbox de Seguimiento.

## Migration Plan

Gestión de Becas inicializa el cursor en 1 para Otorgada v1 y en 2 para Activa v2. Las demás combinaciones requieren aclarar su historial. Desembolsos agrega los datos de suspensión, el cursor y la tabla de pendientes. Una réplica con cursor nulo puede recuperar la base con los sobres originales de otorgamiento v1 y activación v2 del outbox de Gestión de Becas. Comunicaciones amplía a texto el contenido y la acción esperada para conservar las listas completas.

## Seguimiento operativo

- En Comunicaciones, supervisar los pendientes cuando falte la cuenta vinculada o un destinatario financiero activo.
- La ruta interna de recepción de Comunicaciones conserva la política de acceso de los publicadores existentes. La autenticación de ese tramo y el uso de una cabecera de autorización por petición en el directorio quedan registrados como mejoras posteriores.
