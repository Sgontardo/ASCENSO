using System.Net;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Evaluacion.Infrastructure.Postulaciones;

/// <summary>
/// Adaptador (capa anticorrupción) del expediente del Área 1: <c>GET {AREA1_EXPEDIENTES_URL}/postulaciones/{id}/expediente</c>.
/// Toma solo los datos y los documentos (con su enlace); un 404 significa que no hay expediente. La forma exacta de la
/// respuesta está por acordar con el Área 1 (design de la HU-17, Open Questions).
/// </summary>
internal sealed class ConsultaDeExpedienteHttp : IConsultaDeExpediente
{
    private readonly HttpClient _http;

    public ConsultaDeExpedienteHttp(HttpClient http) => _http = http;

    public async Task<ExpedienteDeEvaluacion?> Obtener(PostulacionId postulacionId, CancellationToken ct = default)
    {
        using var respuesta = await _http.GetAsync($"postulaciones/{postulacionId.Valor}/expediente", ct);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
            return null;
        respuesta.EnsureSuccessStatusCode();

        var expediente = await respuesta.Content.ReadFromJsonAsync<ExpedienteDelArea1>(cancellationToken: ct)
                         ?? throw new InvalidOperationException("El Área 1 devolvió un expediente vacío.");
        return new ExpedienteDeEvaluacion(
            postulacionId,
            (expediente.Datos ?? new()).Select(d => new DatoDelExpediente(d.Nombre ?? string.Empty, d.Valor ?? string.Empty)).ToList(),
            (expediente.Documentos ?? new())
                .Select(d => new DocumentoDelExpediente(d.Nombre ?? string.Empty, d.Tipo ?? string.Empty, d.Enlace ?? string.Empty))
                .ToList());
    }

    private sealed record ExpedienteDelArea1(List<DatoDelArea1>? Datos, List<DocumentoDelArea1>? Documentos);
    private sealed record DatoDelArea1(string? Nombre, string? Valor);
    private sealed record DocumentoDelArea1(string? Nombre, string? Tipo, string? Enlace);
}

/// <summary>
/// Expedientes en memoria para desarrollo local y pruebas mientras el Área 1 no publique su API. Se registra solo con
/// ConsultaDeExpediente:UsarSimulada = true, y la API lo permite únicamente en Development (D-A2-08). Si la postulación
/// no figura en ConsultaDeExpedienteSimulada:Expedientes, devuelve un expediente genérico de ejemplo.
/// </summary>
internal sealed class ConsultaDeExpedienteSimulada : IConsultaDeExpediente
{
    public const string ClaveUsar = "ConsultaDeExpediente:UsarSimulada";
    public const string SeccionExpedientes = "ConsultaDeExpedienteSimulada:Expedientes";

    private readonly IReadOnlyDictionary<PostulacionId, ExpedienteDeEvaluacion> _expedientes;

    public ConsultaDeExpedienteSimulada(IEnumerable<ExpedienteDeEvaluacion> expedientes) =>
        _expedientes = expedientes.ToDictionary(e => e.PostulacionId);

    public static ConsultaDeExpedienteSimulada Desde(IConfiguration configuracion) => new(
        configuracion.GetSection(SeccionExpedientes).GetChildren().Select(e => new ExpedienteDeEvaluacion(
            new PostulacionId(Guid.Parse(e["PostulacionId"]!)),
            e.GetSection("Datos").GetChildren()
                .Select(d => new DatoDelExpediente(d["Nombre"] ?? string.Empty, d["Valor"] ?? string.Empty)).ToList(),
            e.GetSection("Documentos").GetChildren()
                .Select(d => new DocumentoDelExpediente(d["Nombre"] ?? string.Empty, d["Tipo"] ?? string.Empty,
                    d["Enlace"] ?? string.Empty)).ToList())));

    public Task<ExpedienteDeEvaluacion?> Obtener(PostulacionId postulacionId, CancellationToken ct = default) =>
        Task.FromResult<ExpedienteDeEvaluacion?>(_expedientes.GetValueOrDefault(postulacionId) ?? Generico(postulacionId));

    private static ExpedienteDeEvaluacion Generico(PostulacionId postulacionId) => new(
        postulacionId,
        new[] { new DatoDelExpediente("Promedio de notas", "Simulado"), new DatoDelExpediente("Ingreso familiar", "Simulado") },
        new[] { new DocumentoDelExpediente("Constancia de notas", "pdf", "https://almacenamiento.simulado/constancia.pdf") });
}
