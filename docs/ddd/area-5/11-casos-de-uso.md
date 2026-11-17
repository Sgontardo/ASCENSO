# 11 · Casos de uso

Un caso de uso por HU. Viven en `Ascenso.Application`; solo orquestan. Los **procesos programados** son servicios de `Application` que invocan comandos y son idempotentes.

| HU | Comando / Consulta | Agregado · método | Puertos que usa |
|---|---|---|---|
| HU-45 | `SuspenderBeca` | `Beca.Suspender` | `IConflictoDeInteresPort` |
| HU-46 | *(proceso diario)* + `PosponerRevisionDeSuspension` | `Beca.PosponerRevisionDeSuspension` | Puerto de consulta, `INotificador` |
| HU-47 | `ReactivarBeca` | `Beca.Reactivar` | `IProveedorEstatusAcademico` (FA-6 de HU-52), `IConflictoDeInteresPort` |
| HU-48 | `RevocarBeca` | `Beca.Revocar` | `IServicioOtp`, `IConflictoDeInteresPort` |
| HU-51 | `EntregarReporteAcademico` | `SeguimientoAcademico.RecibirReporteDelBecario` / `CorregirReporte` | `IAlmacenDeArchivos`, `IConfiguracionDelPrograma` |
| HU-52 | *(proceso al terminar el periodo)* | `SeguimientoAcademico.RecibirReporteCertificado` | `IProveedorEstatusAcademico` (fábrica por universidad), `INotificador` |
| HU-53 | *(proceso diario)* | Consulta + notificación | Puerto de consulta, `INotificador` |
| HU-54 | Manejador de `ReporteAcademicoRecibido` | `SeguimientoAcademico.Evaluar` | `IConfiguracionDelPrograma`, `EvaluadorDePermanencia` |
| HU-55 | `ConfirmarConsecuencia` / `AjustarConsecuencia` / `DescartarConsecuencia` | `SeguimientoAcademico.*Consecuencia` y, si aplica, `Beca.Suspender` / `Revocar` | `IServicioOtp` (revocación), `IConflictoDeInteresPort` |
| HU-56 | `SolicitarRenovacion` | `Beca.SolicitarRenovacion` | `IPresupuestoProgramaPort`, `IConfiguracionDelPrograma`, `IReloj` |
| HU-57 | `AprobarRenovacion` / `RechazarRenovacion` | `Beca.AprobarRenovacion` / `RechazarRenovacion` | `PoliticaDeRenovacion`, `IPresupuestoProgramaPort`, `IConflictoDeInteresPort` |
| HU-58 | *(proceso al cierre de ventana y al fin de periodo)* | `Beca.Concluir` | `IConfiguracionDelPrograma`, `IPresupuestoProgramaPort`, plazo de gracia de finanzas |
| HU-59 | `SolicitarPausa` | `Beca.SolicitarPausa` | `IAlmacenDeArchivos`, `IConfiguracionDelPrograma` |
| HU-60 | `AprobarPausa` / `RechazarPausa` + *(proceso diario)* `AplicarPausa` | `Beca.AprobarPausa` / `RechazarPausa` / `AplicarPausa` | `IConflictoDeInteresPort`, `IReloj` |
| HU-61 | `ConsultarLineaDeTiempo` | Consulta (proyección de la bitácora) | Solo lectura; muestra a cada rol solo sus detalles; niega acceso a becas ajenas |

## Ejemplo de handler: revocar una beca (HU-48)

```csharp
public sealed class RevocarBecaHandler : ICommandHandler<RevocarBeca>
{
    public async Task Handle(RevocarBeca cmd, CancellationToken ct)
    {
        // 1. OTP primero: sus intentos fallidos se guardan en su propia transacción.
        var otp = await _otp.Validar(cmd.ActorId, Operacion.RevocarBeca, cmd.Codigo, ct);
        await _conflictos.Verificar(cmd.ActorId, cmd.BecaId, ct);

        await using var uow = await _uow.BeginAsync(ct);

        // 2. Se bloquea la beca: ordena esta revocación frente a cualquier pago concurrente.
        var beca = await _becas.ObtenerPorIdConBloqueo(cmd.BecaId, ct);

        // 3. Toda la regla vive en el agregado.
        beca.Revocar(cmd.Causa, cmd.Motivo, otp, cmd.Decision);

        await _becas.Guardar(beca, ct);
        await uow.CommitAsync(ct);   // BecaRevocada: los manejadores síncronos del Área 4 cancelan
                                     // los desembolsos dentro de la transacción; el resto sale del outbox.
    }
}
```

## Procesos programados

| Proceso | HU | Idempotencia |
|---|---|---|
| Alerta de revisión de suspensión (diario) | HU-46 | No repite el aviso del mismo día (CA-46.4: cada 7 días). |
| Consulta de reportes a universidades (fin de periodo) | HU-52 | Un reporte por beca y periodo; reintentos espaciados. |
| Alerta de reporte no entregado (diario) | HU-53 | No repite notificaciones ya enviadas el mismo día (FA-4). |
| Cierre de ventana y conclusión de becas | HU-58 | Procesa solo las becas que siguen sin concluir (FA-5). |
| Inicio de pausas aprobadas | HU-60 | Aplica la pausa una sola vez en su fecha de inicio. |