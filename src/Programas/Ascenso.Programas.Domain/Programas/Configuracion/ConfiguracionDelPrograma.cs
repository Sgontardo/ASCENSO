using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas;

/// <summary>
/// Lo que el Coordinador envía al guardar, ya convertido a Value Objects pero sin verificar completitud.
/// </summary>
public sealed record BorradorDeConfiguracion(
    IReadOnlyList<UniversidadElegible> Universidades,
    IReadOnlyList<CondicionDePermanencia> Condiciones,
    ReglasDeRenovacion? Renovacion,
    PlazosDelPrograma? Plazos,
    string? TextoDelCompromiso);

/// <summary>
/// Entidad hija de <see cref="ProgramaDeBeca"/>: elegibilidad, permanencia, renovación, plazos y texto
/// del compromiso (HU-27). Se crea con <see cref="Crear"/>, que valida solo el formato; la completitud se
/// exige al enviar a aprobación (<see cref="VerificadorDeCompletitud"/>). Inmutable: cada guardado la reemplaza.
/// </summary>
public sealed class ConfiguracionDelPrograma
{
    public const int LargoMaximoDelTextoDelCompromiso = 10_000;

    public const string ApartadoUniversidades = "Universidades";
    public const string ApartadoCondiciones = "Condiciones";
    public const string ApartadoRenovacion = "Renovacion";
    public const string ApartadoPlazos = "Plazos";
    public const string ApartadoTextoDelCompromiso = "TextoDelCompromiso";

    public IReadOnlyList<UniversidadElegible> Universidades { get; }
    public IReadOnlyList<CondicionDePermanencia> Condiciones { get; }
    public ReglasDeRenovacion? Renovacion { get; }
    public PlazosDelPrograma? Plazos { get; }
    public string? TextoDelCompromiso { get; }

    private ConfiguracionDelPrograma(
        IReadOnlyList<UniversidadElegible> universidades,
        IReadOnlyList<CondicionDePermanencia> condiciones,
        ReglasDeRenovacion? renovacion,
        PlazosDelPrograma? plazos,
        string? textoDelCompromiso)
    {
        Universidades = universidades;
        Condiciones = condiciones;
        Renovacion = renovacion;
        Plazos = plazos;
        TextoDelCompromiso = textoDelCompromiso;
    }

    /// <summary>Configuración sin datos: la que se verifica cuando el programa nunca guardó una.</summary>
    internal static ConfiguracionDelPrograma Vacia()
        => new(Array.Empty<UniversidadElegible>(), Array.Empty<CondicionDePermanencia>(), null, null, null);

    public static Result<ConfiguracionDelPrograma> Crear(BorradorDeConfiguracion borrador, bool exigeCompromiso)
    {
        ArgumentNullException.ThrowIfNull(borrador);

        var universidades = borrador.Universidades.ToList();
        if (universidades.Select(u => u.UniversidadId).Distinct().Count() != universidades.Count)
            return Result.Failure<ConfiguracionDelPrograma>(ConfiguracionErrors.UniversidadRepetida);

        var condiciones = borrador.Condiciones.ToList();
        for (var i = 0; i < condiciones.Count; i++)
            for (var j = i + 1; j < condiciones.Count; j++)
                if (condiciones[i].MismoNombreQue(condiciones[j]))
                    return Result.Failure<ConfiguracionDelPrograma>(ConfiguracionErrors.CondicionRepetida);

        var texto = string.IsNullOrWhiteSpace(borrador.TextoDelCompromiso) ? null : borrador.TextoDelCompromiso.Trim();
        if (texto is { Length: > LargoMaximoDelTextoDelCompromiso })
            return Result.Failure<ConfiguracionDelPrograma>(ConfiguracionErrors.TextoDelCompromisoDemasiadoLargo);

        // CA-27.5 / FA-5: sin compromiso exigido no se guardan días ni texto del compromiso.
        var plazos = borrador.Plazos;
        if (!exigeCompromiso)
        {
            plazos = plazos?.SinCompromiso();
            texto = null;
        }

        return Result.Success(new ConfiguracionDelPrograma(
            universidades.AsReadOnly(), condiciones.AsReadOnly(), borrador.Renovacion, plazos, texto));
    }

    /// <summary>
    /// Apartados que difieren de la configuración anterior: resumen para la bitácora del guardado
    /// (configuracion-completitud.spec.md §4).
    /// </summary>
    public IReadOnlyList<string> ApartadosDistintosDe(ConfiguracionDelPrograma? anterior)
    {
        anterior ??= Vacia();
        var apartados = new List<string>();

        if (!Universidades.SequenceEqual(anterior.Universidades)) apartados.Add(ApartadoUniversidades);
        if (!Condiciones.SequenceEqual(anterior.Condiciones)) apartados.Add(ApartadoCondiciones);
        if (!Equals(Renovacion, anterior.Renovacion)) apartados.Add(ApartadoRenovacion);
        if (!Equals(Plazos, anterior.Plazos)) apartados.Add(ApartadoPlazos);
        if (!string.Equals(TextoDelCompromiso, anterior.TextoDelCompromiso, StringComparison.Ordinal))
            apartados.Add(ApartadoTextoDelCompromiso);

        return apartados.AsReadOnly();
    }
}
