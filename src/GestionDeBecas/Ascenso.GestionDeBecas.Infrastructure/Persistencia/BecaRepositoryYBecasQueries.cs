using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Consultas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using Microsoft.EntityFrameworkCore;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

public sealed class BecaRepository(GestionDeBecasDbContext db) : IBecaRepository
{
    public async Task<Beca?> ObtenerPorIdAsync(BecaId becaId, CancellationToken ct = default)
    {
        var fila = await db.Becas.AsNoTracking().SingleOrDefaultAsync(x => x.Id == becaId.Valor, ct);
        return fila is null ? null : await MapearADominioAsync(fila, ct);
    }

    public async Task<Beca?> ObtenerPorIdConBloqueoAsync(BecaId becaId, CancellationToken ct = default)
    {
        var fila = await BloquearFilaAsync(becaId, ct);
        return fila is null ? null : await MapearADominioAsync(fila, ct);
    }

    private Task<BecaFila?> BloquearFilaAsync(BecaId becaId, CancellationToken ct) =>
        db.Becas.FromSqlInterpolated($"SELECT *, xmin FROM becas WHERE id = {becaId.Valor} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    public async Task<Result<Beca>> ObtenerParaSuspensionAsync(BecaId becaId, CancellationToken ct, bool bloquear = true)
    {
        var fila = bloquear ? await BloquearFilaAsync(becaId, ct)
            : await db.Becas.AsNoTracking().SingleOrDefaultAsync(x => x.Id == becaId.Valor,ct);
        if (fila is null)
            return Error.NoEncontrado("No se encontró la beca.");
        if (fila.PersonaId == Guid.Empty || fila.ProgramaId == Guid.Empty)
            return Error.AccesoDenegado;
        return await MapearADominioAsync(fila, ct);
    }

    public async Task<Beca?> ObtenerPorOfertaIdAsync(OfertaId ofertaId, CancellationToken ct = default)
    {
        var fila = await db.Becas.SingleOrDefaultAsync(x => x.OfertaId == ofertaId.Valor, ct);
        return fila is null ? null : await MapearADominioAsync(fila, ct);
    }

    public async Task GuardarAsync(Beca beca, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(beca);
        db.RegistrarAgregado(beca);

        var existente = await db.Becas.FindAsync([beca.Id.Valor], ct);
        foreach (var evento in beca.EventosPendientes.OfType<EventoDePausa>())
        {
            var pausa = beca.SolicitudesDePausa.Single(p => p.Id == evento.SolicitudId);
            if (evento is PausaSolicitada) db.Add(pausa);
            else
            {
                var fila = await db.Set<SolicitudDePausa>().FindAsync([pausa.Id], ct);
                db.Entry(fila!).CurrentValues.SetValues(pausa);
            }
        }
        // La aplicación diferida y la reactivación solo emiten eventos del ciclo de vida.
        foreach (var e in beca.EventosPendientes.OfType<BecaSuspendida>())
        {
            var pausa = beca.SolicitudesDePausa.SingleOrDefault(p => p.SuspensionId == e.SuspensionId);
            if (pausa == null) continue;
            var fila = await db.Set<SolicitudDePausa>().FindAsync([pausa.Id], ct);
            db.Entry(fila!).CurrentValues.SetValues(pausa);
        }
        foreach (var e in beca.EventosPendientes.OfType<BecaReactivada>())
        {
            var pausa = beca.SolicitudesDePausa.SingleOrDefault(p => p.SuspensionId == e.SuspensionId);
            if (pausa == null) continue;
            var fila = await db.Set<SolicitudDePausa>().FindAsync([pausa.Id], ct);
            db.Entry(fila!).Property(p => p.ReactivadaEn).CurrentValue = e.OcurridoEn.ToUniversalTime();
        }
        foreach (var renovacion in beca.Renovaciones)
        {
            var fila = await db.Renovaciones.FindAsync([renovacion.Id], ct);
            if (fila is null)
            {
                db.Renovaciones.Add(new RenovacionFila
                {
                    Id = renovacion.Id, BecaId = beca.Id.Valor, PeriodoAcademicoId = renovacion.PeriodoAcademicoId,
                    Periodo = renovacion.Periodo.Codigo, Monto = renovacion.Monto?.Monto, Moneda = renovacion.Monto?.Moneda,
                    CoordinadorId = renovacion.CoordinadorId, ResultadoDeReserva = renovacion.Resultado.ToString(),
                    OperacionDeReservaId = renovacion.Monto.HasValue ? renovacion.Id : null,
                    ProximoIntentoEn = renovacion.Resultado == ResultadoDeReserva.ReservaSolicitada ? DateTimeOffset.MinValue : null,
                    ReservaId = renovacion.ReservaId, Estado = renovacion.Estado.ToString()
                });
            }
            else
            {
                if (fila.BecaId != beca.Id.Valor)
                    throw new InvalidOperationException("El identificador de renovación pertenece a otra beca.");
                fila.ReservaId = renovacion.ReservaId;
                fila.ResultadoDeReserva = renovacion.Resultado.ToString();
                if (renovacion.Resultado != ResultadoDeReserva.ReservaSolicitada)
                {
                    fila.ProximoIntentoEn = fila.ReservaEnProcesoHasta = null;
                    fila.UltimoErrorDeReserva = null;
                }
                if (fila.Estado != renovacion.Estado.ToString() && renovacion.Decision != null)
                {
                    fila.Decision = System.Text.Json.JsonSerializer.Serialize(renovacion.Decision);
                }
                // La obligación sobrevive incluso si el proceso que llamó a Programas desaparece.
                var compensar = renovacion.Estado == EstadoDeRenovacion.PendienteDeEvaluacion &&
                    beca.Estado is EstadoBeca.Suspendida or EstadoBeca.Revocada or EstadoBeca.Concluida;
                if ((compensar || renovacion.Estado == EstadoDeRenovacion.Rechazada) &&
                    fila.OperacionDeLiberacionId == null && (renovacion.ReservaId.HasValue ||
                    renovacion.Resultado == ResultadoDeReserva.ReservaSolicitada && fila.IntentosDeReserva > 0))
                {
                    fila.OperacionDeLiberacionId = Guid.NewGuid();
                    fila.ProximaLiberacionEn = DateTimeOffset.MinValue;
                    fila.ProximoIntentoEn = null;
                }
                fila.Estado = renovacion.Estado.ToString();
            }
        }

        if (existente is null)
        {
            existente = new BecaFila
            {
                Id = beca.Id.Valor,
                OfertaId = beca.OfertaId.Valor,
                BecarioId = beca.BecarioId.Valor,
                PersonaId = beca.PersonaId.Valor,
                ProgramaId = beca.ProgramaId.Valor,
                UniversidadId = beca.UniversidadId.Valor,
                DuracionEnPeriodos = beca.DuracionEnPeriodos,
                CompromisoExigido = beca.CompromisoExigido,
            };
            db.Becas.Add(existente);
        }

        existente.PeriodoActual = beca.PeriodoActual.Codigo;
        existente.PeriodoAcademicoId = beca.PeriodoAcademicoId;
        existente.MontoAprobadoDelPeriodo = beca.MontoAprobadoDelPeriodo.Monto;
        existente.Moneda = beca.MontoAprobadoDelPeriodo.Moneda;
        existente.CompromisoAprobado = beca.CompromisoAprobado;
        existente.Estado = beca.Estado.ToString();
        existente.PeriodosCubiertos = beca.PeriodosCubiertos;
        existente.CierreDeRenovacion = beca.Cierre == null ? null : System.Text.Json.JsonSerializer.Serialize(beca.Cierre);
        existente.VersionFinanciera = beca.VersionFinanciera;
        if (beca.SuspensionVigente is { } suspension)
        {
            existente.SuspensionId = suspension.Id;
            existente.TipoSuspension = suspension.Tipo.ToString();
            existente.MotivoSuspension = suspension.Motivo;
            existente.AccionEsperada = suspension.AccionEsperada;
            existente.FechaDeRevision = suspension.FechaDeRevision;
            existente.FinDePausa = suspension.FinDePausa;
            existente.ActorSuspension = suspension.Decision.ActorId;
            existente.SuspendidaEn = suspension.Decision.Instante.ToUniversalTime();
        }
        else
        {
            existente.SuspensionId = existente.ActorSuspension = null;
            existente.TipoSuspension = existente.MotivoSuspension = existente.AccionEsperada = null;
            existente.FechaDeRevision = existente.FinDePausa = null;
            existente.SuspendidaEn = null;
        }
        existente.VersionDeEstado = beca.VersionDeEstado;
    }

    private async Task<Beca> MapearADominioAsync(BecaFila f, CancellationToken ct)
    {
        var estado = Enum.Parse<EstadoBeca>(f.Estado, ignoreCase: false);
        var periodo = PeriodoAcademico.Crear(f.PeriodoActual).Valor;
        var monto = Dinero.Crear(f.MontoAprobadoDelPeriodo, f.Moneda).Valor;

        var datos = new DatosDeOtorgamiento(
            new BecaId(f.Id),
            new OfertaId(f.OfertaId),
            new BecarioId(f.BecarioId),
            new PersonaId(f.PersonaId),
            new ProgramaId(f.ProgramaId),
            new UniversidadId(f.UniversidadId),
            periodo,
            f.PeriodoAcademicoId,
            monto,
            f.DuracionEnPeriodos,
            f.CompromisoExigido);

        var suspension = f.SuspensionId is Guid id
            ? new Suspension(id, Enum.Parse<TipoDeSuspension>(f.TipoSuspension!), f.MotivoSuspension!,
                f.AccionEsperada!, f.FechaDeRevision, ContextoDeDecision.Crear(f.ActorSuspension!.Value,
                    "Coordinador", f.SuspendidaEn!.Value, f.MotivoSuspension).Valor, f.FinDePausa)
            : null;
        var filas = await db.Renovaciones.AsNoTracking().Where(r => r.BecaId == f.Id).ToListAsync(ct);
        var renovaciones = filas.Select(r => new Renovacion(r.Id, r.PeriodoAcademicoId,
            PeriodoAcademico.Crear(r.Periodo).Valor, r.Monto.HasValue ? Dinero.Crear(r.Monto.Value, r.Moneda!).Valor : null, r.ReservaId,
            Enum.Parse<EstadoDeRenovacion>(r.Estado), Enum.Parse<ResultadoDeReserva>(r.ResultadoDeReserva), r.CoordinadorId)
            { LiberacionPendiente = r.OperacionDeLiberacionId != null && r.LiberadaEn == null, Decision = r.Decision == null ? null : System.Text.Json.JsonSerializer.Deserialize<DecisionDeRenovacion>(r.Decision) });
        return Beca.Reconstituir(datos, estado, f.VersionDeEstado, f.PeriodosCubiertos, f.CompromisoAprobado,
            renovaciones, f.VersionFinanciera, suspension, f.CierreDeRenovacion == null ? null :
                System.Text.Json.JsonSerializer.Deserialize<CierreDeRenovacion>(f.CierreDeRenovacion),
            await db.Set<SolicitudDePausa>().AsNoTracking().Where(p => p.BecaId == f.Id).ToArrayAsync(ct));
    }
}

/// <summary>Consultas de lectura sin seguimiento ni bloqueo sobre <c>becas</c> (design.md §6).</summary>
public sealed class BecasQueries(GestionDeBecasDbContext db, IReloj reloj, TimeZoneInfo zona) : IBecasQueries
{
    public Task<List<Guid>> CandidatasAsync(bool fin, Guid? despues, CancellationToken ct) =>
        db.Becas.AsNoTracking().Where(b => (b.Estado == "Activa" || b.Estado == "Renovada" ||
            (fin && b.Estado == "Suspendida")) && (fin || b.CierreDeRenovacion == null))
            .Where(b => despues == null || b.Id.CompareTo(despues.Value) > 0)
            .OrderBy(b => b.Id).Select(b => b.Id).Take(100).ToListAsync(ct);

