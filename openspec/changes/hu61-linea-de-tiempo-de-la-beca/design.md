# Design: HU-61 Consultar la línea de tiempo de la beca

## Context

Ver `proposal.md` y `specs/seguimiento/spec.md`. Es una consulta sin agregado (CQRS ligero, `11`): proyección de la bitácora, sin escritura.

## Goals / Non-Goals

**Goals:** `ConsultarLineaDeTiempo` de solo lectura, filtros, detalle por rol y control de acceso.
**Non-Goals:** escribir en la bitácora; consolidar la bitácora de otras áreas (Reportería, Área 6B); pantallas de Next.js.

## Decisions

La bitácora local aporta otorgamiento (`BecaOtorgada`/`BecaActivada`), seguimiento académico y ciclo de vida. Durante la primera etapa (mientras Otorgamiento siga en Programas), carta y compromiso provienen de la consulta consolidada de Reportería (Área 6B) junto con los hitos financieros de Desembolsos (D8); tras el traslado de Otorgamiento (segunda etapa), carta y compromiso pasan a leerse de la bitácora local. Correlacionar por `becaId`, deduplicar y preservar la vista parcial.

### 1. Fuente de la línea de tiempo
Puerto `IFuenteDeLineaDeTiempo`:
- Adaptador propio: lee la `bitacora` local de Gestión de la Beca (otorgamiento, reportes, evaluaciones, renovaciones, suspensiones, pausas, conclusión, revocación; y carta/compromiso cuando se ejecute la segunda etapa).
- Adaptador de Reportería (Área 6B): consulta hitos consolidados externos por `becaId` (desembolsos de Área 4 y, durante la primera etapa, carta y compromiso de Programas según D8).
La consulta combina ambos por `becaId`, deduplica y ordena por instante. Si Reportería no responde, devuelve los hitos propios e indica que la vista es parcial.

### 2. Detalle por rol
Un proyector asigna a cada evento un `NivelDeDetalle` (`Becario` o `Fundacion`). El Becario ve motivo y acción esperada; la Fundación ve además actor y justificación. Nunca se incluyen números de cuenta ni datos de pago completos.

### 3. Autorización
- `Becario`: solo su beca (`becarioId` del token).
- `Coordinador`: programas asignados; `Administrador financiero` y `Direccion` según su alcance.
- Cualquier otro caso: 403 sin revelar la existencia de la beca.

### 4. API
| Método y ruta (prefijo objetivo `/api/becas`, sujeto a D13) | Caso de uso | Autorización |
|---|---|---|
| `GET /mi-beca/linea-de-tiempo?becaId=&tipo=&periodo=` | línea de tiempo del Becario (`becaId` opcional; si tiene varias becas permite elegir cuál consultar validando que pertenezca al `becarioId` del token) | `Becario` |
| `GET /becas/{becaId}/linea-de-tiempo?tipo=&periodo=` | línea de tiempo para la Fundación | `Coordinador`, `Financiero`, `Direccion` |
| `GET /mi-beca` | lista de becas de la persona | `Becario` |

### 5. Beca recién otorgada y documentos asociados
Si solo hay hitos de otorgamiento, la respuesta incluye `proximoPaso` (compromiso o datos de pago) según el estado y `compromisoExigido`. Si un hito referencia un documento (`ReferenciaDeArchivo` en Firebase), el detalle expone su enlace de acceso temporal resuelto por `IAlmacenDeArchivos` previa validación de autorización.

## Risks / Trade-offs

- [Reportería o la fuente financiera puede estar indisponible] → la consulta se degrada con aviso de vista parcial.
- [Fuga de información entre roles] → el nivel de detalle se decide en el servidor, nunca en el cliente.

## Migration Plan

Sin cambios de esquema (índice por `beca_id` e instante en `bitacora`). Rollback: eliminar el índice.

## Open Questions

- Contrato de consulta de Reportería por `becaId` (D8).
