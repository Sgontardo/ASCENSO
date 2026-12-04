using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;

namespace Ascenso.Postulaciones.Infrastructure.Adaptadores;

public sealed class ConveniosHttpAdapter(HttpClient httpClient) : IConvenios
{
    public async Task<IReadOnlyList<UniversidadConvenioDto>> UniversidadesConConvenioVigenteAsync(
        CancellationToken cancellationToken = default)
    {
        using var respuesta = await httpClient.GetAsync(
            "convenios/universidades-vigentes",
            cancellationToken);
        return await LeerCatalogoAsync<UniversidadConvenioDto>(respuesta, cancellationToken);
    }

    public async Task<IReadOnlyList<CarreraElegibleDto>?> CarrerasElegiblesAsync(
        Guid universidadId,
        CancellationToken cancellationToken = default)
    {
        using var respuesta = await httpClient.GetAsync(
            $"convenios/universidades/{universidadId}/carreras",
            cancellationToken);

        if (respuesta.StatusCode == HttpStatusCode.NotFound)
            return null;

        return await LeerCatalogoAsync<CarreraElegibleDto>(respuesta, cancellationToken);
    }

    private static async Task<IReadOnlyList<T>> LeerCatalogoAsync<T>(
        HttpResponseMessage respuesta, CancellationToken cancellationToken)
    {
        respuesta.EnsureSuccessStatusCode();
        try
        {
            return await respuesta.Content.ReadFromJsonAsync<List<T>>(cancellationToken)
                ?? throw new HttpRequestException("Programas no devolvió el catálogo de convenios.");
        }
        catch (JsonException ex)
        {
            throw new HttpRequestException("Programas devolvió un catálogo de convenios inválido.", ex);
        }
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
        try
        {
            var dto = await httpClient.GetFromJsonAsync<PeriodoDto>("api/calendario/periodo-actual", cancellationToken);
            return dto?.Codigo ?? throw new HttpRequestException(
                "El calendario académico no devolvió un período actual.");
        }
        catch (JsonException ex)
        {
            throw new HttpRequestException("El calendario académico devolvió una respuesta inválida.", ex);
        }
    }
}

public sealed class CalendarioAcademicoSimuladoAdapter : ICalendarioAcademico
{
    public Task<string> PeriodoActualAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult("2026-I");
}
