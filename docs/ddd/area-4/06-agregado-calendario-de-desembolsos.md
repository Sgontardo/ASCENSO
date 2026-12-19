# 06 · Agregado `CalendarioDeDesembolsos`

**Raíz:** `CalendarioDeDesembolsos` · **Clave:** `BecaId` + `PeriodoAcademico` · **HU:** 42, 43, 44 y el lado financiero de 45, 47, 48.

## Estado

`CalendarioId`, `BecaId`, `PeriodoAcademico`, `MontoAprobadoDelPeriodo`, `Modalidad`, `Desembolsos[]`, `Version`.

**Entidad `Desembolso`:** `DesembolsoId`, `Monto: Dinero`, `FechaProgramada`, `Destinatario`, `Estado`, `DesembolsoOrigenId?`, `PagoRegistrado?`, `FallaRegistrada?`, `DevolucionRegistrada?`.

## Transiciones del desembolso

| Desde | Hacia | HU |
|---|---|---|
| (nuevo) | Programado | HU-42, HU-43 (diferencia del pago parcial), HU-44 (reprogramación) |
| Programado | Pagado | HU-43 |
| Programado | Fallido | HU-44 |
| Pagado | Devuelto | HU-44 |
| Programado | Detenido | HU-45 |
| Detenido | Programado | HU-47 |
| Programado / Detenido | Cancelado | HU-48, HU-44, HU-47 (periodo cerrado), HU-58 |
| Fallido / Devuelto | Cancelado *(solo al cerrar sin reprogramar o por fin de beca; nunca Programado ni Pagado)* | RD-14, HU-44, HU-48 |

## Comportamiento

| Método | Parámetros clave | Evento(s) | HU |
|---|---|---|---|
| `Programar` (fábrica estática) | `becaId`, `periodo`, `montoAprobado`, `modalidad`, `desembolsos`, `CondicionesParaProgramar`, `ContextoDeDecision` | `CalendarioDeDesembolsosProgramado`, `DesembolsoProgramado` | HU-42 |
| `AgregarDesembolso` | `monto`, `fecha`, `destinatario`, `CondicionesParaProgramar` | `DesembolsoProgramado` | HU-42 FA-6 |
| `ConfirmarPago` | `desembolsoId`, `DatosDelPago`, `EstadoBecaParaPagos`, `ComprobanteOtp`, `ContextoDeDecision` | `DesembolsoPagado` | HU-43 |
| `RegistrarFalla` | `desembolsoId`, `MotivoDeFalla`, `fecha` | `DesembolsoFallido` | HU-44 FA-1 |
| `RegistrarDevolucion` | `desembolsoId`, `montoDevuelto`, `MotivoDeDevolucion`, `fecha` | `DesembolsoDevuelto` | HU-44 |
| `Reprogramar` | `desembolsoOrigenId`, `nuevaFecha`, `destinatario?`, `EstadoBecaParaPagos` | `DesembolsoReprogramado` o `DesembolsoCancelado` | HU-44 |
| `DetenerProgramados` | `ContextoDeDecision` | `DesembolsoDetenido` (×n) | HU-45 |
| `ReanudarDetenidos` | `periodoVigente`, `hoy` | `DesembolsoReanudado` / `DesembolsoCancelado` | HU-47 |
| `CancelarPendientesPorFinDeBeca` | `causa` | `DesembolsoCancelado` (×n) | HU-48, HU-58 |
| `PendientesDeResolver` | — | — (consulta) | HU-44 FA-5 |

## Invariantes

