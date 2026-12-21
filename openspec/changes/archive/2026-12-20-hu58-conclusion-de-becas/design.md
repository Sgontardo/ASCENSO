# Design: HU-58 Concluir las becas sin renovación o con la duración cumplida

## Context

Ver `proposal.md` y `specs/seguimiento/spec.md`. Procesos programados de `Application` que invocan `Beca.Concluir` (`11`).

## Goals / Non-Goals

**Goals:** `Beca.Concluir`, proceso de cierre de ventana, proceso de fin de periodo, `AutorizarSolicitudTardia` y plazo de gracia.
**Non-Goals:** cancelar desembolsos o liberar presupuesto (Área 4 y Área 3, por eventos); reactivar o revocar becas Suspendidas.

## Decisions

La consulta de programados se acuerda con Desembolsos en D14. Si no está disponible, se difiere la conclusión. Desembolsos cancela pendientes y Programas libera la reserva que corresponda (D12).

### 1. `Beca.Concluir(causa, contexto)`
Solo desde `Activa`/`Renovada`, sin solicitud de renovación `Pendiente` y sin excepción autorizada (INV-BEC-10, INV-BEC-12). Causas: `SinSolicitudDeRenovacion`, `RenovacionRechazada`, `DuracionCumplida`. Publica `BecaConcluida`.

### 2. Procesos
- **Cierre de ventana:** usa la ventana guardada (HU-56). Marca "sin solicitud" y publica `RenovacionNoSolicitada`.
- **Fin de periodo:** consulta becas candidatas y llama a `Concluir`; omite las Suspendidas (alerta al Coordinador) y las de solicitud Pendiente.
Idempotentes por `(beca, periodo, día)`: al reanudarse procesan solo becas sin concluir, sin repetir liberaciones ni notificaciones (FA-5).

### 3. Excepción del programa
Si `IConfiguracionDelPrograma` define excepción, el Coordinador puede ejecutar `AutorizarSolicitudTardia(plazo, justificacion, contexto)`; retira la marca y habilita `Beca.SolicitarRenovacion` (HU-56) dentro del plazo autorizado.

### 4. Plazo de gracia
Política de `Application` (decisión 7 del DDD), parametrizable (5 días por defecto). Gestión de la Beca consulta un puerto `IConsultaDeDesembolsosPendientes` (Área 4). Si hay programados, avisa al Administrador financiero y difiere la conclusión hasta vencer el plazo; si el puerto no está disponible, **falla cerrado** (no concluye esa beca en esta corrida y se reintenta en la siguiente ejecución, protegiendo el estado final irreversible `Concluida`). El adaptador real queda por acordar con el Área 4.

### 5. API
| Método y ruta | Caso de uso | Autorización |
|---|---|---|
| `POST /api/seguimiento/becas/{becaId}/solicitud-tardia` `{ plazo, justificacion }` | `AutorizarSolicitudTardia` | `Coordinador` + 2FA |

Los procesos no tienen endpoint (Hangfire).

### 6. Eventos
- `RenovacionNoSolicitada`: `becaId`, `becarioId`, `personaId`, `programaId`, `periodoAcademicoId`, `periodo`, `instante`.
- `BecaConcluida`: `becaId`, `becarioId`, `personaId`, `programaId`, `periodo`, `periodoAcademicoId`, `causa`, `motivo`, `versionDeEstado`, `versionFinancieraAnterior`, `instante`. Desembolsos cancela los pendientes. Programas debe liberar presupuesto y cupo conforme a D12. Validar esa liberación antes de la conmutación.
- `SolicitudTardiaAutorizada`: `becaId`, `plazo`, `justificacion`, `instante`.

## Risks / Trade-offs

- [El fin de periodo depende del calendario del Área 7] → se obtiene por consulta HTTP; si no existe, no se ejecuta.
- [La gracia retrasa `BecaConcluida`] → solo cuando hay desembolsos programados.

## Migration Plan

Migración con la marca "sin solicitud", la excepción y la tabla de avance de procesos. Rollback: revertirla.

## Resoluciones y dependencias

El último día de GET /api/calendario/periodos/{id} es inclusivo en la zona de la fundación. Se reevalúan periodos vencidos en ambas corridas diarias. El avance distingue proceso, beca, periodo y día. Se revalida bajo bloqueo antes de confirmar el cambio, la bitácora y el outbox.

D5 requiere el booleano `excepcionAConclusionAutomatica` y el Coordinador asignado. La autorización rige hasta el instante de plazo inclusive. Al vencer sin solicitud se recupera la elegibilidad sin repetir la notificación. D14 queda cerrado ante indisponibilidad incluso tras la gracia. Se cuentan cinco días calendario configurables desde la primera detección positiva y una confirmación de cero programados permite concluir antes. El contrato de Desembolsos requiere la versión financiera anterior real.

Ver [decisiones del Área 5](../../../docs/ddd/area-5/15-decisiones-y-supuestos.md) para D5, D12, D14 y el catálogo pendiente de 6A.