    public Task<Application.Seguimiento.CandidatoDeReporte[]> Vencidas(DateOnly dia, Guid despues, int lote, CancellationToken ct) =>
        (from s in db.Set<SeguimientoFila>().AsNoTracking()
         join b in db.Becas on s.BecaId equals b.Id
         where s.Id.CompareTo(despues) > 0 && s.Limite < dia &&
            (b.Estado == "Activa" || b.Estado == "Renovada" || b.Estado == "Suspendida") &&
            !db.Set<ReporteFila>().FromSqlRaw("SELECT * FROM reportes_academicos WHERE datos->>'Estado' IN ('Recibido','Evaluado')")
                .Any(r => r.SeguimientoId == s.Id && r.EsVigente)
         orderby s.Id
         select new Application.Seguimiento.CandidatoDeReporte(s.Id, b.Id, s.PeriodoAcademicoId, b.ProgramaId,
            b.UniversidadId, b.TipoSuspension, b.SuspendidaEn, b.FinDePausa)).Take(lote).ToArrayAsync(ct);

    public async Task<RenovacionesDeBecaDto?> ObtenerRenovacionesDelTitularAsync(BecaId becaId, PersonaId titular,
        CancellationToken ct = default)
    {
        var dto = await db.Becas.AsNoTracking()
            .Where(b => b.Id == becaId.Valor && b.PersonaId == titular.Valor)
            .Select(b => new RenovacionesDeBecaDto(b.Id, b.Estado, b.DuracionEnPeriodos - b.PeriodosCubiertos,
                db.Renovaciones.Where(r => r.BecaId == b.Id)
                    .OrderByDescending(r => r.Periodo).ThenBy(r => r.Id)
                    .Select(r => new RenovacionDto(r.Id, r.PeriodoAcademicoId, r.Periodo, r.Monto, r.Moneda, r.Estado, r.ResultadoDeReserva))
                    .ToList()))
            .SingleOrDefaultAsync(ct);
        if (dto == null) return null;
        var beca = await new BecaRepository(db).ObtenerPorIdAsync(becaId, ct);
        if (beca == null || beca.PersonaId != titular) return null;
        var origen = await ContextosDeRenovacion.LeerAsync(db, beca, false, zona, ct);
        var datos = origen?.Item1;
        var ventana = origen == null ? null : beca.VentanaEfectiva(origen.Value.Item2);
        var ahora = reloj.Ahora;
        var duplicada = dto.Solicitudes.Any(r => r.PeriodoAcademicoId == datos?.PeriodoSiguienteId);
        return dto with
        {
            PeriodoSiguiente = datos?.PeriodoSiguiente, PeriodoAcademicoId = datos?.PeriodoSiguienteId,
            MontoEstimado = datos?.Monto, Moneda = datos?.Moneda,
            Ventana = ventana == null ? null : new VentanaDeRenovacionDto(ventana.Desde, ventana.Hasta, ventana.EstaAbiertaEn(ahora)),
            MotivoNoElegibilidad = duplicada ? "Ya existe una solicitud para este periodo." :
                ElegibilidadDeRenovacion.Motivo(beca.Estado, dto.PeriodosRestantes, ventana, ahora)
        };
    }

    public async Task<EstadoDeBecaParaPagosDto?> ObtenerEstadoParaPagosAsync(BecaId becaId, CancellationToken ct = default)
    {
        return await db.Becas
            .AsNoTracking()
            .Where(x => x.Id == becaId.Valor)
            .Select(x => new EstadoDeBecaParaPagosDto(x.BecarioId, x.Estado))
            .SingleOrDefaultAsync(ct);
    }

    public async Task<DetalleDeBecaDto?> ObtenerDetalleAsync(BecaId becaId, CancellationToken ct = default)
    {
        return await db.Becas
            .AsNoTracking()
            .Where(x => x.Id == becaId.Valor)
            .Select(x => new DetalleDeBecaDto(
                x.BecarioId,
                x.ProgramaId,
                x.UniversidadId,
                x.Estado,
                x.PeriodoActual,
                x.MontoAprobadoDelPeriodo,
                x.CompromisoExigido,
                x.CompromisoAprobado,
                x.VersionDeEstado))
            .SingleOrDefaultAsync(ct);
    }
}
