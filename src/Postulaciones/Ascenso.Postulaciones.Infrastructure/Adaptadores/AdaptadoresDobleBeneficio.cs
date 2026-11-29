using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.DobleBeneficio;
using Ascenso.Postulaciones.Domain.Postulantes;
using Ascenso.Postulaciones.Infrastructure.Persistencia;

namespace Ascenso.Postulaciones.Infrastructure.Adaptadores;

public sealed class HistorialDeBecasHttpAdapter(HttpClient httpClient) : IHistorialDeBecas
{
    public async Task<IReadOnlyList<BecaExistente>> BecasPorIdentificacionAsync(
        Identificacion identificacion,
        CancellationToken cancellationToken = default)
    {
        var resultado = await httpClient.GetFromJsonAsync<List<BecaExistente>>(
            $"api/becas?tipo={identificacion.Tipo}&numero={identificacion.NumeroNormalizado}",
            cancellationToken);
        return resultado ?? new List<BecaExistente>();
    }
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
        var response = await httpClient.GetAsync($"api/programas/{programaId}", cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ProgramaResumenDto>(cancellationToken);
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
            "Activo"));
}

public sealed class CiclosLecturaSimuladoAdapter : ICiclosLectura
{
    public Task<CicloResumenDto?> ObtenerCicloAsync(
        Guid cicloId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<CicloResumenDto?>(new CicloResumenDto(
            cicloId,
            Guid.Parse("33333333-3333-3333-3333-333333333333"),
            "2026-1"));
}

public sealed class RegistroDeBitacoraEf(PostulacionesDbContext db) : IRegistroDeBitacora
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
