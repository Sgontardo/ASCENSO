# 11 · Casos de uso

Un caso de uso por HU (HU-51 a HU-61). Viven en `Ascenso.Seguimiento.Application`; solo orquestan. Los **procesos programados** son servicios de `Application` que invocan comandos y son idempotentes.

| HU | Comando / Consulta | Agregado · método | Puertos que usa |
|---|---|---|---|
| (Área 3) | Manejador de `OfertaEmitida` (**[CONFIRMAR D1]**) | Proyección auxiliar de `universidadId` | — |
| (Área 3) | Manejador de `OfertaAceptada` | `Beca.Otorgar` (y `Activar` si `!exigeCompromiso`) | `IBecaRepository`, `IConsultaDePeriodos` |
| (Área 3) | Manejador de `CompromisoAprobado` | `Beca.Activar` | `IBecaRepository` |
| HU-51 | `EntregarReporteAcademico` | `SeguimientoAcademico.RecibirReporteDelBecario` / `CorregirReporte` | `IAlmacenDeArchivos`, `IConfiguracionDelPrograma` |
| HU-51 [#20] | Manejador de `PeriodoDeReporteAbierto` | `SeguimientoAcademico.Abrir` | `IBecasQueries`, `IPeriodosDeReporteRepository` |
| HU-52 | *(proceso al terminar el periodo)* | `SeguimientoAcademico.RecibirReporteCertificado` | `IProveedorEstatusAcademico` (fábrica por universidad), `IConsultaDePeriodos`, `INotificador` |
| HU-53 | *(proceso diario)* | Consulta + notificación + propuesta de consecuencia (3ra falta) | Puerto de consulta, `INotificador`, `ISeguimientoAcademicoRepository` |
| HU-54 | Manejador de `ReporteAcademicoRecibido` | `SeguimientoAcademico.Evaluar` | `IConfiguracionDelPrograma`, `EvaluadorDePermanencia` |
| HU-55 | `ConfirmarConsecuencia` / `AjustarConsecuencia` / `DescartarConsecuencia` | `SeguimientoAcademico.*Consecuencia` y, si confirma suspensión/revocación, `Beca.Suspender` / `Beca.Revocar` en **una sola unidad de trabajo** | `IBecaRepository`, `ISeguimientoAcademicoRepository`, `IServicioOtp` (revocación), `IConflictoDeInteresPort` |
| HU-56 | `SolicitarRenovacion` | `Beca.SolicitarRenovacion` | `IConfiguracionDelPrograma`, `IReloj` |
| HU-56 | Manejadores de `PresupuestoReservado` / `ReservaDePresupuestoRechazada` | `Beca.RegistrarResultadoDeReserva` | `IBecaRepository` |
| HU-56 [#20] | Manejador de `VentanaDeRenovacionAbierta` | Guardar la ventana | `IVentanasDeRenovacionRepository` |
| HU-57 | `AprobarRenovacion` / `RechazarRenovacion` | `Beca.AprobarRenovacion` / `RechazarRenovacion` | `PoliticaDeRenovacion`, `IConflictoDeInteresPort` |
| HU-58 | *(proceso al cierre de ventana y al fin de periodo)* | `Beca.Concluir` | `IConfiguracionDelPrograma`, `IConsultaDePeriodos`, `IConsultaDeDesembolsosPendientes` (plazo de gracia) |
| HU-59 | `SolicitarPausa` / `RetirarSolicitudDePausa` | `Beca.SolicitarPausa` / `RetirarSolicitudDePausa` | `IAlmacenDeArchivos`, `IConfiguracionDelPrograma` |
| HU-60 | `AprobarPausa` / `RechazarPausa` + *(proceso diario)* `AplicarPausa` | `Beca.AprobarPausa` / `RechazarPausa` / `AplicarPausa` (`Beca.Suspender` tipo pausa) | `IConflictoDeInteresPort`, `IReloj` |
| HU-61 | `ConsultarLineaDeTiempo` | Consulta (proyección de la bitácora) | `IFuenteDeLineaDeTiempo` (`NivelDeDetalle` por rol; niega acceso a becas ajenas) |

> **Fuera de los 11 changes del Área 5 (HU-45 a HU-48, Área 4):** `SuspenderBeca`, `PosponerRevisionDeSuspension`, `ReactivarBeca` y `RevocarBeca` (directos del Coordinador) se implementan según la decisión A2 sobre el agregado `Beca` (`IConflictoDeInteresPort`, `IProveedorEstatusAcademico` para matrícula, `IServicioOtp` para revocación).

## Ejemplo de handler: confirmar una consecuencia (HU-55)

```csharp
public sealed class ConfirmarConsecuenciaHandler : ICommandHandler<ConfirmarConsecuencia, Result>
{
    public async Task<Result> Handle(ConfirmarConsecuencia cmd, CancellationToken ct)
    {
        await _conflictos.Verificar(cmd.ActorId, cmd.BecaId, ct);

        // Si la consecuencia a confirmar es Revocacion, OTP primero (intentos fallidos en su propia transacción).
        ComprobanteOtp? otp = null;
        if (cmd.RequiereOtp)
        {
            var validacion = await _otp.Validar(cmd.ActorId, Operacion.RevocarBeca, cmd.Huella, cmd.CodigoOtp!, ct);
            if (validacion.EsFallo) return validacion;
            otp = validacion.Valor;
        }

        await using var uow = await _uow.BeginAsync(ct);

        // Orden fijo de bloqueo: Beca -> SeguimientoAcademico (ver 12-consistencia-y-concurrencia.md).
        var beca = await _becas.ObtenerPorIdConBloqueo(cmd.BecaId, ct);
        var seguimiento = await _seguimientos.ObtenerPorBecaYPeriodo(cmd.BecaId, cmd.Periodo, ct);

        var confirmacion = seguimiento.ConfirmarConsecuencia(cmd.ConsecuenciaId, cmd.Justificacion, cmd.Decision);
        if (confirmacion.EsFallo) return confirmacion;

        var efecto = confirmacion.Valor switch
        {
            Consecuencia.Suspension => beca.Suspender(TipoDeSuspension.PorIncumplimientoORevision, cmd.Motivo, cmd.AccionEsperada, cmd.FechaDeRevision, cmd.Decision),
            Consecuencia.Revocacion => beca.Revocar(CausaDeRevocacion.IncumplimientoGrave, cmd.Motivo, otp!, cmd.Huella, cmd.Decision),
            _ => Result.Success()
        };
        if (efecto.EsFallo) return efecto;

        await _becas.Guardar(beca, ct);
        await _seguimientos.Guardar(seguimiento, ct);
        await uow.CommitAsync(ct); // BecaSuspendida / BecaRevocada salen por outbox tras el commit.
        return Result.Success();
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