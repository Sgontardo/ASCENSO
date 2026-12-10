using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Consultas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

public sealed class BecaRepository(GestionDeBecasDbContext db) : IBecaRepository
{
    public async Task<Beca?> ObtenerPorIdAsync(BecaId becaId, CancellationToken ct = default)
    {
        var fila = await db.Becas.SingleOrDefaultAsync(x => x.Id == becaId.Valor, ct);
        return fila is null ? null : await MapearADominioAsync(fila, ct);
    }

    public async Task<Beca?> ObtenerPorIdConBloqueoAsync(BecaId becaId, CancellationToken ct = default)
    {
        var fila = await db.Becas
            .FromSqlInterpolated($"SELECT *, xmin FROM becas WHERE id = {becaId.Valor} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

        return fila is null ? null : await MapearADominioAsync(fila, ct);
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
        foreach (var renovacion in beca.Renovaciones)
        {
            var fila = await db.Renovaciones.FindAsync([renovacion.Id], ct);
            if (fila is null)
            {
                db.Renovaciones.Add(new RenovacionFila
                {
                    Id = renovacion.Id, BecaId = beca.Id.Valor, PeriodoAcademicoId = renovacion.PeriodoAcademicoId,
                    Periodo = renovacion.Periodo.Codigo, Monto = renovacion.Monto.Monto, Moneda = renovacion.Monto.Moneda,
                    ReservaId = renovacion.ReservaId, Estado = renovacion.Estado.ToString()
                });
            }
            else
            {
                if (fila.BecaId != beca.Id.Valor)
                    throw new InvalidOperationException("El identificador de renovación pertenece a otra beca.");
                fila.ReservaId = renovacion.ReservaId;
                fila.Estado = renovacion.Estado.ToString();
            }
        }

        if (existente is null)
        {
            db.Becas.Add(new BecaFila
            {
                Id = beca.Id.Valor,
                OfertaId = beca.OfertaId.Valor,
                BecarioId = beca.BecarioId.Valor,
                PersonaId = beca.PersonaId.Valor,
                ProgramaId = beca.ProgramaId.Valor,
                UniversidadId = beca.UniversidadId.Valor,
                PeriodoActual = beca.PeriodoActual.Codigo,
                PeriodoAcademicoId = beca.PeriodoAcademicoId,
                MontoAprobadoDelPeriodo = beca.MontoAprobadoDelPeriodo.Monto,
                Moneda = beca.MontoAprobadoDelPeriodo.Moneda,
                DuracionEnPeriodos = beca.DuracionEnPeriodos,
                CompromisoExigido = beca.CompromisoExigido,
                CompromisoAprobado = beca.CompromisoAprobado,
                Estado = beca.Estado.ToString(),
                PeriodosCubiertos = beca.PeriodosCubiertos,
                VersionDeEstado = beca.VersionDeEstado,
            });
            return;
        }

        existente.PeriodoActual = beca.PeriodoActual.Codigo;
        existente.PeriodoAcademicoId = beca.PeriodoAcademicoId;
        existente.MontoAprobadoDelPeriodo = beca.MontoAprobadoDelPeriodo.Monto;
        existente.Moneda = beca.MontoAprobadoDelPeriodo.Moneda;
        existente.CompromisoAprobado = beca.CompromisoAprobado;
        existente.Estado = beca.Estado.ToString();
        existente.PeriodosCubiertos = beca.PeriodosCubiertos;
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

        var filas = await db.Renovaciones.Where(r => r.BecaId == f.Id).ToListAsync(ct);
        var renovaciones = filas.Select(r => new Renovacion(r.Id, r.PeriodoAcademicoId,
            PeriodoAcademico.Crear(r.Periodo).Valor, Dinero.Crear(r.Monto, r.Moneda).Valor, r.ReservaId,
            Enum.Parse<EstadoDeRenovacion>(r.Estado)));
        return Beca.Reconstituir(datos, estado, f.VersionDeEstado, f.PeriodosCubiertos, f.CompromisoAprobado, renovaciones);
    }
}

/// <summary>Consultas de lectura sin seguimiento ni bloqueo sobre <c>becas</c> (design.md §6).</summary>
public sealed class BecasQueries(GestionDeBecasDbContext db) : IBecasQueries
{
    public async Task<RenovacionesDeBecaDto?> ObtenerRenovacionesDelTitularAsync(BecaId becaId, PersonaId titular,
        CancellationToken ct = default)
    {
        return await db.Becas.AsNoTracking()
            .Where(b => b.Id == becaId.Valor && b.PersonaId == titular.Valor)
            .Select(b => new RenovacionesDeBecaDto(b.Id, b.Estado, b.DuracionEnPeriodos - b.PeriodosCubiertos,
                db.Renovaciones.Where(r => r.BecaId == b.Id)
                    .OrderByDescending(r => r.Periodo).ThenBy(r => r.Id)
                    .Select(r => new RenovacionDto(r.Id, r.PeriodoAcademicoId, r.Periodo, r.Monto, r.Moneda, r.Estado))
                    .ToList()))
            .SingleOrDefaultAsync(ct);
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
