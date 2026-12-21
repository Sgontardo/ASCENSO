using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Universidades;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Persistence.Repositories;

/// <summary>HU-30: repositorio del agregado UniversidadAliada (con convenios, carreras y costos).</summary>
public sealed class UniversidadAliadaRepository : IUniversidadAliadaRepository
{
    private readonly BecasDbContext _context;

    public UniversidadAliadaRepository(BecasDbContext context) => _context = context;

    private IQueryable<UniversidadAliada> Completas =>
        _context.Universidades.Include(u => u.Convenios).Include(u => u.Carreras).Include(u => u.Costos).ThenInclude(c => c.Correcciones).AsSplitQuery();

    public async Task AgregarAsync(UniversidadAliada universidad, CancellationToken ct = default)
        => await _context.Universidades.AddAsync(universidad, ct);

    public Task<UniversidadAliada?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
        => Completas.FirstOrDefaultAsync(u => u.Id == id, ct);

    public async Task<UniversidadAliada?> ObtenerParaCostoAsync(Guid id, CancellationToken ct = default)
    {
        // Adquirir el bloqueo antes de leer los costos, dentro de la transacción del comando.
        var bloqueadas = await _context.Database
            .SqlQuery<Guid>($"SELECT id AS \"Value\" FROM programas.universidades_aliadas WHERE id = {id} FOR UPDATE")
            .ToListAsync(ct);
        return bloqueadas.Count == 0 ? null : await ObtenerPorIdAsync(id, ct);
    }

    public Task<UniversidadAliada?> ObtenerPorIdentificacionAsync(string identificacionNormalizada, CancellationToken ct = default)
        => _context.Universidades.FirstOrDefaultAsync(u => u.Identificacion.Normalizada == identificacionNormalizada, ct);

    /// <summary>Búsqueda por nombre o RIF; filtra en memoria porque el nombre es un Value Object convertido.</summary>
    public async Task<IReadOnlyList<UniversidadAliada>> BuscarAsync(string? texto, CancellationToken ct = default)
    {
        var todas = await Completas.AsNoTracking().ToListAsync(ct);
        var filtro = texto?.Trim() ?? string.Empty;
        var rif = new string(filtro.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        return todas
            .Where(u => filtro.Length == 0
                        || u.Nombre.Valor.Contains(filtro, StringComparison.OrdinalIgnoreCase)
                        || (rif.Length > 0 && u.Identificacion.Normalizada.Contains(rif, StringComparison.Ordinal)))
            .OrderBy(u => u.Nombre.Valor, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<IReadOnlyList<Guid>> ObtenerIdsConConvenioVencidoAsync(DateOnly hoy, CancellationToken ct = default)
        => await _context.Convenios
            .Where(c => c.Estado == EstadoConvenio.Vigente && c.Vigencia.Fin < hoy)
            .Select(c => c.UniversidadId)
            .Distinct()
            .ToListAsync(ct);

    public Task<Convenio?> ObtenerConvenioPorIdAsync(Guid convenioId, CancellationToken ct = default)
        => _context.Convenios.AsNoTracking().FirstOrDefaultAsync(c => c.Id == convenioId, ct);
}

/// <summary>
/// HU-30 (design decisión 7): universidades disponibles hoy (convenio Vigente con la fecha dentro de su vigencia) y sus
/// carreras activas. Reemplaza al catálogo simulado de la HU-27 y alimenta las consultas del Área 1.
/// </summary>
public sealed class UniversidadesAliadasReader : IUniversidadesElegiblesReader
{
    private readonly BecasDbContext _context;
    private readonly IReloj _reloj;

    public UniversidadesAliadasReader(BecasDbContext context, IReloj reloj)
    {
        _context = context;
        _reloj = reloj;
    }

    public async Task<IReadOnlyList<UniversidadConConvenioVigente>> ObtenerAsync(CancellationToken ct = default)
    {
        var hoy = FechaDeCaracas.De(_reloj.Ahora);
        var candidatas = await _context.Universidades.AsNoTracking()
            .Include(u => u.Convenios).Include(u => u.Carreras)
            .AsSplitQuery()
            .Where(u => u.Convenios.Any(c => c.Estado == EstadoConvenio.Vigente))
            .ToListAsync(ct);

        return candidatas
            .Where(u => u.EstaDisponibleEn(hoy))
            .OrderBy(u => u.Nombre.Valor, StringComparer.OrdinalIgnoreCase)
            .Select(u => new UniversidadConConvenioVigente(u.Id, u.Nombre.Valor,
                u.CarrerasActivas.OrderBy(c => c.Nombre.Valor).Select(c => new CarreraDelConvenioDto(c.Id, c.Nombre.Valor)).ToList()))
            .ToList();
    }
}

/// <summary>HU-30 (paso 8): programas cuya configuración incluye la universidad, leídos de la configuración en JSON.</summary>
public sealed class ProgramasQueUsanUniversidadReader : IProgramasQueUsanUniversidad
{
    private readonly BecasDbContext _context;

    public ProgramasQueUsanUniversidadReader(BecasDbContext context) => _context = context;

    public async Task<IReadOnlyList<Guid>> ObtenerAsync(Guid universidadId, CancellationToken ct = default)
    {
        var configurados = await _context.Programas.AsNoTracking()
            .Where(p => p.Configuracion != null)
            .Select(p => new { p.Id, p.Configuracion })
            .ToListAsync(ct);

        return configurados
            .Where(p => p.Configuracion!.Universidades.Any(u => u.UniversidadId == universidadId))
            .Select(p => p.Id)
            .ToList();
    }
}

/// <summary>HU-31: la oferta persistida acredita el cálculo y la tabla conserva las demás constancias.</summary>
public sealed class UsoDeCostosDeMatriculaReader : IUsoDeCostosDeMatricula
{
    private readonly BecasDbContext _context;

    public UsoDeCostosDeMatriculaReader(BecasDbContext context) => _context = context;

    public async Task<bool> SeUsoAsync(Guid universidadId, Guid carreraId, Guid periodoAcademicoId, CancellationToken ct = default)
        => await _context.UsosDeCostos.AnyAsync(u => u.UniversidadId == universidadId && u.CarreraId == carreraId
                                                    && u.PeriodoAcademicoId == periodoAcademicoId, ct)
           || await _context.Ofertas.AnyAsync(o => o.UniversidadId == universidadId && o.CarreraId == carreraId
                                                   && o.PeriodoAcademicoId == periodoAcademicoId
                                                   && (o.TipoDeCobertura == TipoCobertura.Total || o.TipoDeCobertura == TipoCobertura.Parcial), ct);
}
