using System.Text.Json;
using Ascenso.Programas.Domain.Programas;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Ascenso.Programas.Infrastructure.Persistence.Conversiones;

/// <summary>
/// HU-27 (tarea 4.2): guarda <see cref="ConfiguracionDelPrograma"/> como documento JSON en una columna del programa
/// y la reconstruye con las fábricas del dominio. Así los Value Objects siguen inmutables y sin constructores para EF
/// (design HU-27, decisión 9 revisada). En PostgreSQL la columna será <c>jsonb</c>.
/// </summary>
internal static class ConfiguracionDelProgramaJson
{
    private static readonly JsonSerializerOptions Opciones = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static readonly ValueConverter<ConfiguracionDelPrograma?, string?> Convertidor = new(
        c => Serializar(c),
        json => Deserializar(json));

    public static readonly ValueComparer<ConfiguracionDelPrograma?> Comparador = new(
        (a, b) => Serializar(a) == Serializar(b),
        c => (Serializar(c) ?? string.Empty).GetHashCode(),
        c => Deserializar(Serializar(c)));

    public static string? Serializar(ConfiguracionDelPrograma? c)
    {
        if (c is null)
            return null;

        var documento = new Documento(
            c.Universidades.Select(u => new UniversidadJson(u.UniversidadId, u.CarreraIds.ToList())).ToList(),
            c.Condiciones.Select(x => new CondicionJson(x.Nombre, x.TipoDeDato, x.Minimo, x.Maximo, x.Obligatoria, x.Consecuencia, x.EsPromedioMinimo)).ToList(),
            c.Renovacion is { } r ? new RenovacionJson(r.PromedioMinimo, r.VentanaDeSolicitudEnDias, r.ExcepcionAConclusionAutomatica) : null,
            c.Plazos is { } p ? new PlazosJson(p.DiasParaResponderOferta, p.DiasParaEntregarCompromiso, p.DuracionMaximaDePausaEnDias,
                p.DiasParaReporteAcademico, p.DiasDeAntelacionDeRecordatorios) : null,
            c.TextoDelCompromiso);

        return JsonSerializer.Serialize(documento, Opciones);
    }

    public static ConfiguracionDelPrograma? Deserializar(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        var d = JsonSerializer.Deserialize<Documento>(json, Opciones)
                ?? throw new InvalidOperationException("La configuración guardada del programa está vacía o es inválida.");

        var borrador = new BorradorDeConfiguracion(
            d.Universidades.Select(u => Valor(UniversidadElegible.Crear(u.UniversidadId, u.CarreraIds))).ToList(),
            d.Condiciones.Select(x => Valor(CondicionDePermanencia.Crear(
                x.Nombre, x.TipoDeDato, x.Minimo, x.Maximo, x.Obligatoria, x.Consecuencia, x.EsPromedioMinimo))).ToList(),
            d.Renovacion is { } r ? Valor(ReglasDeRenovacion.Crear(r.PromedioMinimo, r.VentanaDeSolicitudEnDias, r.ExcepcionAConclusionAutomatica)) : null,
            d.Plazos is { } p ? Valor(PlazosDelPrograma.Crear(p.DiasParaResponderOferta, p.DiasParaEntregarCompromiso,
                p.DuracionMaximaDePausaEnDias, p.DiasParaReporteAcademico, p.DiasDeAntelacionDeRecordatorios)) : null,
            d.TextoDelCompromiso);

        // exigeCompromiso: true conserva tal cual lo guardado (ya se normalizó al crear la configuración).
        return Valor(ConfiguracionDelPrograma.Crear(borrador, exigeCompromiso: true));
    }

    private static T Valor<T>(Ascenso.Programas.Domain.Shared.Result<T> resultado)
        => resultado.EsExito
            ? resultado.Valor
            : throw new InvalidOperationException($"La configuración guardada del programa no es válida: {resultado.Error}");

    private sealed record Documento(
        List<UniversidadJson> Universidades,
        List<CondicionJson> Condiciones,
        RenovacionJson? Renovacion,
        PlazosJson? Plazos,
        string? TextoDelCompromiso);

    private sealed record UniversidadJson(Guid UniversidadId, List<Guid> CarreraIds);

    private sealed record CondicionJson(string Nombre, TipoDeDato TipoDeDato, decimal? Minimo, decimal? Maximo,
        bool Obligatoria, Consecuencia? Consecuencia, bool EsPromedioMinimo);

    private sealed record RenovacionJson(decimal? PromedioMinimo, int? VentanaDeSolicitudEnDias, bool ExcepcionAConclusionAutomatica);

    private sealed record PlazosJson(int? DiasParaResponderOferta, int? DiasParaEntregarCompromiso, int? DuracionMaximaDePausaEnDias,
        int? DiasParaReporteAcademico, int? DiasDeAntelacionDeRecordatorios);
}
