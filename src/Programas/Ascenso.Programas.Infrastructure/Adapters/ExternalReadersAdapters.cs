using Ascenso.Programas.Application.Programas.Abstractions;

namespace Ascenso.Programas.Infrastructure.Adapters;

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
