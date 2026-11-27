# 11 · Casos de uso

Un caso de uso por HU. Viven en `Ascenso.Application`; solo orquestan: cargan agregados, llaman a sus métodos y guardan. Ninguna regla de negocio vive aquí.

| HU | Comando / Consulta | Agregado · método | Puertos que usa |
|---|---|---|---|
| HU-40 | `RegistrarDatosDePago` | `DatosDePagoDelBecario.Registrar` | `IDatosDePagoRepository`, `IConvenioUniversidadPort` (FA-4) |
| HU-41 | `ModificarDatosDePago` | `DatosDePagoDelBecario.Modificar` | `IServicioOtp`, `IDatosDePagoRepository` |
| HU-42 | `ProgramarCalendario` | `CalendarioDeDesembolsos.Programar` / `AgregarDesembolso` | `IConsultaEstadoBeca`, `IConfiguracionDelPrograma` (compromiso), `IDatosDePagoRepository`, `PlanificadorDeCalendario` |
| HU-43 | `ConfirmarDesembolso` | `CalendarioDeDesembolsos.ConfirmarPago` | `IServicioOtp`, `IConsultaEstadoBeca` (lectura, sin bloqueo), `IDatosDePagoRepository` |
| HU-44 | `RegistrarFallaDeDesembolso`, `RegistrarDevolucion`, `ReprogramarDesembolso` | `RegistrarFalla` / `RegistrarDevolucion` / `Reprogramar` | `IConsultaEstadoBeca` |
| HU-45 *(lado financiero)* | Manejador de `BecaSuspendida` (asíncrono, idempotente) | `DetenerProgramados` | — |
| HU-46 | *(proceso diario)* `RegistrarAvisoDeRevisionVencida` + consulta `ObtenerAlertasDeRevisionDeSuspension` + manejadores de `BecaSuspendida` / `FechaDeRevisionModificada` / `BecaReactivada` / `BecaRevocada` | `RevisionDeSuspension.RegistrarAvisoSiCorresponde` / `Registrar` / `PosponerRevision` / `Resolver` | `IRevisionDeSuspensionRepository`, `IContextoDeBecaPort`, `IReloj`, `INotificador` |
| HU-47 *(lado financiero)* | Manejador de `BecaReactivada` (asíncrono, idempotente) | `ReanudarDetenidos` | `IReloj`, `IConsultaPeriodo` |
| HU-48 *(lado financiero)* | Manejador de `BecaRevocada` (asíncrono, idempotente) | `CancelarPendientesPorFinDeBeca` | — (el Área 3 libera al recibir `DesembolsoCancelado`) |
| HU-49 | `ConsultarMisDesembolsos` | Consulta (modelo de lectura) | Solo lectura; niega acceso a becas ajenas (CA-49.4) |
| HU-50 | `GenerarReporteFinanciero` | Consulta + exportación | `IPresupuestoProgramaPort` (solo lectura: `ObtenerResumen`); segundo plano si el reporte es grande (FA-2) |

## Ejemplo de handler: confirmar un desembolso (HU-43)

```csharp
public sealed class ConfirmarDesembolsoHandler : ICommandHandler<ConfirmarDesembolso, Result<ResultadoDeConfirmacion>>
{
    public async Task<Result<ResultadoDeConfirmacion>> Handle(ConfirmarDesembolso cmd, CancellationToken ct)
    {
        // 1. OTP primero: los intentos fallidos se registran aparte (IRegistroDeSeguridad).
        var otp = await _otp.Validar(cmd.ActorId, Operacion.ConfirmarDesembolso, cmd.Huella, cmd.Codigo, ct);
        if (otp.EsFallo) return Result.Failure<ResultadoDeConfirmacion>(otp.Error);

        // 2. Consulta de lectura a Seguimiento; falla cerrado.
        var estado = await _becas.EstadoParaPagos(cmd.BecaId, ct);
        if (estado.EsFallo) return Result.Failure<ResultadoDeConfirmacion>(CalendarioErrors.EstadoDeBecaNoVerificable);

        // 3. Transacción local con bloqueo de la fila del calendario (no de la beca).
        //    La abre TransaccionBehavior; el handler solo orquesta.
        var calendario = await _calendarios.ObtenerPorDesembolsoConBloqueo(cmd.DesembolsoId, ct);

        var resultado = calendario.ConfirmarPago(
            cmd.DesembolsoId, cmd.Pago, estado.Valor, otp.Valor, cmd.ConfirmaPagoParcial, _reloj.Ahora);
        if (resultado.EsFallo) return resultado;

        await _calendarios.Guardar(calendario, ct); // DesembolsoPagado sale por outbox al confirmar
        return resultado;
    }
}
```