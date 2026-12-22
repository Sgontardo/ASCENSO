using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Domain.Bitacora;
using Ascenso.Reporteria.Domain.Comun;

namespace Ascenso.Reporteria.Application.Bitacora;

/// <summary>Cadena de la bitácora consolidada: solo agrega y consulta; no existe edición ni borrado (I-B1).</summary>
public interface ICadenaDeBitacora
{
    Task<bool> ExisteAsync(Guid claveDeIdempotencia, CancellationToken ct = default);

    /// <summary>
    /// Sella la entrada como el siguiente registro de la cadena y la deja lista para guardarse con la transacción en
    /// curso. La obtención del último sello se serializa, así que dos registros nunca comparten secuencia.
    /// </summary>
    Task<RegistroDeBitacora> AgregarAsync(EntradaDeBitacora entrada, CancellationToken ct = default);
}

/// <summary>Lectura de la cadena en orden de secuencia, por tramos.</summary>
public interface ILecturaDeLaCadena
{
    Task<IReadOnlyList<RegistroDeBitacora>> TramoAsync(long despuesDeSecuencia, int tamano, CancellationToken ct = default);
}

/// <summary>Eventos de integración que este servicio publica por su outbox, en la misma transacción.</summary>
public interface IAvisosDeIntegracion
{
    void Encolar(string tipo, object contenido);
}

/// <summary>Qué parte de la bitácora ve la persona: todo, unos programas o nada (HU-71).</summary>
public sealed record AlcanceDeConsulta(bool PuedeConsultar, bool Todos, IReadOnlyList<Guid> Programas)
{
    public static AlcanceDeConsulta SinAcceso { get; } = new(false, false, Array.Empty<Guid>());
    public static AlcanceDeConsulta ATodo { get; } = new(true, true, Array.Empty<Guid>());
    public static AlcanceDeConsulta AProgramas(IEnumerable<Guid> programas) => new(true, false, programas.Distinct().ToList());

    /// <summary>Con el permiso, la Dirección ve todo y un Coordinador solo los programas de su alcance.</summary>
    public static AlcanceDeConsulta Para(ContextoDeAcceso contexto, string permiso) =>
        !contexto.Tiene(permiso) ? SinAcceso : contexto.Todos ? ATodo : AProgramas(contexto.Programas);

    public bool Incluye(Guid? programa) => PuedeConsultar && (Todos || programa is { } id && Programas.Contains(id));
}

/// <summary>Filtros de la búsqueda (HU-71 paso 2). Las fechas son días de la Fundación, ambos incluidos.</summary>
public sealed record FiltrosDeBitacora(
    string? EntidadId = null, Guid? PersonaId = null, Guid? ActorId = null, string? Accion = null, Guid? ProgramaId = null,
    DateOnly? Desde = null, DateOnly? Hasta = null);

/// <summary>Lectura para la consulta: siempre en orden cronológico y limitada al alcance.</summary>
public interface ILecturaDeBitacora
{
    Task<(IReadOnlyList<RegistroDeBitacora> Registros, int Total)> BuscarAsync(
        FiltrosDeBitacora filtros, AlcanceDeConsulta alcance, int saltar, int tomar, CancellationToken ct = default);

    Task<RegistroDeBitacora?> ObtenerAsync(Guid id, CancellationToken ct = default);
}

/// <summary>Lectura del contrato D8 (HU-61): registros consolidados de una beca, sin datos sensibles.</summary>
public interface ILecturaDeLineaDeTiempoDeBeca
{
    Task<IReadOnlyList<RegistroDeBitacora>> DeBecaAsync(Guid becaId, CancellationToken ct = default);
}

/// <summary>Arma los archivos de la exportación (CSV con separador ";" y PDF de texto).</summary>
public interface IExportadorDeBitacora
{
    byte[] Csv(IReadOnlyList<RegistroDeBitacora> registros);
    byte[] Pdf(IReadOnlyList<RegistroDeBitacora> registros, string titulo);
}

public static class ConsultaErrors
{
    public static readonly Error RangoInvalido =
        new("Validacion.RangoDeFechasInvalido", "La fecha inicial debe ser anterior o igual a la final.");
    public static readonly Error FormatoInvalido =
        new("Validacion.FormatoDeExportacionInvalido", "El formato de exportación debe ser csv o pdf.");
    public static Error DemasiadosParaExportar(int total) => new("Bitacora.ExportacionDemasiadoGrande",
        $"La búsqueda tiene {total} registros y se pueden exportar hasta {ConsultasDeBitacora.MaximoExportable}: acote los filtros.");
    public static readonly Error RegistroNoEncontrado =
        new("Bitacora.RegistroNoEncontrado", "El registro no existe o no está en su alcance.");
}
