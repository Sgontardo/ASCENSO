using System.Globalization;
using System.Text;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Application.Postulantes.Consultas;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

public sealed class BusquedaDePostulantes(
    PostulacionesDbContext db,
    INombreDeCuentaPort nombres,
    IProgramasParaCiclos? programas = null) : IBusquedaDePostulantes
{
    private const int MaximoResultados = 20;
    private const int MaximoCandidatos = 2000;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<PostulanteParaConflictoDto>> BuscarAsync(
        string termino,
        Guid? programaId,
        IReadOnlyCollection<Guid>? programasPermitidos,
        CancellationToken ct = default)
    {
        var filtro = programasPermitidos?
            .Where(p => p != Guid.Empty)
            .Distinct()
            .ToArray();
        if (programaId is Guid solicitado)
            filtro = new[] { solicitado };
        if (programaId is null && programasPermitidos is not null && (filtro is null || filtro.Length == 0))
            return Array.Empty<PostulanteParaConflictoDto>();

        var filas = await LeerCandidatosAsync(filtro, ct);
        var porPersona = filas
            .GroupBy(f => f.PersonaId)
            .Select(g => g.First())
            .ToList();

        var terminoNombre = NormalizarNombre(termino);
        var terminoIdentificacion = NormalizarIdentificacion(termino);
        var cacheNombres = new Dictionary<Guid, string?>();
        var coincidencias = new List<CandidatoConNombre>();

        foreach (var candidato in porPersona)
        {
            var identificacion = $"{candidato.TipoIdentificacion}-{candidato.NumeroIdentificacion}";
            var coincideIdentificacion = terminoIdentificacion.Length >= 2 &&
                (NormalizarIdentificacion(identificacion).Contains(terminoIdentificacion, StringComparison.OrdinalIgnoreCase) ||
                 NormalizarIdentificacion(candidato.NumeroIdentificacion).Contains(terminoIdentificacion, StringComparison.OrdinalIgnoreCase));

            string? nombre;
            if (coincideIdentificacion)
            {
                nombre = await ResolverNombreAsync(candidato.CuentaId, cacheNombres, ct);
            }
            else
            {
                nombre = await ResolverNombreAsync(candidato.CuentaId, cacheNombres, ct);
                if (string.IsNullOrWhiteSpace(nombre) ||
                    !NormalizarNombre(nombre).Contains(terminoNombre, StringComparison.OrdinalIgnoreCase))
                    continue;
            }

            coincidencias.Add(new CandidatoConNombre(candidato, nombre ?? string.Empty, identificacion));
            if (coincidencias.Count >= MaximoResultados)
                break;
        }

        if (coincidencias.Count == 0)
            return Array.Empty<PostulanteParaConflictoDto>();

        var nombresDePrograma = await ResolverNombresDeProgramaAsync(coincidencias, ct);
        return coincidencias
            .Select(c => new PostulanteParaConflictoDto(
                c.Candidato.PersonaId,
                c.Candidato.PostulacionId,
                c.Nombre,
                c.Identificacion,
                c.Candidato.ProgramaId,
                c.Candidato.ProgramaId is Guid programa
                    ? nombresDePrograma.GetValueOrDefault(programa)
                    : null))
            .ToArray();
    }

    private async Task<List<Candidato>> LeerCandidatosAsync(Guid[]? filtro, CancellationToken ct)
    {
        if (filtro is { Length: > 0 })
        {
            var consulta = from postulacion in db.Postulaciones.AsNoTracking()
                           join perfil in db.Postulantes.AsNoTracking() on postulacion.PostulanteId equals perfil.Id
                           where filtro.Contains(postulacion.ProgramaId)
                           orderby perfil.Id, postulacion.Id
                           select new Candidato(
                               perfil.Id, perfil.CuentaId, perfil.TipoIdentificacion, perfil.NumeroIdentificacion,
                               postulacion.Id, postulacion.ProgramaId, postulacion.CicloId);
            return await consulta.Take(MaximoCandidatos).ToListAsync(ct);
        }

        var todos = from perfil in db.Postulantes.AsNoTracking()
                    join postulacion in db.Postulaciones.AsNoTracking()
                        on perfil.Id equals postulacion.PostulanteId into postulaciones
                    from postulacion in postulaciones.DefaultIfEmpty()
                    orderby perfil.Id
                    select new Candidato(
                        perfil.Id, perfil.CuentaId, perfil.TipoIdentificacion, perfil.NumeroIdentificacion,
                        postulacion == null ? (Guid?)null : postulacion.Id,
                        postulacion == null ? (Guid?)null : postulacion.ProgramaId,
                        postulacion == null ? (Guid?)null : postulacion.CicloId);
        return await todos.Take(MaximoCandidatos).ToListAsync(ct);
    }

    private async Task<string?> ResolverNombreAsync(
        string cuentaId, Dictionary<Guid, string?> cache, CancellationToken ct)
    {
        if (!Guid.TryParse(cuentaId, out var id) || id == Guid.Empty)
            return null;
        if (cache.TryGetValue(id, out var cacheado))
            return cacheado;

        try
        {
            var resultado = await nombres.Obtener(id, ct);
            var nombre = resultado is { EsExitoso: true } && resultado.Valor is not null
                ? resultado.Valor.Nombre
                : null;
            cache[id] = nombre;
            return nombre;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is not OperationCanceledException)
        {
            cache[id] = null;
            return null;
        }
    }

    private async Task<Dictionary<Guid, string?>> ResolverNombresDeProgramaAsync(
        IReadOnlyList<CandidatoConNombre> coincidencias, CancellationToken ct)
    {
        var resultado = new Dictionary<Guid, string?>();
        var ciclos = coincidencias
            .Where(c => c.Candidato.CicloId.HasValue)
            .Select(c => (Candidato: c.Candidato, CicloId: c.Candidato.CicloId!.Value))
            .GroupBy(x => x.CicloId)
            .ToDictionary(g => g.Key, g => g.First().Candidato);
        if (ciclos.Count > 0)
        {
            var ids = ciclos.Keys.ToArray();
            var elegibilidades = await db.Ciclos.AsNoTracking()
                .Where(c => ids.Contains(c.Id))
                .Select(c => new { c.Id, c.Elegibilidad })
                .ToListAsync(ct);
            foreach (var ciclo in elegibilidades)
            {
                var nombre = LeerNombrePrograma(ciclo.Elegibilidad);
                if (!string.IsNullOrWhiteSpace(nombre) && ciclos[ciclo.Id].ProgramaId is Guid programaId)
                    resultado[programaId] = nombre;
            }
        }

        foreach (var programaId in coincidencias
                     .Where(c => c.Candidato.ProgramaId.HasValue && !resultado.ContainsKey(c.Candidato.ProgramaId.Value))
                     .Select(c => c.Candidato.ProgramaId!.Value)
                     .Distinct()
                     .ToArray())
        {
            if (programas is null) continue;
            try
            {
                var programa = await programas.ObtenerAsync(programaId, ct);
                if (programa is not null && !string.IsNullOrWhiteSpace(programa.Elegibilidad?.NombrePrograma))
                    resultado[programaId] = programa.Elegibilidad.NombrePrograma;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested && ex is not OperationCanceledException)
            {
                // Nombre del programa es best-effort: la búsqueda sigue funcionando sin él.
            }
        }

        return resultado;
    }

    private static string? LeerNombrePrograma(string elegibilidadJson)
    {
        if (string.IsNullOrWhiteSpace(elegibilidadJson))
            return null;
        try
        {
            using var documento = JsonDocument.Parse(elegibilidadJson);
            if (documento.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var propiedad in documento.RootElement.EnumerateObject())
                    if (string.Equals(propiedad.Name, "nombrePrograma", StringComparison.OrdinalIgnoreCase)
                        && propiedad.Value.ValueKind == JsonValueKind.String)
                        return propiedad.Value.GetString();
            }
            var elegibilidad = JsonSerializer.Deserialize<ElegibilidadHeredada>(elegibilidadJson, Json);
            return elegibilidad?.NombrePrograma;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string NormalizarNombre(string valor)
    {
        var formaD = valor.Normalize(NormalizationForm.FormD);
        var constructor = new StringBuilder(formaD.Length);
        foreach (var caracter in formaD)
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) != UnicodeCategory.NonSpacingMark)
                constructor.Append(caracter);
        return constructor.ToString().Trim().ToLowerInvariant();
    }

    private static string NormalizarIdentificacion(string valor) =>
        new string(valor.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

    private sealed record Candidato(
        Guid PersonaId,
        string CuentaId,
        string TipoIdentificacion,
        string NumeroIdentificacion,
        Guid? PostulacionId,
        Guid? ProgramaId,
        Guid? CicloId);

    private sealed record CandidatoConNombre(Candidato Candidato, string Nombre, string Identificacion);
}
