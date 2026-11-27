# 11 · Casos de uso

Un caso de uso por HU. Viven en `Ascenso.Application`; solo orquestan. Los **procesos programados** son servicios de `Application` que invocan comandos y son idempotentes.

| HU | Comando / Consulta | Agregado · método | Puertos que usa |
|---|---|---|---|
| (Área 3) | Manejador de `OfertaAceptada` | `Beca.Otorgar` (y `Activar` si no hay compromiso) | `IBecaRepository` |
| (Área 3) | Manejador de `CompromisoAprobado` | `Beca.Activar` | `IBecaRepository` |
| HU-45 | `SuspenderBeca` | `Beca.Suspender` | `IConflictoDeInteresPort` |
| HU-46 | `PosponerRevisionDeSuspension` (la alerta la ejecuta el Área 4) | `Beca.PosponerRevisionDeSuspension` | — (publica `FechaDeRevisionModificada`) |
| HU-47 | `ReactivarBeca` | `Beca.Reactivar` | `IProveedorEstatusAcademico` (FA-6 de HU-52), `IConflictoDeInteresPort` |
| HU-48 | `RevocarBeca` | `Beca.Revocar` | `IServicioOtp`, `IConflictoDeInteresPort` |
| HU-51 | `EntregarReporteAcademico` | `SeguimientoAcademico.RecibirReporteDelBecario` / `CorregirReporte` | `IAlmacenDeArchivos`, `IConfiguracionDelPrograma` |
| HU-51 [#20] | Manejador de `PeriodoDeReporteAbierto` | `SeguimientoAcademico.Abrir` | `IBecasQueries` |
| HU-52 | *(proceso al terminar el periodo)* | `SeguimientoAcademico.RecibirReporteCertificado` | `IProveedorEstatusAcademico` (fábrica por universidad), `INotificador` |
| HU-53 | *(proceso diario)* | Consulta + notificación | Puerto de consulta, `INotificador` |
| HU-54 | Manejador de `ReporteAcademicoRecibido` | `SeguimientoAcademico.Evaluar` | `IConfiguracionDelPrograma`, `EvaluadorDePermanencia` |
| HU-55 | `ConfirmarConsecuencia` / `AjustarConsecuencia` / `DescartarConsecuencia` | `SeguimientoAcademico.*Consecuencia` y, si aplica, `Beca.Suspender` / `Revocar` | `IServicioOtp` (revocación), `IConflictoDeInteresPort` |
| HU-56 | `SolicitarRenovacion` | `Beca.SolicitarRenovacion` | `IConfiguracionDelPrograma`, `IReloj` |
| HU-56 | Manejadores de `PresupuestoReservado` / `ReservaDePresupuestoRechazada` | `Beca.RegistrarResultadoDeReserva` | — |
| HU-56 [#20] | Manejador de `VentanaDeRenovacionAbierta` | Guardar la ventana | `IVentanasDeRenovacionRepository` |
| HU-57 | `AprobarRenovacion` / `RechazarRenovacion` | `Beca.AprobarRenovacion` / `RechazarRenovacion` | `PoliticaDeRenovacion`, `IConflictoDeInteresPort` |
| HU-58 | *(proceso al cierre de ventana y al fin de periodo)* | `Beca.Concluir` | `IConfiguracionDelPrograma`, plazo de gracia de finanzas |
| HU-59 | `SolicitarPausa` | `Beca.SolicitarPausa` | `IAlmacenDeArchivos`, `IConfiguracionDelPrograma` |
| HU-60 | `AprobarPausa` / `RechazarPausa` + *(proceso diario)* `AplicarPausa` | `Beca.AprobarPausa` / `RechazarPausa` / `AplicarPausa` | `IConflictoDeInteresPort`, `IReloj` |
| HU-61 | `ConsultarLineaDeTiempo` | Consulta (proyección de la bitácora) | Solo lectura; muestra a cada rol solo sus detalles; niega acceso a becas ajenas |

## Ejemplo de handler: revocar una beca (HU-48)

```csharp
public sealed class RevocarBecaHandler : ICommandHandler<RevocarBeca, Result>
{
    public async Task<Result> Handle(RevocarBeca cmd, CancellationToken ct)
    {
        // 1. OTP primero: sus intentos fallidos se guardan en su propia transacción.
        var otp = await _otp.Validar(cmd.ActorId, Operacion.RevocarBeca, cmd.Codigo, ct);
        if (otp.EsFallo) return otp;
        await _conflictos.Verificar(cmd.ActorId, cmd.BecaId, ct);

        await using var uow = await _uow.BeginAsync(ct);

        // 2. Se bloquea la fila de esta beca para serializar los comandos de este servicio.
        var beca = await _becas.ObtenerPorIdConBloqueo(cmd.BecaId, ct);

        // 3. Toda la regla vive en el agregado.
        var resultado = beca.Revocar(cmd.Causa, cmd.Motivo, otp.Valor, cmd.Decision);
        if (resultado.EsFallo) return resultado;

        await _becas.Guardar(beca, ct);
        await uow.CommitAsync(ct);   // BecaRevocada sale por outbox; el Área 4 y el Área 3 reaccionan de forma asíncrona.
        return resultado;
    }
}
```

## Procesos programados

| Proceso | HU | Idempotencia |
|---|---|---|
| Consulta de reportes a universidades (fin de periodo) | HU-52 | Un reporte por beca y periodo; reintentos espaciados. |
| Alerta de reporte no entregado (diario) | HU-53 | No repite notificaciones ya enviadas el mismo día (FA-4). Usa el periodo recibido por evento [#20]. |
| Cierre de ventana y conclusión de becas | HU-58 | Procesa solo las becas que siguen sin concluir (FA-5). Usa la ventana recibida por evento [#20]. |
| Inicio de pausas aprobadas | HU-60 | Aplica la pausa una sola vez en su fecha de inicio. |