using System.Net.Http.Json;
using Ascenso.Desembolsos.Application.ReportesFinancieros;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
namespace Ascenso.Desembolsos.Infrastructure.ReportesFinancieros;

public sealed class AlcanceSimulado(string asignacion) : IAlcanceDeProgramas
{
    public Task<Guid[]> Obtener(Guid usuario, CancellationToken ct)
    {
        var partes = asignacion.Split('=', 2);
        if (partes.Length != 2 || !Guid.TryParse(partes[0], out var id) || usuario != id)
            return Task.FromResult(Array.Empty<Guid>());
        return Task.FromResult(partes[1].Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(Guid.Parse).Where(x => x != Guid.Empty).Distinct().ToArray());
    }
}

public sealed class AlcanceDeProgramasHttp(HttpClient http, IConfiguration config) : IAlcanceDeProgramasGlobal
{
    record Contexto(Guid UsuarioId, bool Activo, Guid[]? Programas, string? Alcance = null);
    public async Task<Guid[]> Obtener(Guid usuario, CancellationToken ct) =>
        (await ObtenerAlcance(usuario, ct)).Programas;

    public async Task<AlcancePermitido> ObtenerAlcance(Guid usuario, CancellationToken ct)
    {
        var url = config["AREA7_AUTORIZACION_URL"]?.TrimEnd('/') ?? throw new HttpRequestException();
        var c = await http.GetFromJsonAsync<Contexto>($"{url}/internos/autorizacion/contexto/{usuario}?roles=Coordinador", ct);
        if (c is not { Activo: true } || c.UsuarioId != usuario)
            return new(false, []);
        return string.Equals(c.Alcance, "Todos", StringComparison.OrdinalIgnoreCase)
            ? new(true, [])
            : new(false, c.Programas ?? []);
    }
}

public sealed class PresupuestoProgramaAdapter(HttpClient http, IConfiguration config) : IPresupuestoProgramaPort
{
    record Programa(Guid ProgramaId);
    record Cifras(Guid ProgramaId, string Nombre, string? Periodo, string? Moneda, decimal? PresupuestoTotal,
        decimal? OfertasEmitidas, decimal? BecasSinDesembolsar, decimal? RenovacionesPendientes, decimal? LiberadoPorRevocacion);
    record Detalle(Cifras Cifras, Aporte[] AportesPorDonante);

    async Task<T> Leer<T>(string ruta, CancellationToken ct) where T : class
    {
        var raiz = config["AREA3_PROGRAMAS_URL"]?.TrimEnd('/') ?? throw new HttpRequestException();
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{raiz}/api/programas/{ruta}");
        using var res = await http.SendAsync(req, ct);
        res.EnsureSuccessStatusCode();
        return await res.Content.ReadFromJsonAsync<T>(ct) ?? throw new HttpRequestException();
    }
    public async Task<Guid[]> Listar(CancellationToken ct) =>
        (await Leer<Programa[]>("presupuesto", ct)).Select(p => p.ProgramaId).Distinct().ToArray();

    public async Task<Presupuesto> ObtenerResumen(Guid programaId, string periodo, CancellationToken ct)
    {
        var d = await Leer<Detalle>($"{programaId}/presupuesto?periodo={Uri.EscapeDataString(periodo)}", ct);
        var c = d.Cifras;
        // HU-32 actualmente devuelve acumulados globales. Nunca atribuirlos a un periodo.
        if (c == null || c.ProgramaId != programaId || c.Periodo != periodo || string.IsNullOrWhiteSpace(c.Moneda)
            || c.PresupuestoTotal == null || c.OfertasEmitidas == null || c.BecasSinDesembolsar == null ||
            c.RenovacionesPendientes == null || d.AportesPorDonante == null)
            throw new HttpRequestException("Área 3 no confirmó el presupuesto por periodo y moneda.");
        return new(programaId, c.Nombre, periodo, c.Moneda, c.PresupuestoTotal.Value, c.OfertasEmitidas.Value,
            c.BecasSinDesembolsar.Value, c.RenovacionesPendientes.Value, c.LiberadoPorRevocacion, d.AportesPorDonante);
    }
}

public sealed class PresupuestoProgramaSimulado : IPresupuestoProgramaPort
{
    static readonly Guid ejemplo = Guid.Parse("50000000-0000-0000-0000-000000000001");
    public Task<Guid[]> Listar(CancellationToken ct) => Task.FromResult(new[] { ejemplo });
    public Task<Presupuesto> ObtenerResumen(Guid programaId, string periodo, CancellationToken ct) =>
        Task.FromResult(new Presupuesto(programaId, "Programa simulado", periodo, "USD", 50000, 10000, 9600, 400, 600,
            [new(ejemplo, "Donante simulado", 50000)]));
}

