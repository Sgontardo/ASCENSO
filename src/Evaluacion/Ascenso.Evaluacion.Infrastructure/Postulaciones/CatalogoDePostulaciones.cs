using System.Globalization;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Evaluacion.Infrastructure.Postulaciones;

/// <summary>
/// Adaptador (capa anticorrupción) de las postulaciones del Área 1:
/// <c>GET {AREA1_POSTULACIONES_URL}/ciclos/{id}/postulaciones?estado=EnEvaluacion</c>.
/// Toma solo lo que este contexto necesita (03: "algo que se evalúa") y descarta lo que no sea del ciclo pedido.
/// La forma exacta de la respuesta está por acordar con el Área 1 (design de la HU-16, Open Questions).
/// </summary>
internal sealed class CatalogoDePostulacionesHttp : ICatalogoDePostulaciones
{
    private readonly HttpClient _http;

    public CatalogoDePostulacionesHttp(HttpClient http) => _http = http;

    public async Task<IReadOnlyList<PostulacionEnEvaluacion>> ObtenerEnEvaluacion(
        CicloId cicloId, CancellationToken ct = default)
    {
        var postulaciones = await _http.GetFromJsonAsync<List<PostulacionDelArea1>>(
            $"ciclos/{cicloId.Valor}/postulaciones?estado=EnEvaluacion", ct) ?? new List<PostulacionDelArea1>();

        return postulaciones
            .Where(p => p.CicloId == cicloId.Valor)
            .Select(p => new PostulacionEnEvaluacion(
                new PostulacionId(p.Id), new PostulanteId(p.PostulanteId), new CicloId(p.CicloId),
                new ProgramaId(p.ProgramaId), p.NombreDelPostulante ?? string.Empty, p.RecibidaEn.ToUniversalTime(),
                p.Universidad ?? string.Empty, p.Carrera ?? string.Empty,
                string.IsNullOrWhiteSpace(p.Identificacion)
                    ? p.NombreDelPostulante ?? string.Empty
                    : p.Identificacion,
                p.UniversidadId, p.CarreraId))
            .ToList();
    }

    private sealed record PostulacionDelArea1(
        Guid Id, Guid PostulanteId, Guid CicloId, Guid ProgramaId, string? NombreDelPostulante, DateTimeOffset RecibidaEn,
        string? Universidad, string? Carrera, string? Identificacion = null, Guid? UniversidadId = null,
        Guid? CarreraId = null);
}

/// <summary>
/// Postulaciones en memoria, para desarrollo local y pruebas mientras el Área 1 no publique su API.
/// Se registra solo con CatalogoDePostulaciones:UsarSimulado = true, y la API lo permite únicamente en Development
/// (D-A2-08). Lee CatalogoDePostulacionesSimulado:Postulaciones (Id, PostulanteId, CicloId, ProgramaId,
/// NombreDelPostulante, RecibidaEn, Universidad, Carrera).
/// </summary>
internal sealed class CatalogoDePostulacionesSimulado : ICatalogoDePostulaciones
{
    public const string ClaveUsar = "CatalogoDePostulaciones:UsarSimulado";
    public const string SeccionPostulaciones = "CatalogoDePostulacionesSimulado:Postulaciones";

    private readonly IReadOnlyList<PostulacionEnEvaluacion> _postulaciones;

    public CatalogoDePostulacionesSimulado(IEnumerable<PostulacionEnEvaluacion> postulaciones) =>
        _postulaciones = postulaciones.ToList();

    public static CatalogoDePostulacionesSimulado Desde(IConfiguration configuracion) => new(
        configuracion.GetSection(SeccionPostulaciones).GetChildren().Select(p => new PostulacionEnEvaluacion(
            new PostulacionId(Guid.Parse(p["Id"]!)),
            new PostulanteId(Guid.Parse(p["PostulanteId"]!)),
            new CicloId(Guid.Parse(p["CicloId"]!)),
            new ProgramaId(Guid.Parse(p["ProgramaId"]!)),
            p["NombreDelPostulante"] ?? string.Empty,
            DateTimeOffset.Parse(p["RecibidaEn"]!, CultureInfo.InvariantCulture).ToUniversalTime(),
            p["Universidad"] ?? string.Empty,
            p["Carrera"] ?? string.Empty,
            p["Identificacion"] ?? p["NombreDelPostulante"] ?? string.Empty,
            Guid.TryParse(p["UniversidadId"], out var universidad) ? universidad : null,
            Guid.TryParse(p["CarreraId"], out var carrera) ? carrera : null)));

    public Task<IReadOnlyList<PostulacionEnEvaluacion>> ObtenerEnEvaluacion(
        CicloId cicloId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PostulacionEnEvaluacion>>(
            _postulaciones.Where(p => p.CicloId == cicloId).ToList());
}
