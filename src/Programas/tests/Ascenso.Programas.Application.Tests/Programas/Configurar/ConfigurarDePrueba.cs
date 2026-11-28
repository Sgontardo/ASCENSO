using Ascenso.Programas.Application.Programas.Configurar;

namespace Ascenso.Programas.Application.Tests.Programas.Configurar;

/// <summary>Datos de prueba de la HU-27 para la capa de aplicación.</summary>
internal static class ConfigurarDePrueba
{
    public static readonly DateTimeOffset Ahora = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);
    public static readonly Guid CoordinadorId = Guid.NewGuid();
    public static readonly Guid UniversidadVigente = Guid.NewGuid();
    public static readonly Guid UniversidadVencida = Guid.NewGuid();
    public static readonly Guid Ingenieria = Guid.NewGuid();
    public static readonly Guid Derecho = Guid.NewGuid();
    public static readonly Guid CarreraAjena = Guid.NewGuid();

    /// <summary>Catálogo: solo la universidad Vigente, con Ingeniería y Derecho en su convenio (CA-27.2, CA-27.3).</summary>
    public static IReadOnlyList<UniversidadConConvenioVigente> Catalogo() =>
    [
        new(UniversidadVigente, "Universidad Aliada", [new(Ingenieria, "Ingeniería"), new(Derecho, "Derecho")])
    ];

    public static CondicionDePermanenciaDto PromedioMinimo(Consecuencia? consecuencia = Consecuencia.Suspension)
        => new("Promedio mínimo", TipoDeDato.Numero, 15m, null, true, consecuencia, true);

    public static PlazosDelProgramaDto Plazos(int? respuesta = 10, int? compromiso = 15)
        => new(respuesta, compromiso, 180, 20, 5);

    /// <summary>CA-27.1: una universidad con dos carreras, promedio 15/20 con suspensión, renovación y plazos.</summary>
    public static GuardarConfiguracionDelProgramaCommand GuardarCompleto(
        Guid programaId,
        IReadOnlyList<UniversidadElegibleDto>? universidades = null,
        IReadOnlyList<CondicionDePermanenciaDto>? condiciones = null,
        PlazosDelProgramaDto? plazos = null,
        string? texto = "Obligaciones del becario.")
        => new(
            programaId,
            universidades ?? [new UniversidadElegibleDto(UniversidadVigente, [Ingenieria, Derecho])],
            condiciones ?? [PromedioMinimo()],
            new ReglasDeRenovacionDto(14m, 30, false),
            plazos ?? Plazos(),
            texto);

    public static ProgramaDeBeca Programa(bool exigeCompromiso = true)
    {
        var programa = ProgramaDeBeca.Registrar(
            NombrePrograma.Crear("Beca Excelencia").Valor, null, Guid.NewGuid(), Cobertura.Total(),
            Cupo.Crear(10).Valor, DuracionEnPeriodos.Crear(4).Valor, false, exigeCompromiso,
            CoordinadorId, [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(50_000m).Valor)], Ahora).Valor;
        programa.LimpiarEventos();
        return programa;
    }

    public static IUsuarioActual Coordinador()
    {
        var actual = Substitute.For<IUsuarioActual>();
        actual.UsuarioId.Returns(CoordinadorId);
        actual.Rol.Returns("Coordinador");
        actual.Tiene2FA.Returns(true);
        return actual;
    }

    public static IReloj Reloj()
    {
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);
        return reloj;
    }
}
