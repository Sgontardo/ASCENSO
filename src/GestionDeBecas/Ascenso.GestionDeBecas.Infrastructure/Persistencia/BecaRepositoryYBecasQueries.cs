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
        return fila is null ? null : MapearADominio(fila);
    }

    public async Task<Beca?> ObtenerPorIdConBloqueoAsync(BecaId becaId, CancellationToken ct = default)
    {
        var fila = await BloquearFilaAsync(becaId, ct);
        return fila is null ? null : MapearADominio(fila);
    }

    private Task<BecaFila?> BloquearFilaAsync(BecaId becaId, CancellationToken ct) =>
        db.Becas.FromSqlInterpolated($"SELECT *, xmin FROM becas WHERE id = {becaId.Valor} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    public async Task<Result<Beca>> ObtenerParaSuspensionAsync(BecaId becaId, CancellationToken ct)
    {
        var fila = await BloquearFilaAsync(becaId, ct);
        if (fila is null)
            return Error.NoEncontrado("No se encontró la beca.");
        if (fila.PersonaId == Guid.Empty || fila.ProgramaId == Guid.Empty)
            return Error.AccesoDenegado;
        return MapearADominio(fila);
    }

    public async Task<Beca?> ObtenerPorOfertaIdAsync(OfertaId ofertaId, CancellationToken ct = default)
    {
        var fila = await db.Becas.SingleOrDefaultAsync(x => x.OfertaId == ofertaId.Valor, ct);
        return fila is null ? null : MapearADominio(fila);
    }

    public async Task GuardarAsync(Beca beca, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(beca);
        db.RegistrarAgregado(beca);

        var existente = await db.Becas.FindAsync([beca.Id.Valor], ct);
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
        existente.VersionFinanciera = beca.VersionFinanciera;
        if (beca.SuspensionVigente is { } suspension)
        {
            existente.SuspensionId = suspension.Id;
            existente.TipoSuspension = suspension.Tipo.ToString();
            existente.MotivoSuspension = suspension.Motivo;
            existente.AccionEsperada = suspension.AccionEsperada;
            existente.FechaDeRevision = suspension.FechaDeRevision;
            existente.ActorSuspension = suspension.Decision.ActorId;
            existente.SuspendidaEn = suspension.Decision.Instante.ToUniversalTime();
        }
        existente.VersionDeEstado = beca.VersionDeEstado;
    }

    private static Beca MapearADominio(BecaFila f)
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
                    "Coordinador", f.SuspendidaEn!.Value, f.MotivoSuspension).Valor)
            : null;
        return Beca.Reconstituir(datos, estado, f.VersionDeEstado, f.PeriodosCubiertos, f.CompromisoAprobado,
            f.VersionFinanciera, suspension);
    }
}

/// <summary>Consultas de lectura sin seguimiento ni bloqueo sobre <c>becas</c> (design.md §6).</summary>
public sealed class BecasQueries(GestionDeBecasDbContext db) : IBecasQueries
{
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
