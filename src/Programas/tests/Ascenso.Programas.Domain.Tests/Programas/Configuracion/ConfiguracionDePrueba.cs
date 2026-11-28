namespace Ascenso.Programas.Domain.Tests.Programas.Configuraciones;

/// <summary>
/// Datos de prueba de la HU-27: piezas válidas de la configuración y un programa listo para configurar.
/// </summary>
internal static class ConfiguracionDePrueba
{
    public static readonly DateTimeOffset Ahora = new(2026, 11, 22, 10, 0, 0, TimeSpan.Zero);
    public static readonly Guid CoordinadorId = Guid.NewGuid();
    public static readonly Guid UniversidadA = Guid.NewGuid();
    public static readonly Guid UniversidadB = Guid.NewGuid();
    public static readonly Guid CarreraIngenieria = Guid.NewGuid();
    public static readonly Guid CarreraDerecho = Guid.NewGuid();

    public static UniversidadElegible Universidad(Guid? id = null, params Guid[] carreras)
        => UniversidadElegible.Crear(id ?? UniversidadA,
            carreras.Length == 0 ? [CarreraIngenieria, CarreraDerecho] : carreras).Valor;

    public static UniversidadElegible UniversidadSinCarreras(Guid? id = null)
        => UniversidadElegible.Crear(id ?? UniversidadA, Array.Empty<Guid>()).Valor;

    /// <summary>CA-27.1: promedio mínimo 15/20 con consecuencia suspensión.</summary>
    public static CondicionDePermanencia PromedioMinimo(decimal minimo = 15m, Consecuencia? consecuencia = Consecuencia.Suspension)
        => CondicionDePermanencia.Crear("Promedio mínimo", TipoDeDato.Numero, minimo, null,
            obligatoria: true, consecuencia, esPromedioMinimo: true).Valor;

    public static CondicionDePermanencia HorasDeServicio(Consecuencia? consecuencia = Consecuencia.LlamadoDeAtencion,
        decimal? minimo = 20m, decimal? maximo = null)
        => CondicionDePermanencia.Crear("Horas de servicio", TipoDeDato.Numero, minimo, maximo,
            obligatoria: true, consecuencia, esPromedioMinimo: false).Valor;

    public static CondicionDePermanencia ReporteFirmado(Consecuencia? consecuencia = Consecuencia.Suspension)
        => CondicionDePermanencia.Crear("Reporte firmado", TipoDeDato.Archivo, null, null,
            obligatoria: true, consecuencia, esPromedioMinimo: false).Valor;

    public static ReglasDeRenovacion Renovacion(decimal? promedio = 14m, int? ventana = 30, bool excepcion = false)
        => ReglasDeRenovacion.Crear(promedio, ventana, excepcion).Valor;

    public static PlazosDelPrograma Plazos(int? respuesta = 10, int? compromiso = 15, int? pausa = 180,
        int? reporte = 20, int? recordatorios = 5)
        => PlazosDelPrograma.Crear(respuesta, compromiso, pausa, reporte, recordatorios).Valor;

    public const string TextoCompromiso = "El becario se compromete a mantener el promedio y entregar sus reportes.";

    public static BorradorDeConfiguracion BorradorCompleto(
        IReadOnlyList<UniversidadElegible>? universidades = null,
        IReadOnlyList<CondicionDePermanencia>? condiciones = null,
        ReglasDeRenovacion? renovacion = null,
        PlazosDelPrograma? plazos = null,
        string? texto = TextoCompromiso)
        => new(
            universidades ?? [Universidad()],
            condiciones ?? [PromedioMinimo()],
            renovacion ?? Renovacion(),
            plazos ?? Plazos(),
            texto);

    public static BorradorDeConfiguracion BorradorVacio()
        => new([], [], null, null, null);

    public static ConfiguracionDelPrograma Configuracion(BorradorDeConfiguracion? borrador = null, bool exigeCompromiso = true)
        => ConfiguracionDelPrograma.Crear(borrador ?? BorradorCompleto(), exigeCompromiso).Valor;

    public static ProgramaDeBeca Programa(bool exigeCompromiso = true)
    {
        var programa = ProgramaDeBeca.Registrar(
            NombrePrograma.Crear("Beca Excelencia").Valor, null, Guid.NewGuid(),
            Cobertura.Total(),
            Cupo.Crear(10).Valor, DuracionEnPeriodos.Crear(4).Valor,
            permiteAcumulacion: false, exigeCompromiso,
            CoordinadorId,
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(50_000m).Valor)],
            Ahora).Valor;
        programa.LimpiarEventos();
        return programa;
    }

    /// <summary>El estado Vigente lo asigna la HU-28; aquí se simula por reflexión, como en las pruebas de la HU-26.</summary>
    public static void ForzarEstado(ProgramaDeBeca programa, EstadoPrograma estado)
        => typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Estado))!.SetValue(programa, estado);
}
