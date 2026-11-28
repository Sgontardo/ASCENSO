using System.Globalization;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Evaluacion.Infrastructure.Identidad;

/// <summary>
/// Adaptador ACL (D-A2-08) de los conflictos permanentes del Coordinador con el postulante (HU-22 RD-93).
/// <para>
/// Contrato HTTP <b>provisional</b> con Identidad y Acceso (Área 7), a confirmar por esa área:
/// <c>GET {AREA7_CONFLICTOS_URL}/conflictos-de-interes?declaranteId={coordinador}&amp;postulanteId={postulante}</c>
/// responde <c>200 { "tieneConflicto": true|false }</c>. Cualquier otro estado, respuesta vacía o fallo de red se
/// traduce en acceso denegado (fallo cerrado): nunca se interpreta como «sin conflicto».
/// </para>
/// </summary>
internal sealed class ConflictosDelCoordinadorHttp : IConflictosDelCoordinador
{
    private readonly HttpClient _http;

    public ConflictosDelCoordinadorHttp(HttpClient http) => _http = http;

    public async Task<Result<ConflictosDelDecisor>> Obtener(
        UsuarioId coordinadorId, PostulanteId postulanteId, CancellationToken ct = default)
    {
        try
        {
            var respuesta = await _http.GetAsync(
                string.Create(CultureInfo.InvariantCulture,
                    $"conflictos-de-interes?declaranteId={coordinadorId.Valor}&postulanteId={postulanteId.Valor}"),
                ct);

            if (!respuesta.IsSuccessStatusCode)
                return Error.AccesoDenegado;

            var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaArea7>(ct);
            if (cuerpo is null)
                return Error.AccesoDenegado;

            return cuerpo.TieneConflicto
                ? Result.Exito(new ConflictosDelDecisor(postulanteId))
                : Result.Exito(new ConflictosDelDecisor());
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // Fallo cerrado: sin respuesta del Área 7 no se autoriza la decisión.
            return Error.AccesoDenegado;
        }
    }

    private sealed record RespuestaArea7(bool TieneConflicto);
}

/// <summary>
/// Conflictos del Coordinador simulados para desarrollo local y pruebas (D-A2-08). Se registra solo con
/// <c>ConflictosDelCoordinador:UsarSimulado = true</c>, que la API permite únicamente en Development. Lee
/// <c>ConflictosDelCoordinadorSimulado:Conflictos</c> con pares <c>CoordinadorId</c>/<c>PostulanteId</c>.
/// </summary>
internal sealed class ConflictosDelCoordinadorSimulado : IConflictosDelCoordinador
{
    public const string ClaveUsar = "ConflictosDelCoordinador:UsarSimulado";
    public const string SeccionConflictos = "ConflictosDelCoordinadorSimulado:Conflictos";

    private readonly IReadOnlySet<(UsuarioId Coordinador, PostulanteId Postulante)> _conflictos;

    public ConflictosDelCoordinadorSimulado(
        IReadOnlySet<(UsuarioId Coordinador, PostulanteId Postulante)> conflictos) => _conflictos = conflictos;

    public static ConflictosDelCoordinadorSimulado Desde(IConfiguration configuracion) => new(
        configuracion.GetSection(SeccionConflictos).GetChildren()
            .Select(c => (new UsuarioId(Guid.Parse(c["CoordinadorId"]!)),
                new PostulanteId(Guid.Parse(c["PostulanteId"]!))))
            .ToHashSet());

    public Task<Result<ConflictosDelDecisor>> Obtener(
        UsuarioId coordinadorId, PostulanteId postulanteId, CancellationToken ct = default) =>
        Task.FromResult<Result<ConflictosDelDecisor>>(Result.Exito(
            _conflictos.Contains((coordinadorId, postulanteId))
                ? new ConflictosDelDecisor(postulanteId)
                : new ConflictosDelDecisor()));
}
