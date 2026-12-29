using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Domain.Historial;
using Ascenso.Programas.Domain.Becarios;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Persistence.Repositories;

/// <summary>HU-34: repositorio del agregado OfertaDeBeca.</summary>
public sealed class OfertaRepository : IOfertaRepository
{
    private static readonly EstadoOferta[] Vigentes = [EstadoOferta.Emitida, EstadoOferta.Aceptada];
    private readonly BecasDbContext _context;

    public OfertaRepository(BecasDbContext context) => _context = context;

    public async Task AgregarAsync(OfertaDeBeca oferta, CancellationToken ct = default) => await _context.Ofertas.AddAsync(oferta, ct);

    public Task<OfertaDeBeca?> ObtenerPorIdAsync(Guid ofertaId, CancellationToken ct = default)
        => _context.Ofertas.FirstOrDefaultAsync(o => o.Id == ofertaId, ct);

    public Task<bool?> ObtenerExigenciaDeCompromisoAsync(Guid becaId, CancellationToken ct = default)
        => _context.Ofertas
            .Where(o => o.BecaId == becaId && o.Estado == EstadoOferta.Aceptada)
            .Select(o => (bool?)o.ExigeCompromiso)
            .SingleOrDefaultAsync(ct);

    public Task<bool> ExisteVigenteParaPostulacionAsync(Guid postulacionId, CancellationToken ct = default)
        => _context.Ofertas.AnyAsync(o => o.PostulacionId == postulacionId && Vigentes.Contains(o.Estado), ct);

    public async Task<IReadOnlyList<Guid>> ObtenerIdsEmitidasVencidasAsync(DateTimeOffset ahora, CancellationToken ct = default)
        => await _context.Ofertas.AsNoTracking()
            .Where(o => o.Estado == EstadoOferta.Emitida && o.FechaLimiteDeRespuesta < ahora)
            .OrderBy(o => o.FechaLimiteDeRespuesta)
            .Select(o => o.Id)
            .ToListAsync(ct);

    public Task<OfertaDeBeca?> ObtenerPorBecaAsync(Guid becaId, CancellationToken ct = default)
        => _context.Ofertas.AsNoTracking().FirstOrDefaultAsync(o => o.BecaId == becaId, ct);
}

/// <summary>
/// HU-34 y HU-35: beneficios vigentes para validar la acumulación y el doble beneficio.
/// Las ofertas aceptadas conservan su estado y la vigencia de la beca se consulta en el historial.
/// </summary>
public sealed class BecasVigentesReader : IBecasVigentesReader
{
    private readonly BecasDbContext _context;

    public BecasVigentesReader(BecasDbContext context) => _context = context;

    public async Task<IReadOnlyList<BecaVigente>> DelPostulanteAsync(Guid postulanteId, Guid? excluirOferta = null, CancellationToken ct = default)
    {
        var deOfertas = await _context.Ofertas.AsNoTracking()
            .Where(o => o.PostulanteId == postulanteId && (excluirOferta == null || o.Id != excluirOferta))
            .Where(o => o.Estado == EstadoOferta.Emitida ||
                (o.Estado == EstadoOferta.Aceptada && !_context.HistorialBecas.Any(b =>
                    b.BecaId == o.BecaId && (b.Estado == EstadosDeBeca.Revocada || b.Estado == EstadosDeBeca.Concluida))))
            .Select(o => new BecaVigente(o.ProgramaId, o.PeriodoAcademicoId, o.TipoDeCobertura == TipoCobertura.Total))
            .ToListAsync(ct);
        // HU-39: también las becas vigentes del historial (estado según el Área 5).
        var deBecas = await _context.HistorialBecas.AsNoTracking()
            .Where(b => b.PostulanteId == postulanteId && BecasVigentesDelHistorial.Contains(b.Estado))
            .Select(b => new BecaVigente(b.ProgramaId, b.PeriodoAcademicoId, b.EsCompleta))
            .ToListAsync(ct);
        return deOfertas.Concat(deBecas).ToList();
    }

    private static readonly string[] BecasVigentesDelHistorial = ["Otorgada", "Activa", "Suspendida", "Renovada"];
}

/// <summary>HU-34: bandeja <c>postulaciones_seleccionadas</c> (modelo de lectura alimentado por el Área 2).</summary>
public sealed class PostulacionesSeleccionadasReader : IPostulacionesSeleccionadasReader
{
    private readonly BecasDbContext _context;

    public PostulacionesSeleccionadasReader(BecasDbContext context) => _context = context;

    public async Task<PostulacionSeleccionada?> ObtenerAsync(Guid postulacionId, CancellationToken ct = default)
        => (await _context.PostulacionesSeleccionadas.AsNoTracking()
            .FirstOrDefaultAsync(p => p.PostulacionId == postulacionId && p.AtendidaEn == null, ct))?.ADto();

    public async Task<IReadOnlyList<PostulacionSeleccionada>> PendientesDelProgramaAsync(Guid programaId, CancellationToken ct = default)
        => (await _context.PostulacionesSeleccionadas.AsNoTracking()
                .Where(p => p.ProgramaId == programaId && p.AtendidaEn == null)
                .OrderBy(p => p.Origen).ThenBy(p => p.RecibidaEn)
                .ToListAsync(ct))
            .Select(p => p.ADto()).ToList();

