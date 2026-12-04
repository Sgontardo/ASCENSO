namespace Ascenso.Programas.Domain.Programas;

/// <summary>Un elemento que falta o es inválido al enviar a aprobación: código estable + elemento señalado.</summary>
public sealed record Faltante(string Codigo, string Elemento);

/// <summary>Value Object: todos los faltantes de la configuración. Vacío = completa (HU-27 paso 8).</summary>
public sealed class ResultadoDeCompletitud
{
    public IReadOnlyList<Faltante> Faltantes { get; }
    public bool EstaCompleta => Faltantes.Count == 0;

    public ResultadoDeCompletitud(IEnumerable<Faltante> faltantes) => Faltantes = faltantes.ToList().AsReadOnly();
}

/// <summary>Regla de completitud (Specification). Una regla nueva es una clase nueva (abierto/cerrado).</summary>
public interface IReglaDeCompletitud
{
    IEnumerable<Faltante> Evaluar(ConfiguracionDelPrograma configuracion, bool exigeCompromiso);
}

/// <summary>
/// Servicio de dominio: compone las reglas y devuelve <b>todos</b> los faltantes juntos
/// (configuracion-completitud.spec.md §1). Sin repositorios ni infraestructura.
/// </summary>
public sealed class VerificadorDeCompletitud
{
    private readonly IReadOnlyList<IReglaDeCompletitud> _reglas;

    public VerificadorDeCompletitud(IEnumerable<IReglaDeCompletitud> reglas) => _reglas = reglas.ToList();

    public static VerificadorDeCompletitud PorDefecto() => new(
    [
        new TieneUniversidadesConCarreras(),
        new TieneCondiciones(),
        new TieneUnaCondicionBase(),
        new CondicionesValidas(),
        new RenovacionCompleta(),
        new PlazosValidos(),
        new CompromisoCoherente()
    ]);

    public ResultadoDeCompletitud Verificar(ConfiguracionDelPrograma? configuracion, bool exigeCompromiso)
    {
        var aVerificar = configuracion ?? ConfiguracionDelPrograma.Vacia();
        return new ResultadoDeCompletitud(_reglas.SelectMany(r => r.Evaluar(aVerificar, exigeCompromiso)));
    }
}

/// <summary>FA-2: al menos una universidad y cada una con al menos una carrera.</summary>
public sealed class TieneUniversidadesConCarreras : IReglaDeCompletitud
{
    public IEnumerable<Faltante> Evaluar(ConfiguracionDelPrograma c, bool exigeCompromiso)
    {
        if (c.Universidades.Count == 0)
        {
            yield return new Faltante(ConfiguracionErrors.CodigoSinUniversidades, ConfiguracionDelPrograma.ApartadoUniversidades);
            yield break;
        }

        foreach (var u in c.Universidades.Where(u => !u.TieneCarreras))
            yield return new Faltante(ConfiguracionErrors.CodigoUniversidadSinCarreras, u.UniversidadId.ToString());
    }
}

/// <summary>Al menos una condición de permanencia.</summary>
public sealed class TieneCondiciones : IReglaDeCompletitud
{
    public IEnumerable<Faltante> Evaluar(ConfiguracionDelPrograma c, bool exigeCompromiso)
    {
        if (c.Condiciones.Count == 0)
            yield return new Faltante(ConfiguracionErrors.CodigoSinCondiciones, ConfiguracionDelPrograma.ApartadoCondiciones);
    }
}

/// <summary>Exactamente una condición base (promedio mínimo) y con valor mínimo.</summary>
public sealed class TieneUnaCondicionBase : IReglaDeCompletitud
{
    public IEnumerable<Faltante> Evaluar(ConfiguracionDelPrograma c, bool exigeCompromiso)
    {
        var bases = c.Condiciones.Where(x => x.EsPromedioMinimo).ToList();
        if (bases.Count != 1 || bases[0].Minimo is null)
            yield return new Faltante(ConfiguracionErrors.CodigoCondicionBaseRequerida, "PromedioMinimo");
    }
}

/// <summary>CA-27.4 y FA-3: toda condición con consecuencia; las numéricas con al menos un límite.</summary>
public sealed class CondicionesValidas : IReglaDeCompletitud
{
    public IEnumerable<Faltante> Evaluar(ConfiguracionDelPrograma c, bool exigeCompromiso)
    {
        foreach (var condicion in c.Condiciones)
        {
            if (!condicion.TieneConsecuencia)
                yield return new Faltante(ConfiguracionErrors.CodigoCondicionSinConsecuencia, condicion.Nombre);

            // La base sin mínimo ya la señala TieneUnaCondicionBase.
            if (condicion.TipoDeDato == TipoDeDato.Numero && !condicion.TieneLimite && !condicion.EsPromedioMinimo)
                yield return new Faltante(ConfiguracionErrors.CodigoCondicionNumericaSinLimite, condicion.Nombre);
        }
    }
}

/// <summary>FA-4: promedio mínimo para renovar y ventana de solicitud definidos.</summary>
public sealed class RenovacionCompleta : IReglaDeCompletitud
{
    public IEnumerable<Faltante> Evaluar(ConfiguracionDelPrograma c, bool exigeCompromiso)
    {
        if (c.Renovacion is not { EstaCompleta: true })
            yield return new Faltante(ConfiguracionErrors.CodigoRenovacionIncompleta, ConfiguracionDelPrograma.ApartadoRenovacion);
    }
}

/// <summary>FA-4: cada plazo aplicable mayor que cero; se señala cada uno.</summary>
public sealed class PlazosValidos : IReglaDeCompletitud
{
    private static readonly string[] Generales =
    [
        nameof(PlazosDelPrograma.DiasParaResponderOferta),
        nameof(PlazosDelPrograma.DuracionMaximaDePausaEnDias),
        nameof(PlazosDelPrograma.DiasParaReporteAcademico),
        nameof(PlazosDelPrograma.DiasDeAntelacionDeRecordatorios)
    ];

    public IEnumerable<Faltante> Evaluar(ConfiguracionDelPrograma c, bool exigeCompromiso)
    {
        if (c.Plazos is null)
            return Generales.Select(n => new Faltante(ConfiguracionErrors.CodigoPlazoInvalido, n));

        return c.Plazos.PlazosGenerales()
            .Where(p => p.Valor is not > 0)
            .Select(p => new Faltante(ConfiguracionErrors.CodigoPlazoInvalido, p.Nombre));
    }
}

/// <summary>CA-27.5: solo si el programa exige compromiso, días de entrega mayores que cero y texto.</summary>
public sealed class CompromisoCoherente : IReglaDeCompletitud
{
    public IEnumerable<Faltante> Evaluar(ConfiguracionDelPrograma c, bool exigeCompromiso)
    {
        if (!exigeCompromiso)
            yield break;

        if (c.Plazos?.DiasParaEntregarCompromiso is not > 0)
            yield return new Faltante(ConfiguracionErrors.CodigoCompromisoIncompleto, nameof(PlazosDelPrograma.DiasParaEntregarCompromiso));

        if (string.IsNullOrWhiteSpace(c.TextoDelCompromiso))
            yield return new Faltante(ConfiguracionErrors.CodigoCompromisoIncompleto, ConfiguracionDelPrograma.ApartadoTextoDelCompromiso);
    }
}
