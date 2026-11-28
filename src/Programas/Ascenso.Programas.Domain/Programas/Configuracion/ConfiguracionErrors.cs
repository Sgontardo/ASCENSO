using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas;

/// <summary>
/// Errores tipados de la configuración del programa (HU-27).
/// Los códigos <c>Codigo*</c> identifican los faltantes de completitud (configuracion-completitud.spec.md §1).
/// </summary>
public static class ConfiguracionErrors
{
    // ── Códigos de faltantes de completitud (al enviar a aprobación) ─────────
    public const string CodigoSinUniversidades = "Configuracion.SinUniversidades";
    public const string CodigoUniversidadSinCarreras = "Configuracion.UniversidadSinCarreras";
    public const string CodigoSinCondiciones = "Configuracion.SinCondiciones";
    public const string CodigoCondicionBaseRequerida = "Configuracion.CondicionBaseRequerida";
    public const string CodigoCondicionSinConsecuencia = "Configuracion.CondicionSinConsecuencia";
    public const string CodigoCondicionNumericaSinLimite = "Configuracion.CondicionNumericaSinLimite";
    public const string CodigoRenovacionIncompleta = "Configuracion.RenovacionIncompleta";
    public const string CodigoPlazoInvalido = "Configuracion.PlazoInvalido";
    public const string CodigoCompromisoIncompleto = "Configuracion.CompromisoIncompleto";
    public const string CodigoIncompleta = "Configuracion.Incompleta";
    public const string CodigoConvenioNoVigente = "Configuracion.ConvenioNoVigente";
    public const string CodigoCarreraFueraDelConvenio = "Configuracion.CarreraFueraDelConvenio";

    // ── Estado del programa (FA-6) ────────────────────────────────────────────
    public static readonly Error ProgramaNoEditable = new("Configuracion.ProgramaNoEditable",
        "La configuración solo puede guardarse o enviarse con el programa En configuración.");

    public static readonly Error ProgramaVigente = new("Configuracion.ProgramaVigente",
        "El programa está Vigente: el cambio requiere una nueva configuración aprobada que aplique desde el siguiente ciclo.");

    // ── Formato (al guardar) ──────────────────────────────────────────────────
    public static readonly Error NombreDeCondicionInvalido = new("Configuracion.NombreDeCondicionInvalido",
        "El nombre de la condición de permanencia debe tener entre 3 y 100 caracteres.");

    public static readonly Error LimitesSoloParaNumeros = new("Configuracion.LimitesSoloParaNumeros",
        "Solo las condiciones de tipo número pueden tener valor mínimo o máximo.");

    public static readonly Error LimitesInconsistentes = new("Configuracion.LimitesInconsistentes",
        "El valor mínimo de la condición no puede ser mayor que el máximo.");

    public static readonly Error CondicionBaseInvalida = new("Configuracion.CondicionBaseInvalida",
        "La condición base de promedio mínimo debe ser numérica y su mínimo debe estar entre 0 y 20.");

    public static readonly Error CondicionRepetida = new("Configuracion.CondicionRepetida",
        "Ya existe una condición de permanencia con ese nombre en el programa.");

    public static readonly Error UniversidadInvalida = new("Configuracion.UniversidadInvalida",
        "La universidad indicada no es válida.");

    public static readonly Error UniversidadRepetida = new("Configuracion.UniversidadRepetida",
        "La universidad ya está asociada al programa.");

    public static readonly Error CarreraRepetida = new("Configuracion.CarreraRepetida",
        "La carrera está repetida en la universidad.");

    public static readonly Error RenovacionInvalida = new("Configuracion.RenovacionInvalida",
        "El promedio mínimo para renovar debe estar entre 0 y 20 (mayor que 0) y la ventana de solicitud no puede ser negativa.");

    public static readonly Error TextoDelCompromisoDemasiadoLargo = new("Configuracion.TextoDelCompromisoDemasiadoLargo",
        "El texto de las obligaciones del compromiso no puede superar 10.000 caracteres.");

    public static Error PlazoInvalido(string plazo) => new(CodigoPlazoInvalido,
        $"El plazo '{plazo}' no puede ser negativo.");

    // ── Elegibilidad (la verifica Aplicación con el catálogo de universidades, CA-27.2 y CA-27.3) ──
    public static Error ConvenioNoVigente(Guid universidadId) => new(CodigoConvenioNoVigente,
        $"La universidad {universidadId} no tiene convenio Vigente.");

    public static Error CarreraFueraDelConvenio(Guid universidadId, Guid carreraId) => new(CodigoCarreraFueraDelConvenio,
        $"La carrera {carreraId} no pertenece al convenio de la universidad {universidadId}.");

    // ── Completitud (INV-PRG-08) ──────────────────────────────────────────────
    public static Error Incompleta(ResultadoDeCompletitud resultado) => new(CodigoIncompleta,
        "La configuración está incompleta: " +
        string.Join("; ", resultado.Faltantes.Select(f => $"{f.Codigo} ({f.Elemento})")),
        resultado.Faltantes.Select(f => new DetalleDeError(f.Codigo, f.Elemento)).ToList());
}
