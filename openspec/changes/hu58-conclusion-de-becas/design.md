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
| Método y ruta (prefijo objetivo `/api/becas`, sujeto a D13) | Caso de uso | Autorización |
|---|---|---|
| `POST /becas/{id}/solicitud-tardia` `{ plazo, justificacion }` | `AutorizarSolicitudTardia` | `Coordinador` + 2FA |

Los procesos no tienen endpoint (Hangfire).

### 6. Eventos
- `RenovacionNoSolicitada`: `becaId`, `becarioId`, `personaId`, `programaId`, `periodoAcademicoId`, `periodo`, `instante`.
- `BecaConcluida`: `becaId`, `becarioId`, `personaId`, `programaId`, `periodo`, `periodoAcademicoId`, `causa`, `motivo`, `versionDeEstado`, `instante`. Desembolsos cancela los pendientes. Programas debe liberar presupuesto y cupo conforme a D12. Validar esa liberación antes de la conmutación.
- `SolicitudTardiaAutorizada`: `becaId`, `plazo`, `justificacion`, `instante`.

## Risks / Trade-offs

- [El fin de periodo depende del calendario del Área 7] → se obtiene por consulta o evento; si no existe, no se ejecuta.
- [La gracia retrasa `BecaConcluida`] → solo cuando hay desembolsos programados.

## Migration Plan

Migración con la marca "sin solicitud", la excepción y la tabla de avance de procesos. Rollback: revertirla.

## Open Questions

- Fuente de la fecha de fin del periodo (evento o consulta al Área 7).
- Consulta del Área 4 por desembolsos programados.
- Estructura de la excepción en la configuración del programa (Área 3).
