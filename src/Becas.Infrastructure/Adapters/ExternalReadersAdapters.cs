using Becas.Application.Programas.Abstractions;

namespace Becas.Infrastructure.Adapters;

/// <summary>
/// Adaptador de infraestructura para verificación de periodos académicos (3.1.6).
/// En microservicios se conecta a la API o BD de Gestión Académica.
/// </summary>
public sealed class PeriodoAcademicoReader : IPeriodoAcademicoReader
{
    private readonly HashSet<Guid> _periodosValidos = new();

    public PeriodoAcademicoReader(IEnumerable<Guid>? periodosIniciales = null)
    {
        if (periodosIniciales != null)
        {
            foreach (var id in periodosIniciales)
                _periodosValidos.Add(id);
        }
    }

    public void RegistrarPeriodoValido(Guid periodoId) => _periodosValidos.Add(periodoId);

    public Task<bool> ExisteAsync(Guid periodoId, CancellationToken ct = default)
    {
        // Si no hay ninguno configurado explícitamente, valida que no sea vacío para no bloquear entornos locales
        var existe = _periodosValidos.Count == 0
            ? periodoId != Guid.Empty
            : _periodosValidos.Contains(periodoId);

        return Task.FromResult(existe);
    }
}

/// <summary>
/// Adaptador de infraestructura para validación de donantes (3.1.6, HU-29).
/// </summary>
public sealed class DonanteReader : IDonanteReader
{
    private readonly HashSet<Guid> _donantesInactivos = new();

    public void MarcarInactivo(Guid donanteId) => _donantesInactivos.Add(donanteId);

    public Task<IReadOnlyList<Guid>> ObtenerInactivosAsync(
        IEnumerable<Guid> donantesIds,
        CancellationToken ct = default)
    {
        var inactivos = donantesIds.Where(id => _donantesInactivos.Contains(id)).ToList();
        return Task.FromResult<IReadOnlyList<Guid>>(inactivos);
    }

    public Task<IReadOnlyList<Guid>> ObtenerActivosAsync(
        IEnumerable<Guid> donantesIds,
        CancellationToken ct = default)
    {
        var activos = donantesIds.Where(id => !_donantesInactivos.Contains(id)).ToList();
        return Task.FromResult<IReadOnlyList<Guid>>(activos);
    }
}

/// <summary>
/// Adaptador de infraestructura para validación de usuarios y roles con Keycloak / JWT (3.1.6).
/// </summary>
public sealed class UsuarioReader : IUsuarioReader
{
    private readonly HashSet<Guid> _coordinadores = new();

    public void RegistrarCoordinador(Guid usuarioId) => _coordinadores.Add(usuarioId);

    public Task<bool> EsCoordinadorAsync(Guid usuarioId, CancellationToken ct = default)
    {
        // Si no hay catálogo precargado, acepta cualquier Guid no vacío por defecto
        var esCoordinador = _coordinadores.Count == 0
            ? usuarioId != Guid.Empty
            : _coordinadores.Contains(usuarioId);

        return Task.FromResult(esCoordinador);
    }
}

/// <summary>
/// HU-27 (design decisión 4, tarea 4.3): catálogo simulado de universidades con convenio Vigente hasta que la HU-30
/// registre universidades aliadas reales. Se registra <b>solo</b> en Development y pruebas
/// (<see cref="DependencyInjection.AddUniversidadesElegiblesSimuladas"/>); en Production no existe (D-A2-08).
/// </summary>
public sealed class UniversidadesElegiblesSimuladas : IUniversidadesElegiblesReader
{
    // Datos sembrados con identificadores fijos para pruebas manuales y de integración.
    public static readonly Guid UniversidadCatolica = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000001");
    public static readonly Guid UniversidadCentral = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000002");
    public static readonly Guid IngenieriaInformatica = Guid.Parse("c0c0c0c0-0000-4000-8000-000000000001");
    public static readonly Guid Derecho = Guid.Parse("c0c0c0c0-0000-4000-8000-000000000002");
    public static readonly Guid Medicina = Guid.Parse("c0c0c0c0-0000-4000-8000-000000000003");

    private readonly List<UniversidadConConvenioVigente> _vigentes;

    public UniversidadesElegiblesSimuladas()
    {
        _vigentes =
        [
            new(UniversidadCatolica, "Universidad Católica (simulada)",
                [new(IngenieriaInformatica, "Ingeniería Informática"), new(Derecho, "Derecho")]),
            new(UniversidadCentral, "Universidad Central (simulada)",
                [new(Medicina, "Medicina")])
        ];
    }

    public void RegistrarConvenioVigente(UniversidadConConvenioVigente universidad) => _vigentes.Add(universidad);

    public Task<IReadOnlyList<UniversidadConConvenioVigente>> ObtenerAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<UniversidadConConvenioVigente>>(_vigentes.ToList());
}
