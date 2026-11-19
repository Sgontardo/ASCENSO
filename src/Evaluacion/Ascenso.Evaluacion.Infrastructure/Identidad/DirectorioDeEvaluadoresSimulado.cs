using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Evaluacion.Infrastructure.Identidad;

/// <summary>
/// Directorio de evaluadores en memoria, para desarrollo local y pruebas mientras no haya Keycloak.
/// Se registra solo cuando Keycloak:UsarDirectorioSimulado = true, y la API lo permite únicamente
/// en el entorno Development (D-A2-08). Lee la lista de DirectorioSimulado:Evaluadores.
/// </summary>
internal sealed class DirectorioDeEvaluadoresSimulado : IDirectorioDeEvaluadores
{
    public const string ClaveUsar = "Keycloak:UsarDirectorioSimulado";
    public const string SeccionEvaluadores = "DirectorioSimulado:Evaluadores";

    private readonly IReadOnlyList<MiembroCandidato> _evaluadores;

    public DirectorioDeEvaluadoresSimulado(IEnumerable<MiembroCandidato> evaluadores) =>
        _evaluadores = evaluadores.ToList();

    public static DirectorioDeEvaluadoresSimulado Desde(IConfiguration configuracion) => new(
        configuracion.GetSection(SeccionEvaluadores).GetChildren().Select(e => new MiembroCandidato(
            new UsuarioId(Guid.Parse(e["Id"]!)),
            e["Nombre"]!,
            Enum.Parse<TipoDeMiembro>(e["Tipo"] ?? nameof(TipoDeMiembro.Interno), ignoreCase: true))));

    public Task<IReadOnlyList<MiembroCandidato>> Buscar(string texto, CancellationToken ct = default)
    {
        var filtro = texto.Trim();
        IReadOnlyList<MiembroCandidato> encontrados = _evaluadores
            .Where(e => filtro.Length == 0 || e.Nombre.Contains(filtro, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return Task.FromResult(encontrados);
    }

    public Task<MiembroCandidato?> Obtener(UsuarioId usuarioId, CancellationToken ct = default) =>
        Task.FromResult(_evaluadores.SingleOrDefault(e => e.UsuarioId == usuarioId));
}
