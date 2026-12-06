using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Domain.Ciclos;

namespace Ascenso.Postulaciones.Infrastructure.Adaptadores;

internal sealed class ProgramasParaCiclosHttp(HttpClient http) : IProgramasParaCiclos
{
    public async Task<ProgramaParaCiclo?> ObtenerAsync(Guid id, CancellationToken ct)
    {
        var programa = await ConsultaParaCiclos.ObtenerAsync<ProgramaParaCiclo>(http, $"{id}/condiciones-para-ciclo", ct);
        if (programa is not null && (programa.Id != id || programa.CoordinadorId == Guid.Empty
            || string.IsNullOrWhiteSpace(programa.Estado) || programa.Elegibilidad is null
            || programa.CupoDisponible < 0 || programa.CupoTotal < programa.CupoDisponible))
        {
            throw new HttpRequestException("Programas devolvió condiciones inválidas para el ciclo.");
        }
        return programa;
    }
}

internal sealed class PeriodosParaCiclosHttp(HttpClient http) : IPeriodosParaCiclos
{
    public async Task<IReadOnlyList<PeriodoParaCiclo>> ListarAsync(CancellationToken ct)
    {
        var periodos = await ConsultaParaCiclos.ObtenerAsync<PeriodoParaCiclo[]>(http, "api/calendario/periodos", ct);
        if (periodos is null || periodos.Any(p => p is null || p.Id == Guid.Empty || !CodigoValido(p.Codigo))
            || periodos.Select(p => p.Id).Distinct().Count() != periodos.Length)
            throw new HttpRequestException("Calendario devolvió un catálogo de periodos inválido.");
        return periodos;
    }

    public async Task<PeriodoParaCiclo?> ObtenerAsync(Guid id, CancellationToken ct)
    {
        var periodo = await ConsultaParaCiclos.ObtenerAsync<PeriodoParaCiclo>(http, $"api/calendario/periodos/{id}", ct);
        if (periodo is not null && (periodo.Id != id || !CodigoValido(periodo.Codigo)))
        {
            throw new HttpRequestException("Calendario devolvió un periodo inválido.");
        }
        return periodo;
    }

    private static bool CodigoValido(string codigo) => !string.IsNullOrWhiteSpace(codigo) && codigo.Length <= 32;
}

internal static class ConsultaParaCiclos
{
    public static async Task<T?> ObtenerAsync<T>(HttpClient http, string ruta, CancellationToken ct) where T : class
    {
        using var respuesta = await http.GetAsync(ruta, ct);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
            return null;
        respuesta.EnsureSuccessStatusCode();
        try
        {
            return await respuesta.Content.ReadFromJsonAsync<T>(cancellationToken: ct)
                ?? throw new HttpRequestException("La dependencia devolvió una respuesta vacía.");
        }
        catch (JsonException ex)
        {
            throw new HttpRequestException("La dependencia devolvió una respuesta inválida.", ex);
        }
    }
}

public sealed class ProgramasParaCiclosSimulado : IProgramasParaCiclos
{
    public static readonly Guid ProgramaId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    public static readonly Guid CoordinadorId = Guid.Parse("33333333-3333-3333-3333-333333333334");

    public Task<ProgramaParaCiclo?> ObtenerAsync(Guid id, CancellationToken ct)
    {
        var universidad = ConveniosSimuladoAdapter.UniversidadDemoId;
        var carrera = ConveniosSimuladoAdapter.CarreraDemoId;
        var elegibilidad = new ElegibilidadHeredada([universidad], [carrera], "Total", "4 periodos",
            [new(universidad, [carrera], "Universidad de demostración", [new(carrera, "Ingeniería Informática")])],
            [new("Promedio mínimo", "Numero", 15, null, true, null)], NombrePrograma: "Beca de demostración");
        return Task.FromResult<ProgramaParaCiclo?>(id == ProgramaId
            ? new(id, CoordinadorId, "Vigente", 25, 20, 3, 2, elegibilidad)
            : null);
    }
}

public sealed class PeriodosParaCiclosSimulado : IPeriodosParaCiclos
{
    public static readonly Guid PeriodoId = Guid.Parse("55555555-5555-5555-5555-555555555555");

    public Task<IReadOnlyList<PeriodoParaCiclo>> ListarAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PeriodoParaCiclo>>([new(PeriodoId, "2026-1")]);

    public Task<PeriodoParaCiclo?> ObtenerAsync(Guid id, CancellationToken ct) =>
        Task.FromResult<PeriodoParaCiclo?>(id == PeriodoId ? new(id, "2026-1") : null);
}
