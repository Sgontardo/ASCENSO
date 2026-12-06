# Design: HU-61 Consultar la línea de tiempo de la beca

## Context

Ver `proposal.md` y `specs/seguimiento/spec.md`. Es una consulta sin agregado (CQRS ligero, `11`): proyección de la bitácora, sin escritura.

## Goals / Non-Goals

**Goals:** `ConsultarLineaDeTiempo` de solo lectura, filtros, detalle por rol y control de acceso.
**Non-Goals:** escribir en la bitácora; consolidar la bitácora de otras áreas (Área 6); pantallas de Next.js.

## Decisions

### 1. Fuente de la línea de tiempo
Puerto `IFuenteDeLineaDeTiempo`:
- Adaptador propio: lee `seguimiento.bitacora` (otorgamiento, reportes, evaluaciones, renovaciones, suspensiones, pausas, conclusión, revocación).
- Adaptador de Auditoría (Área 6): consulta los hitos consolidados de otras áreas (carta y compromiso del Área 3, desembolsos del Área 4).
La consulta combina ambos por `becaId` y ordena por instante. Si Auditoría no responde, devuelve los hitos propios e indica que la vista es parcial.

### 2. Detalle por rol
Un proyector asigna a cada evento un `NivelDeDetalle` (`Becario` o `Fundacion`). El Becario ve motivo y acción esperada; la Fundación ve además actor y justificación. Nunca se incluyen números de cuenta ni datos de pago completos.

### 3. Autorización
- `Becario`: solo su beca (`becarioId` del token).
- `Coordinador`: programas asignados; `Administrador financiero` y `Direccion` según su alcance.
- Cualquier otro caso: 403 sin revelar la existencia de la beca.

### 4. API
| Método y ruta (`/api/seguimiento`) | Caso de uso | Autorización |
|---|---|---|
| `GET /mi-beca/linea-de-tiempo?becaId=&tipo=&periodo=` | línea de tiempo del Becario (`becaId` opcional; si tiene varias becas permite elegir cuál consultar validando que pertenezca al `becarioId` del token) | `Becario` |
| `GET /becas/{becaId}/linea-de-tiempo?tipo=&periodo=` | línea de tiempo para la Fundación | `Coordinador`, `Financiero`, `Direccion` |
| `GET /mi-beca` | lista de becas de la persona | `Becario` |

### 5. Beca recién otorgada y documentos asociados
Si solo hay hitos de otorgamiento, la respuesta incluye `proximoPaso` (compromiso o datos de pago) según el estado y `compromisoExigido`. Si un hito referencia un documento (`ReferenciaDeArchivo` en Firebase), el detalle expone su enlace de acceso temporal resuelto por `IAlmacenDeArchivos` previa validación de autorización.

## Risks / Trade-offs

- [La bitácora de otras áreas vive en el Área 6] → la consulta se degrada con aviso de vista parcial.
- [Fuga de información entre roles] → el nivel de detalle se decide en el servidor, nunca en el cliente.

## Migration Plan

Sin cambios de esquema (índice por `beca_id` e instante en `bitacora`). Rollback: eliminar el índice.

## Open Questions

- Contrato de consulta de Auditoría (Área 6) por `becaId`.
