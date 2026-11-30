using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.DobleBeneficio;
using Ascenso.Postulaciones.Domain.Postulantes;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Infrastructure.Adaptadores;

public sealed class HistorialDeBecasHttpAdapter(HttpClient httpClient) : IHistorialDeBecas
{
    public async Task<IReadOnlyList<BecaExistente>> BecasPorIdentificacionAsync(
        Identificacion identificacion,
        CancellationToken cancellationToken = default)
    {
        using var respuesta = await httpClient.PostAsJsonAsync("beneficios-para-postular",
            new { identificacion = $"{identificacion.Tipo}{identificacion.NumeroNormalizado}" }, cancellationToken);
        var beneficios = await JsonDeProgramas.LeerAsync<BeneficioDto?[]>(respuesta, cancellationToken);
        return beneficios.Select(Traducir).ToArray();
    }

    private static BecaExistente Traducir(BeneficioDto? beca)
    {
        if (beca is null || beca.BecaId == Guid.Empty || beca.ProgramaId == Guid.Empty || beca.PeriodoAcademicoId == Guid.Empty
            || beca.EsCompleta is null || string.IsNullOrWhiteSpace(beca.NombrePrograma)
            || !Enum.TryParse<EstadoBeca>(beca.Estado, ignoreCase: false, out var estado) || !Enum.IsDefined(estado))
        {
            throw new HttpRequestException("Programas devolvió un beneficio incompleto.");
        }

        return new BecaExistente(beca.BecaId, beca.ProgramaId, beca.NombrePrograma,
            beca.PeriodoAcademicoId.ToString("D"), beca.EsCompleta.Value ? TipoCobertura.Completa : TipoCobertura.Parcial,
            estado, beca.PeriodoAcademicoId);
    }

    private sealed record BeneficioDto(
        Guid BecaId, Guid ProgramaId, string NombrePrograma, Guid PeriodoAcademicoId, bool? EsCompleta, string Estado);
}

public sealed class HistorialDeBecasSimuladoAdapter : IHistorialDeBecas
{
    public Task<IReadOnlyList<BecaExistente>> BecasPorIdentificacionAsync(
        Identificacion identificacion,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<BecaExistente>>(Array.Empty<BecaExistente>());
}

public sealed class ProgramasHttpAdapter(HttpClient httpClient) : IProgramas
{
    public async Task<ProgramaResumenDto?> ObtenerProgramaAsync(
        Guid programaId,
        CancellationToken cancellationToken = default)
    {
        using var respuesta = await httpClient.GetAsync($"{programaId}/configuracion-para-postular", cancellationToken);
        if (respuesta.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null;

        var programa = await JsonDeProgramas.LeerAsync<ConfiguracionDto>(respuesta, cancellationToken);
        if (programa.Id != programaId || programa.EsCompleta is null || programa.PermiteAcumulacion is null
            || string.IsNullOrWhiteSpace(programa.Estado) || string.IsNullOrWhiteSpace(programa.Nombre))
        {
            throw new HttpRequestException("Programas devolvió una configuración incompleta.");
        }

        return new ProgramaResumenDto(programa.Id, programa.Nombre,
            programa.EsCompleta.Value ? TipoCobertura.Completa : TipoCobertura.Parcial,
            programa.PermiteAcumulacion.Value, programa.Estado);
    }

    private sealed record ConfiguracionDto(Guid Id, string Nombre, bool? EsCompleta, bool? PermiteAcumulacion, string Estado);
}

internal static class JsonDeProgramas
{
    public static async Task<T> LeerAsync<T>(HttpResponseMessage respuesta, CancellationToken cancellationToken)
        where T : class
    {
        respuesta.EnsureSuccessStatusCode();
        try
        {
            return await respuesta.Content.ReadFromJsonAsync<T>(cancellationToken)
                ?? throw new HttpRequestException("Programas devolvió una respuesta vacía.");
        }
        catch (JsonException ex)
        {
            throw new HttpRequestException("Programas devolvió una respuesta inválida.", ex);
        }
    }
}

public sealed class ProgramasSimuladoAdapter : IProgramas
{
    public Task<ProgramaResumenDto?> ObtenerProgramaAsync(
        Guid programaId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<ProgramaResumenDto?>(new ProgramaResumenDto(
            programaId,
            "Programa Demo",
            TipoCobertura.Parcial,
            PermiteAcumulacion: false,
            "Vigente"));
}

public sealed class CiclosLecturaSimuladoAdapter : ICiclosLectura
{
    public static readonly Guid CicloDemoId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    public Task<CicloResumenDto?> ObtenerCicloAsync(
        Guid cicloId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<CicloResumenDto?>(cicloId == CicloDemoId ? new CicloResumenDto(
            cicloId,
            Guid.Parse("33333333-3333-3333-3333-333333333333"),
            "2026-1") : null);
}

internal sealed class CiclosLecturaNoDisponible : ICiclosLectura
{
    public Task<CicloResumenDto?> ObtenerCicloAsync(Guid cicloId, CancellationToken cancellationToken = default) =>
        Task.FromException<CicloResumenDto?>(new HttpRequestException("El lector de ciclos de HU-03 no está disponible."));
}

public sealed class RegistroDeBitacoraEf(IServiceScopeFactory scopes) : IRegistroDeBitacora
{
    public async Task RegistrarBloqueoDobleBeneficioAsync(
        Guid postulanteId,
        string actor,
        Guid programaId,
        Guid cicloId,
        Guid becaCausanteId,
        ReglaDobleBeneficio regla,
        DateTimeOffset ocurridoEn,
        CancellationToken cancellationToken = default)
    {
        var datosJson = JsonSerializer.Serialize(new
        {
            postulanteId,
            programaId,
            cicloId,
            becaCausanteId,
            regla = regla.ToString()
        });

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        db.Bitacora.Add(new BitacoraRegistro
        {
            Id = Guid.NewGuid(),
            Actor = actor,
            Evento = "PostulacionBloqueadaPorDobleBeneficio",
            Entidad = "Postulante",
            EntidadId = postulanteId,
            DatosJson = datosJson,
            OcurridoEn = ocurridoEn
        });

        await db.SaveChangesAsync(cancellationToken);
    }
}
