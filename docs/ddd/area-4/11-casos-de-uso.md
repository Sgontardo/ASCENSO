# 11 · Casos de uso

Un caso de uso por HU. Viven en `Ascenso.Application`; solo orquestan: cargan agregados, llaman a sus métodos y guardan. Ninguna regla de negocio vive aquí.

| HU | Comando / Consulta | Agregado · método | Puertos que usa |
|---|---|---|---|
| HU-40 | `RegistrarDatosDePago` | `DatosDePagoDelBecario.Registrar` | `IDatosDePagoRepository`, `IConvenioUniversidadPort` (FA-4) |
| HU-41 | `ModificarDatosDePago` | `DatosDePagoDelBecario.Modificar` | `IServicioOtp`, `IDatosDePagoRepository` |
| HU-42 | `ProgramarCalendario` | `CalendarioDeDesembolsos.Programar` / `AgregarDesembolso` | `IConsultaEstadoBeca`, `IConfiguracionDelPrograma` (compromiso), `IDatosDePagoRepository`, `PlanificadorDeCalendario` |
| HU-43 | `ConfirmarDesembolso` | `CalendarioDeDesembolsos.ConfirmarPago` | `IServicioOtp`, `IConsultaEstadoBeca` (con bloqueo), `IDatosDePagoRepository` |
| HU-44 | `RegistrarFallaDeDesembolso`, `RegistrarDevolucion`, `ReprogramarDesembolso` | `RegistrarFalla` / `RegistrarDevolucion` / `Reprogramar` | `IConsultaEstadoBeca` |
| HU-45 *(lado financiero)* | Manejador de `BecaSuspendida` | `DetenerProgramados` | — |
| HU-47 *(lado financiero)* | Manejador de `BecaReactivada` | `ReanudarDetenidos` | `IReloj`, `IConsultaPeriodo` |
| HU-48 *(lado financiero)* | Manejador de `BecaRevocada` | `CancelarPendientesPorFinDeBeca` | `IPresupuestoProgramaPort` |
| HU-49 | `ConsultarMisDesembolsos` | Consulta (modelo de lectura) | Solo lectura; niega acceso a becas ajenas (CA-49.4) |
| HU-50 | `GenerarReporteFinanciero` | Consulta + exportación | `IPresupuestoProgramaPort`; segundo plano si el reporte es grande (FA-2) |

## Ejemplo de handler: confirmar un desembolso (HU-43)

```csharp
public sealed class ConfirmarDesembolsoHandler : ICommandHandler<ConfirmarDesembolso, ResultadoConfirmacion>
{
    public async Task<ResultadoConfirmacion> Handle(ConfirmarDesembolso cmd, CancellationToken ct)
    {
        // 1. El OTP se valida primero: sus intentos fallidos se guardan en su propia
        //    transacción y no se revierten si el pago se rechaza (ver 12).
        var otp = await _otp.Validar(cmd.ActorId, Operacion.ConfirmarDesembolso, cmd.Codigo, ct);

        await using var uow = await _uow.BeginAsync(ct);

        // 2. Se bloquea la beca ANTES de cargar el calendario (orden de bloqueo).
        var estado = await _becas.EstadoParaPagosConBloqueo(cmd.BecaId, ct);
        var calendario = await _calendarios.ObtenerPorDesembolso(cmd.DesembolsoId, ct);

        // 3. Toda la regla vive en el agregado.
        var resultado = calendario.ConfirmarPago(cmd.DesembolsoId, cmd.Pago, estado, otp, cmd.Decision);

        await _calendarios.Guardar(calendario, ct);
        await uow.CommitAsync(ct);   // DesembolsoPagado: el handler síncrono mueve el presupuesto
                                     // dentro de la transacción; el resto sale del outbox al commit.
        return resultado;
    }
}
```