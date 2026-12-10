using System.Net;
using System.Net.Http.Json;
using System.Globalization;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Evaluacion.Infrastructure.Ciclos;

/// <summary>
/// Adaptador (capa anticorrupción) del ciclo de postulación del Área 1 (HU-03): <c>GET {AREA1_CICLOS_URL}/ciclos/{id}</c>.
/// Solo toma el programa y la fecha de apertura, que guarda en UTC; un 404 significa que el ciclo no existe.
/// La forma exacta de la respuesta está por acordar con el Área 1 (design de la HU-15, Open Questions).
/// </summary>
internal sealed class CatalogoDeCiclosHttp : ICatalogoDeCiclos
{
    private readonly HttpClient _http;

    public CatalogoDeCiclosHttp(HttpClient http) => _http = http;

    public async Task<CicloDePostulacion?> Obtener(CicloId cicloId, CancellationToken ct = default)
    {
        using var respuesta = await _http.GetAsync($"ciclos/{cicloId.Valor}", ct);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
            return null;
        respuesta.EnsureSuccessStatusCode();

        var ciclo = await respuesta.Content.ReadFromJsonAsync<CicloDelArea1>(cancellationToken: ct)
                    ?? throw new InvalidOperationException("El Área 1 devolvió un ciclo vacío.");
        return new CicloDePostulacion(
            new CicloId(ciclo.Id), new ProgramaId(ciclo.ProgramaId), ciclo.Apertura.ToUniversalTime(),
            ciclo.PeriodoAcademicoId);
    }

    private sealed record CicloDelArea1(Guid Id, Guid ProgramaId, DateTimeOffset Apertura, Guid? PeriodoAcademicoId = null);
}

/// <summary>
/// Catálogo de ciclos en memoria, para desarrollo local y pruebas mientras el Área 1 no publique su API.
/// Se registra solo con CatalogoDeCiclos:UsarSimulado = true, y la API lo permite únicamente en Development
/// (D-A2-08). Lee la lista de CatalogoDeCiclosSimulado:Ciclos (Id, ProgramaId, Apertura).
/// </summary>
internal sealed class CatalogoDeCiclosSimulado : ICatalogoDeCiclos
{
    public const string ClaveUsar = "CatalogoDeCiclos:UsarSimulado";
    public const string SeccionCiclos = "CatalogoDeCiclosSimulado:Ciclos";

    private readonly IReadOnlyDictionary<CicloId, CicloDePostulacion> _ciclos;

    public CatalogoDeCiclosSimulado(IEnumerable<CicloDePostulacion> ciclos) =>
        _ciclos = ciclos.ToDictionary(c => c.CicloId);

    public static CatalogoDeCiclosSimulado Desde(IConfiguration configuracion) => new(
        configuracion.GetSection(SeccionCiclos).GetChildren().Select(c => new CicloDePostulacion(
            new CicloId(Guid.Parse(c["Id"]!)),
            new ProgramaId(Guid.Parse(c["ProgramaId"]!)),
            DateTimeOffset.Parse(c["Apertura"]!, CultureInfo.InvariantCulture).ToUniversalTime(),
            Guid.TryParse(c["PeriodoAcademicoId"], out var periodo) ? periodo : null)));

    public Task<CicloDePostulacion?> Obtener(CicloId cicloId, CancellationToken ct = default) =>
        Task.FromResult(_ciclos.GetValueOrDefault(cicloId));
}
