# Design: HU-55 Aplicar la consecuencia por incumplimiento

## Context

Ver `proposal.md` y `specs/seguimiento/spec.md`. Usa `Beca` (HU-51), `SeguimientoAcademico` y `ConsecuenciaPropuesta` (HU-53/54). Beca y seguimiento son agregados distintos: la orquestación la hace el caso de uso en una sola unidad de trabajo (`05`, `07`).

## Goals / Non-Goals

**Goals:** `Confirmar`/`Ajustar`/`DescartarConsecuencia`; `Beca.Suspender` y `Beca.Revocar` con sus invariantes; bandeja; OTP; conflicto de interés; eventos hacia los demás servicios.
**Non-Goals:**
- **Endpoints directos de HU-45 y HU-48** (suspender o revocar por decisión propia del Coordinador): fuera de esta área. `Suspender` y `Revocar` no se exponen como API aquí.
- **HU-46** (posponer la revisión, `FechaDeRevisionModificada`) y **HU-47** (reactivar, `BecaReactivada`): no se implementan. Si se hacen luego, reutilizan `Suspension` y `EstadoBeca`.
- La alerta diaria de revisión (D11) y los efectos sobre pagos en Desembolsos.

## Decisions

Las consecuencias y los comandos directos de HU-45 y HU-48 comparten la misma máquina de estados. La decisión, la bitácora y el outbox se confirman localmente. Desembolsos, Programas y Evaluación reaccionan según el evento y el estado de sus propios procesos.

### 1. `Beca.Suspender` (operación compartida de HU-45)
Parámetros: `Tipo`, `Motivo`, `AccionEsperada`, `FechaDeRevision` (futura o `Indefinida`), `ContextoDeDecision`. Solo desde `Activa`/`Renovada` (INV-BEC-01, 03); crea una `Suspension` `Vigente` y no admite otra (INV-BEC-04). Publica `BecaSuspendida`. La fecha de revisión de una suspensión por incumplimiento la elige el Coordinador al confirmar; por defecto, indefinida.

### 2. `Beca.Revocar` (operación compartida de HU-48)
Desde cualquier estado activo (`Otorgada`, `Activa`, `Suspendida`, `Renovada`); exige causa, motivo, `ComprobanteOtp` válido y `huellaEsperada` (`otp.Exigir(Operacion.RevocarBeca, decision.ActorId, huellaEsperada)`); resuelve la suspensión vigente si la hay; es irreversible (INV-BEC-06, RD-15). Causa precargada `IncumplimientoGrave`. Publica `BecaRevocada`.

### 3. Orquestación en una unidad de trabajo
Orden de bloqueo `Beca` → `SeguimientoAcademico` (`12`):
1. Verificar conflicto de interés (`IConflictoDeInteresPort`, Área 7) antes de consumir el OTP.
2. Validar OTP (si la consecuencia final es revocación), en su propia transacción.
3. `ObtenerPorIdConBloqueo(beca)`; ejecutar `Suspender` o `Revocar`; luego `ConfirmarConsecuencia`. Si la operación de la beca falla, la consecuencia no queda confirmada.
4. Si la beca ya es `Concluida` o `Revocada`, `CerrarConsecuenciaNoAplicable`.
`Ajustar` ejecuta la consecuencia elegida (llamado —publicando `LlamadoDeAtencionRegistrado`—, suspensión o revocación —exigiendo OTP si sube a revocación—) y registra la original y la elegida. `Descartar` solo notifica al becario.

### 4. OTP
`IServicioOtp.Validar(actorId, Operacion.RevocarBeca, huella, codigo)` → `ComprobanteOtp` (contrato OTP con `Huella` compatible con Desembolsos). Los eventos `CodigoDeVerificacionEnviado` y `VerificacionFallida` se registran aunque la revocación se rechace.

### 5. API
| Método y ruta (prefijo objetivo `/api/becas`, sujeto a D13) | Caso de uso | Autorización |
|---|---|---|
| `GET /incumplimientos` | bandeja de propuestas del Coordinador | `Coordinador` + 2FA |
| `POST /consecuencias/{id}/confirmar` `{ justificacion, motivo?, accionEsperada?, fechaDeRevision?, revisionIndefinida?, codigo? }` | `ConfirmarConsecuencia` | `Coordinador` + 2FA |
| `POST /consecuencias/{id}/ajustar` `{ nuevaConsecuencia, justificacion, motivo?, accionEsperada?, fechaDeRevision?, revisionIndefinida?, codigo? }` | `AjustarConsecuencia` | `Coordinador` + 2FA |
| `POST /consecuencias/{id}/descartar` `{ justificacion }` | `DescartarConsecuencia` | `Coordinador` + 2FA |

El alcance es por programa asignado y sin conflicto de interés; con conflicto se deriva al responsable alterno (Área 7). `ResultadoHttp` como en HU-51; 409 para `Concurrencia.Conflicto`.

### 6. Eventos
- `BecaSuspendida`: `becaId`, `suspensionId`, `becarioId`, `personaId`, `programaId`, `tipo`, `motivo`, `accionEsperada`, `fechaDeRevision` (`null` si indefinida), `revisionIndefinida` (bool), `versionDeEstado`, `instante`.
- `BecaRevocada`: `becaId`, `becarioId`, `personaId`, `programaId`, `causa`, `motivo`, `versionDeEstado`, `instante`. El Área 3 usa `becaId` para liberar la reserva; el Área 4 cancela pendientes.
- `ConsecuenciaConfirmada`, `ConsecuenciaAjustada` (con original y elegida), `ConsecuenciaDescartada`, `LlamadoDeAtencionRegistrado` (si se ajusta a llamado).

### 7. Consistencia entre áreas
No se bloquean pagos ni se modifica presupuesto de forma síncrona: cambia el estado y se publica el evento. La ventana residual la cubren `estado-para-pagos` y la conciliación del Área 4 (decisión 5 del DDD).

## Risks / Trade-offs

- [Sin HU-47, una suspensión por incumplimiento no tiene reactivación en esta área] → queda documentado; la suspensión es observable en la beca y en los eventos.
- [Fecha de revisión de la suspensión por incumplimiento no está definida en HU-55] → el Coordinador la indica o queda indefinida.

## Migration Plan

Migración con `suspensiones`, los campos de decisión de `consecuencias_propuestas` y las tablas de OTP si aplican. Rollback: revertirla.

## Open Questions

- Contrato del servicio OTP compartido (Área 4/7).
- Fecha de revisión por defecto de una suspensión por incumplimiento.