| ID | Invariante | Fuente |
|---|---|---|
| INV-CAL-01 | `Σ(Programado + Detenido + Pagado)` de la beca en el periodo ≤ `MontoAprobadoDelPeriodo` (ver decisión 3). | RN-18, CA-42.3, CA-42.6 |
| INV-CAL-02 | Cada monto > 0 y cada fecha dentro del periodo académico. | HU-42 paso 8 |
| INV-CAL-03 | Programar exige `CondicionesParaProgramar` satisfechas: beca `Activa`/`Renovada`; compromiso `Aprobado` si el programa lo exige; datos de pago disponibles si el destinatario es el becario. | RN-17, HU-42 FA-1 a FA-3 |
| INV-CAL-04 | `ConfirmarPago` solo si: desembolso `Programado`; beca `Activa`/`Renovada` **en ese instante** según la consulta previa de estado a Seguimiento (si no puede verificarse, se rechaza); `ComprobanteOtp` válido; fecha de pago no futura; monto pagado ≤ programado; datos completos. | RD-13, RN-11, RN-18, CA-43.2 |
| INV-CAL-05 | Pago parcial: se confirma lo pagado y se crea en la misma operación un `Programado` por la diferencia con la misma fecha. | HU-43 FA-3, CA-43.6 |
| INV-CAL-06 | Un desembolso no `Programado` no puede confirmarse de nuevo; dos confirmaciones simultáneas producen un solo efecto. | HU-43 FA-7, CA-43.5 |
| INV-CAL-07 | `Fallido` solo desde `Programado`; `Devuelto` solo desde `Pagado`; monto devuelto ≤ pagado; motivo obligatorio. | HU-44 |
| INV-CAL-08 | Un `Fallido` o `Devuelto` nunca vuelve a `Programado` ni pasa a `Pagado`; se resuelve con un desembolso nuevo que lo referencia o con su cancelación. | RD-14, CA-44.4 |
| INV-CAL-09 | Al reprogramar, el estado del nuevo depende de la beca: `Activa`/`Renovada` → `Programado`; `Suspendida` → `Detenido`; `Revocada`/`Concluida` → no se crea y el pendiente se cancela. | HU-44 FA-3, FA-4 |
| INV-CAL-10 | Detener afecta a todos los `Programado`; los `Pagado` nunca se tocan. | HU-45 |
| INV-CAL-11 | Reanudar: los `Detenido` del periodo vigente pasan a `Programado` (si su fecha ya pasó, la fecha es hoy); los de periodos cerrados pasan a `Cancelado`. | HU-47 FA-3, FA-4 |
| INV-CAL-12 | Al revocar o concluir, `Programado`, `Detenido` y `Fallido`/`Devuelto` sin resolver pasan a `Cancelado`; los `Pagado` se conservan. | HU-48, HU-58 |
| INV-CAL-13 | Un `Fallido`/`Devuelto` sin resolver no cuenta como pagado en ningún reporte. | HU-44 FA-5, CA-44.6 |

## Efecto de la beca sobre los pagos (HU-45, HU-47, HU-48)

Estos efectos se disparan al recibir, de forma asíncrona e idempotente, `BecaSuspendida`, `BecaReactivada`, `BecaRevocada` y `BecaConcluida`.

| HU | Operación en la beca (Área 5) | Efecto aquí | Resultado financiero |
|---|---|---|---|
| HU-45 | `Beca.Suspender` | `DetenerProgramados` | El comprometido no cambia (CA-45.2). |
| HU-47 | `Beca.Reactivar` | `ReanudarDetenidos` | Lo cancelado por periodo cerrado vuelve al disponible (CA-47.4). |
| HU-48 | `Beca.Revocar` o conclusión de HU-58 | `CancelarPendientesPorFinDeBeca` | Programas cierra la reserva al recibir `BecaRevocada` o `BecaConcluida`. Cada `DesembolsoCancelado` terminal conserva la trazabilidad sin otra liberación. Los Pagados permanecen intactos (CA-48.1). |

## Ejemplo (C#)

```csharp
public sealed class CalendarioDeDesembolsos : AggregateRoot
{
    public Result<ResultadoDeConfirmacion> ConfirmarPago(
        DesembolsoId desembolsoId,
        DatosDelPago pago,
        EstadoBecaParaPagos estadoBeca,
        ComprobanteOtp otp,
        bool confirmaPagoParcial,
        DateTimeOffset ahora)
    {
        var d = Desembolsos.SingleOrDefault(x => x.Id == desembolsoId);
        if (d is null)                               return Result.Failure<ResultadoDeConfirmacion>(DesembolsoErrors.NoEncontrado);
        if (d.Estado != EstadoDesembolso.Programado) return Result.Failure<ResultadoDeConfirmacion>(DesembolsoErrors.YaProcesado);
        if (!estadoBeca.EstaHabilitada)              return Result.Failure<ResultadoDeConfirmacion>(CalendarioErrors.BecaNoHabilitada);
        if (pago.Fecha > ahora)                      return Result.Failure<ResultadoDeConfirmacion>(DesembolsoErrors.FechaDePagoFutura);
        if (pago.Monto > d.Monto)                    return Result.Failure<ResultadoDeConfirmacion>(DesembolsoErrors.MontoSuperaLoProgramado);

        var comprobante = otp.Exigir(Operacion.ConfirmarDesembolso, pago.ActorId);
        if (comprobante.EsFallo)                     return Result.Failure<ResultadoDeConfirmacion>(comprobante.Error);

        var diferencia = d.Monto - pago.Monto;
        if (diferencia.EsPositivo && !confirmaPagoParcial)
            return Result.Failure<ResultadoDeConfirmacion>(DesembolsoErrors.PagoParcialSinConfirmar);

        d.MarcarPagado(pago, ahora);
        if (diferencia.EsPositivo)
            AgregarProgramado(diferencia, d.FechaProgramada, d.Destinatario, origen: d.Id);

        Registrar(new DesembolsoPagado(BecaId, d.Id, pago.Monto, pago.Referencia, d.Destinatario, ahora));
        return Result.Success(ResultadoDeConfirmacion.Exitosa);
    }
}
```