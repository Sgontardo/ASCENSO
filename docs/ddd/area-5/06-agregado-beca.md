# 06 · Agregado `Beca`

**Raíz:** `Beca` · **Clave:** `BecaId` · **HU:** 55, 56, 57, 58, 59, 60 (y 45–48 fuera de esta área).

## Estado

`BecaId`, `OfertaId`, `BecarioId`, `ProgramaId`, `CompromisoExigido`, `EstadoBeca`, `PeriodoActual`, `PeriodosCubiertos`, `DuracionEnPeriodos`, `MontoAprobadoDelPeriodo`, `Suspensiones[]`, `Renovaciones[]`, `SolicitudesDePausa[]`, `VersionDeEstado`, `Version`.

## Entidades internas

| Entidad | Campos principales | Estados |
|---|---|---|
| `Suspension` | `Tipo` (`PorIncumplimientoORevision` \| `PausaSolicitada`), `Motivo`, `AccionEsperada`, `FechaDeRevision` (fecha futura o `Indefinida`), decisión | `Vigente`, `Resuelta` |
| `Renovacion` | `PeriodoSiguiente`, `MontoEstimado`, `Reserva` (`ReservaSolicitada` \| `Reservado` \| `SinReserva` \| `MontoPendienteDeCalcular`) | `PendienteDeEvaluacion`, `Aprobada`, `Rechazada` |
| `SolicitudDePausa` | `Motivo`, `Inicio`, `Fin`, `Justificante` (`ReferenciaDeArchivo`) | `Pendiente`, `Aprobada`, `Rechazada`, `Retirada` |

## Transiciones permitidas (RN-26, RD-15, RD-16)

| Desde \ Hacia | Activa | Suspendida | Renovada | Concluida | Revocada |
|---|:-:|:-:|:-:|:-:|:-:|
| **Otorgada** | ✔ | ✘ | ✘ | ✘ | ✔ (RD-15) |
| **Activa** | — | ✔ | ✔ | ✔ | ✔ |
| **Suspendida** | ✔ | — | ✘ | ✘ (HU-58 FA-3) | ✔ |
| **Renovada** | ✘ (solo vía Suspendida) | ✔ | ✔ (nueva renovación) | ✔ | ✔ |
| **Concluida / Revocada** | ✘ | ✘ | ✘ | — | — |

## Comportamiento

| Método | Parámetros clave | Evento(s) | HU |
|---|---|---|---|
| `Otorgar` (fábrica estática) | datos de `OfertaAceptada`, `ContextoDeDecision` | `BecaOtorgada` | aceptación coordinada dentro del contexto |
| `Activar` | `ContextoDeDecision` | `BecaActivada` | evento `CompromisoAprobado` |
| `Suspender` | `Tipo`, `Motivo`, `AccionEsperada`, `FechaDeRevision`, `ContextoDeDecision` | `BecaSuspendida` | comando de Gestión de la Beca (HU-45); también HU-55 y HU-60 |
| `PosponerRevisionDeSuspension` | `nuevaFecha`, `ContextoDeDecision` | `FechaDeRevisionModificada` | comando de Gestión de la Beca (HU-46) |
| `Reactivar` | `VerificacionDeMatricula`, `ContextoDeDecision` | `BecaReactivada` | comando de Gestión de la Beca (HU-47) |
| `Revocar` | `CausaDeRevocacion`, `motivo`, `ComprobanteOtp`, `ContextoDeDecision` | `BecaRevocada` | comando de Gestión de la Beca (HU-48); también HU-55 |
| `SolicitarRenovacion` | `PeriodoSiguiente`, `ventana`, `ContextoDeDecision` | `RenovacionSolicitada` | HU-56 |
| `RegistrarResultadoDeReserva` | `renovacionId`, `ResultadoDeReserva` | `PresupuestoReservado` o `ReservaDePresupuestoRechazada` | HU-56 FA-4 |
| `AprobarRenovacion` | `DictamenDeRenovacion`, `ContextoDeDecision` | `RenovacionAprobada`, `BecaRenovada` | HU-57 |
| `RechazarRenovacion` | `motivo`, `ContextoDeDecision` | `RenovacionRechazada` | HU-57 FA-1 |
| `AutorizarSolicitudTardia` | `plazo`, `justificacion` | `SolicitudTardiaAutorizada` | HU-58 FA-1 |
| `Concluir` | `CausaDeConclusion` | `BecaConcluida` | HU-58 |
| `SolicitarPausa` / `RetirarSolicitudDePausa` | `SolicitudDePausa` / `id` | `PausaSolicitada` / `SolicitudDePausaRetirada` | HU-59 |
| `AprobarPausa` / `RechazarPausa` | `solicitudId`, `ContextoDeDecision` | `PausaAprobada` / `PausaRechazada` | HU-60 |
| `AplicarPausa` | `solicitudId`, `hoy` | `BecaSuspendida` (tipo pausa) | HU-60 paso 5 |

## Invariantes

