using System.Net.Http.Json;
using Ascenso.Postulaciones.Application.Abstracciones;

namespace Ascenso.Postulaciones.Infrastructure.Adaptadores;

public sealed class ConveniosHttpAdapter(HttpClient httpClient) : IConvenios
{
    public async Task<IReadOnlyList<UniversidadConvenioDto>> UniversidadesConConvenioVigenteAsync(
        CancellationToken cancellationToken = default)
    {
        var resultado = await httpClient.GetFromJsonAsync<List<UniversidadConvenioDto>>(
            "api/convenios/universidades-vigentes",
            cancellationToken);
        return resultado ?? new List<UniversidadConvenioDto>();
    }

    public async Task<IReadOnlyList<CarreraElegibleDto>?> CarrerasElegiblesAsync(
        Guid universidadId,
        CancellationToken cancellationToken = default)
    {
        var response = await httpClient.GetAsync(
            $"api/convenios/universidades/{universidadId}/carreras",
            cancellationToken);

        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<CarreraElegibleDto>>(cancellationToken);
    }
}

public sealed class ConveniosSimuladoAdapter : IConvenios
{
    public static readonly Guid UniversidadDemoId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid CarreraDemoId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    public Task<IReadOnlyList<UniversidadConvenioDto>> UniversidadesConConvenioVigenteAsync(
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<UniversidadConvenioDto> lista = new[]
        {
            new UniversidadConvenioDto(UniversidadDemoId, "Universidad Central de Venezuela", "Vigente")
        };
        return Task.FromResult(lista);
    }

    public Task<IReadOnlyList<CarreraElegibleDto>?> CarrerasElegiblesAsync(
        Guid universidadId,
        CancellationToken cancellationToken = default)
    {
        if (universidadId != UniversidadDemoId)
            return Task.FromResult<IReadOnlyList<CarreraElegibleDto>?>(null);

        IReadOnlyList<CarreraElegibleDto> carreras = new[]
        {
            new CarreraElegibleDto(CarreraDemoId, "Ingeniería en Informática")
        };
        return Task.FromResult<IReadOnlyList<CarreraElegibleDto>?>(carreras);
    }
}

public sealed class CalendarioAcademicoHttpAdapter(HttpClient httpClient) : ICalendarioAcademico
{
    private sealed record PeriodoDto(string Codigo);

    public async Task<string> PeriodoActualAsync(CancellationToken cancellationToken = default)
    {
        var dto = await httpClient.GetFromJsonAsync<PeriodoDto>("api/calendario/periodo-actual", cancellationToken);
        return dto?.Codigo ?? throw new InvalidOperationException("El calendario académico no devolvió un período actual.");
    }
}

public sealed class CalendarioAcademicoSimuladoAdapter : ICalendarioAcademico
{
    public Task<string> PeriodoActualAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult("2026-I");
}
