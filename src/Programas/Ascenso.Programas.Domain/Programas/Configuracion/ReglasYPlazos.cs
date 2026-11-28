using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas;

/// <summary>
/// Value Object: reglas de renovación del programa (HU-27 paso 5, RF-26).
/// Admite valores vacíos al guardar; <see cref="EstaCompleta"/> lo exige el envío a aprobación.
/// </summary>
public sealed record ReglasDeRenovacion
{
    public decimal? PromedioMinimo { get; }
    public int? VentanaDeSolicitudEnDias { get; }
    public bool ExcepcionAConclusionAutomatica { get; }

    private ReglasDeRenovacion(decimal? promedio, int? ventana, bool excepcion)
    {
        PromedioMinimo = promedio;
        VentanaDeSolicitudEnDias = ventana;
        ExcepcionAConclusionAutomatica = excepcion;
    }

    public static Result<ReglasDeRenovacion> Crear(decimal? promedioMinimo, int? ventanaDeSolicitudEnDias, bool excepcionAConclusionAutomatica)
    {
        if (promedioMinimo is <= 0m or > CondicionDePermanencia.EscalaMaxima)
            return Result.Failure<ReglasDeRenovacion>(ConfiguracionErrors.RenovacionInvalida);
        if (ventanaDeSolicitudEnDias is < 0)
            return Result.Failure<ReglasDeRenovacion>(ConfiguracionErrors.RenovacionInvalida);

        return Result.Success(new ReglasDeRenovacion(promedioMinimo, ventanaDeSolicitudEnDias, excepcionAConclusionAutomatica));
    }

    public bool EstaCompleta => PromedioMinimo is > 0m && VentanaDeSolicitudEnDias is > 0;
}

/// <summary>
/// Value Object: plazos y parámetros del programa (HU-27 paso 6, RF-27, RF-30).
/// Admite ceros y vacíos al guardar; el envío exige cada plazo aplicable mayor que cero (FA-4).
/// </summary>
public sealed record PlazosDelPrograma
{
    public int? DiasParaResponderOferta { get; }
    public int? DiasParaEntregarCompromiso { get; init; }
    public int? DuracionMaximaDePausaEnDias { get; }
    public int? DiasParaReporteAcademico { get; }
    public int? DiasDeAntelacionDeRecordatorios { get; }

    private PlazosDelPrograma(int? respuesta, int? compromiso, int? pausa, int? reporte, int? recordatorios)
    {
        DiasParaResponderOferta = respuesta;
        DiasParaEntregarCompromiso = compromiso;
        DuracionMaximaDePausaEnDias = pausa;
        DiasParaReporteAcademico = reporte;
        DiasDeAntelacionDeRecordatorios = recordatorios;
    }

    public static Result<PlazosDelPrograma> Crear(
        int? diasParaResponderOferta,
        int? diasParaEntregarCompromiso,
        int? duracionMaximaDePausaEnDias,
        int? diasParaReporteAcademico,
        int? diasDeAntelacionDeRecordatorios)
    {
        var campos = new (string Nombre, int? Valor)[]
        {
            (nameof(DiasParaResponderOferta), diasParaResponderOferta),
            (nameof(DiasParaEntregarCompromiso), diasParaEntregarCompromiso),
            (nameof(DuracionMaximaDePausaEnDias), duracionMaximaDePausaEnDias),
            (nameof(DiasParaReporteAcademico), diasParaReporteAcademico),
            (nameof(DiasDeAntelacionDeRecordatorios), diasDeAntelacionDeRecordatorios)
        };

        var negativo = campos.FirstOrDefault(c => c.Valor is < 0);
        if (negativo.Nombre is not null)
            return Result.Failure<PlazosDelPrograma>(ConfiguracionErrors.PlazoInvalido(negativo.Nombre));

        return Result.Success(new PlazosDelPrograma(
            diasParaResponderOferta, diasParaEntregarCompromiso, duracionMaximaDePausaEnDias,
            diasParaReporteAcademico, diasDeAntelacionDeRecordatorios));
    }

    /// <summary>CA-27.5: si el programa no exige compromiso, los días de entrega no se guardan.</summary>
    public PlazosDelPrograma SinCompromiso() => this with { DiasParaEntregarCompromiso = null };

    /// <summary>Plazos que aplican siempre, sin importar el compromiso.</summary>
    internal IEnumerable<(string Nombre, int? Valor)> PlazosGenerales()
    {
        yield return (nameof(DiasParaResponderOferta), DiasParaResponderOferta);
        yield return (nameof(DuracionMaximaDePausaEnDias), DuracionMaximaDePausaEnDias);
        yield return (nameof(DiasParaReporteAcademico), DiasParaReporteAcademico);
        yield return (nameof(DiasDeAntelacionDeRecordatorios), DiasDeAntelacionDeRecordatorios);
    }
}