| ID | Invariante | Fuente |
|---|---|---|
| INV-BEC-01 | Solo existen las transiciones de la tabla; cualquier otra falla con `BecaErrors.TransicionNoPermitida`. | RN-26, RD-15, RD-16 |
| INV-BEC-02 | `Concluida` y `Revocada` son finales: ninguna operación las modifica. | RN-19, CA-47.3, CA-48.4, CA-58.6 |
| INV-BEC-03 | Suspender exige estado `Activa` o `Renovada`, motivo, acción esperada y (fecha de revisión futura **o** marca indefinida). | RF-21, CA-45.4, CA-45.5 |
| INV-BEC-04 | Existe como máximo una suspensión `Vigente`; al reactivar o revocar pasa a `Resuelta`. | HU-45, HU-47, HU-48 |
| INV-BEC-05 | Reactivar solo desde `Suspendida`, con matrícula vigente verificada y justificación. Una beca que venía de `Renovada` vuelve a `Activa`, y el historial conserva que fue renovada. | RF-27, RD-16, CA-47.2 |
| INV-BEC-06 | Revocar desde cualquier estado activo exige causa, motivo y `ComprobanteOtp` válido; es irreversible. | RF-22, RN-11, RD-15 |
| INV-BEC-07 | Solicitar renovación: estado `Activa`/`Renovada`, ventana abierta (hora del servidor), `PeriodosCubiertos < Duración`, sin otra solicitud para el siguiente periodo. | RF-26, RD-18, HU-56 FA-6 |
| INV-BEC-08 | Aprobar renovación exige permanencia `Cumple`, promedio ≥ mínimo de renovación, reserva en estado `Reservado` y ninguna consecuencia pendiente. Al aprobar: `PeriodosCubiertos + 1`, estado `Renovada`, nuevo monto aprobado. | RN-20, CA-57.3, CA-57.4 |
| INV-BEC-09 | Rechazar renovación exige motivo; libera la reserva y deja la beca encaminada a `Concluida` (el cambio ocurre al terminar el periodo). | HU-57 FA-1, FA-5 |
| INV-BEC-10 | Concluir solo desde `Activa`/`Renovada`, sin solicitud de renovación pendiente (RF-38) y sin excepción autorizada. | RN-24, HU-58 |
| INV-BEC-11 | Pausa: solo desde `Activa`/`Renovada`; una sola solicitud `Pendiente`; inicio no pasado, fin posterior al inicio, duración (incluidas extensiones) ≤ máximo del programa; justificante obligatorio. Aprobada, se convierte en una suspensión de tipo pausa con revisión = fecha de fin, sin concluir ni revocar. | RF-27, RN-21 |
| INV-BEC-12 | Todo cambio de estado exige un `ContextoDeDecision` (actor, instante, justificación) y publica el evento correspondiente. | RN-03, RF-35 |
| INV-BEC-13 | `Otorgar` crea una sola beca por `OfertaId`; repetir el evento no crea otra. | #14, #16 |
| INV-BEC-14 | `Activar` solo desde `Otorgada` y, si el programa exige compromiso, solo con `CompromisoAprobado`; si ya está `Activa`, no hace nada ni publica evento. Al activar, `PeriodosCubiertos = 1` (propuesta D-c). | #14, #16 |
| INV-BEC-15 | La reserva de la renovación nace `ReservaSolicitada` y solo cambia a `Reservado` o `SinReserva` al confirmar la respuesta HTTP de Programas. | #17 |

**Aprobar con reserva pendiente.** Se reintenta por HTTP si procede y se conserva la indicación de reserva en curso mientras el resultado sea desconocido. Se aprueba con reserva efectiva (HU-57 FA-2).

## Reglas que se verifican fuera del agregado

El agregado recibe estos datos ya resueltos como parámetros (VO), porque vienen de otros contextos:

- **Conflicto de interés del coordinador** con el becario (precondición de HU-55, 57, 60 y de HU-45, HU-47 y HU-48): `IConflictoDeInteresPort`, verificado en `Application`.
- **Dictamen de renovación**: lo calcula `PoliticaDeRenovacion` con el reporte vigente, la evaluación y la reserva ([09](09-servicios-fabricas-y-repositorios.md)).
- **Matrícula vigente**: `VerificacionDeMatricula`, desde la constancia o la API de la universidad.

## Ejemplo (C#)

```csharp
public sealed class Beca : AggregateRoot
{
    public Result Revocar(
        CausaDeRevocacion causa,
        string motivo,
        ComprobanteOtp otp,
        string huellaEsperada,
        ContextoDeDecision decision)
    {
        if (!Estado.EsActivo)
            return Result.Failure(BecaErrors.TransicionNoPermitida(Estado, EstadoBeca.Revocada));
        if (string.IsNullOrWhiteSpace(motivo))
            return Result.Failure(BecaErrors.MotivoObligatorio);

        var comprobante = otp.Exigir(Operacion.RevocarBeca, decision.ActorId, huellaEsperada);
        if (comprobante.EsFallo)
            return comprobante;

        ResolverSuspensionVigente(decision);   // si estaba Suspendida
        Estado = EstadoBeca.Revocada;          // final e irreversible
        VersionDeEstado++;

        Registrar(new BecaRevocada(Id, causa, motivo, VersionDeEstado, decision));
        return Result.Success();
    }
}
```

La beca reutiliza el `becaId` asignado al aceptar la oferta. La universidad proviene de la oferta local y el código de periodo del contrato de calendario. La vinculación de la reserva queda en D12. Los comandos directos y las consecuencias académicas comparten transiciones y control de versión.