    public async Task<string?> IdentificacionAsync(Guid postulacionId, CancellationToken ct = default)
        => await _context.PostulacionesSeleccionadas.AsNoTracking()
            .Where(p => p.PostulacionId == postulacionId).Select(p => p.Identificacion).FirstOrDefaultAsync(ct);

    public Task<string?> IdentificacionDelTitularAsync(Guid postulacionId, Guid programaId, Guid postulanteId, CancellationToken ct)
        => _context.PostulacionesSeleccionadas.AsNoTracking()
            .Where(p => p.PostulacionId == postulacionId && p.ProgramaId == programaId && p.PostulanteId == postulanteId)
            .Select(p => p.Identificacion).FirstOrDefaultAsync(ct);

    public async Task<string?> ObtenerNombreAsync(Guid postulacionId, CancellationToken ct = default)
    {
        var fila = await _context.PostulacionesSeleccionadas.AsNoTracking()
            .Where(p => p.PostulacionId == postulacionId)
            .Select(p => new { p.NombreDelPostulante, p.Identificacion })
            .FirstOrDefaultAsync(ct);
        if (fila is null || string.IsNullOrWhiteSpace(fila.NombreDelPostulante)) return null;
        // El modelo de lectura usa la identificación como respaldo cuando no conoce el nombre; no se filtra como nombre.
        return string.Equals(fila.NombreDelPostulante, fila.Identificacion, StringComparison.OrdinalIgnoreCase)
            ? null
            : fila.NombreDelPostulante.Trim();
    }

    public async Task RetirarDeLaBandejaAsync(Guid postulacionId, CancellationToken ct = default)
    {
        var fila = await _context.PostulacionesSeleccionadas.FirstOrDefaultAsync(p => p.PostulacionId == postulacionId, ct);
        if (fila is not null) fila.AtendidaEn = DateTimeOffset.UtcNow;
    }
}

/// <summary>HU-35: becarios (uno por postulante).</summary>
public sealed class BecarioRepository : IBecarioRepository
{
    private readonly BecasDbContext _context;

    public BecarioRepository(BecasDbContext context) => _context = context;

    public Task<Becario?> ObtenerPorPostulanteAsync(Guid postulanteId, CancellationToken ct = default)
        => _context.Becarios.FirstOrDefaultAsync(b => b.PostulanteId == postulanteId, ct);

    public Task<Becario?> ObtenerPorUsuarioAsync(Guid usuarioId, CancellationToken ct = default)
        => _context.Becarios.FirstOrDefaultAsync(b => b.UsuarioId == usuarioId, ct);

    public Task<Becario?> ObtenerPorIdAsync(Guid becarioId, CancellationToken ct = default)
        => _context.Becarios.FirstOrDefaultAsync(b => b.Id == becarioId, ct);

    public async Task<IReadOnlyList<Becario>> ObtenerPorIdsAsync(IReadOnlyCollection<Guid> becarioIds, CancellationToken ct = default)
        => await _context.Becarios.AsNoTracking().Where(b => becarioIds.Contains(b.Id)).ToListAsync(ct);

    public async Task AgregarAsync(Becario becario, CancellationToken ct = default) => await _context.Becarios.AddAsync(becario, ct);
}

/// <summary>HU-35 a HU-38: compromisos del becario.</summary>
public sealed class CompromisoRepository : ICompromisoRepository
{
    private readonly BecasDbContext _context;

    public CompromisoRepository(BecasDbContext context) => _context = context;

    public async Task AgregarAsync(CompromisoDelBecario compromiso, CancellationToken ct = default) => await _context.Compromisos.AddAsync(compromiso, ct);

    private IQueryable<CompromisoDelBecario> ConVersiones => _context.Compromisos.Include("_versiones");

    public Task<CompromisoDelBecario?> ObtenerPorBecaAsync(Guid becaId, CancellationToken ct = default)
        => ConVersiones.FirstOrDefaultAsync(c => c.BecaId == becaId, ct);

    public Task<CompromisoDelBecario?> ObtenerPorIdAsync(Guid compromisoId, CancellationToken ct = default)
        => ConVersiones.FirstOrDefaultAsync(c => c.Id == compromisoId, ct);

    public async Task<IReadOnlyList<CompromisoDelBecario>> EnRevisionDeProgramasAsync(IReadOnlyCollection<Guid> programaIds, CancellationToken ct = default)
        => await ConVersiones.AsNoTracking()
            .Where(c => programaIds.Contains(c.ProgramaId) && c.Estado == EstadoCompromiso.EnRevision)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> ObtenerIdsPorAlertarAsync(DateTimeOffset ahora, CancellationToken ct = default)
        => await _context.Compromisos.AsNoTracking()
            .Where(c => !c.AlertaDeVencimientoEmitida && c.FechaLimiteDeEntrega < ahora
                        && (c.Estado == EstadoCompromiso.Pendiente || c.Estado == EstadoCompromiso.Rechazado))
            .Select(c => c.Id)
            .ToListAsync(ct);
}
