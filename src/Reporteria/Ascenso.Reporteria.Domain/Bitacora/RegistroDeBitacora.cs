using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.Reporteria.Domain.Comun;

namespace Ascenso.Reporteria.Domain.Bitacora;

/// <summary>
/// Registro de la bitácora de auditoría consolidada (HU-70). Inmutable desde que nace: no tiene métodos de cambio.
/// Cada registro guarda el sello del anterior y su propio sello <c>SHA-256(forma canónica + HashAnterior)</c>, así
/// que cualquier alteración posterior rompe la cadena (I-B3).
/// </summary>
public sealed class RegistroDeBitacora
{
    /// <summary>Sello anterior del primer registro de la cadena.</summary>
    public static readonly string HashDeOrigen = new('0', 64);

    private RegistroDeBitacora() { } // EF Core

    public Guid Id { get; private set; }
    public long Secuencia { get; private set; }

    /// <summary>Id del registro en su servicio de origen: a lo sumo un registro consolidado por decisión (I-B4).</summary>
    public Guid ClaveDeIdempotencia { get; private set; }

    public string Origen { get; private set; } = string.Empty;
    public DateTimeOffset OcurridoEn { get; private set; }

    /// <summary>Hora del servidor de auditoría al sellar.</summary>
    public DateTimeOffset RegistradoEn { get; private set; }

    public TipoDeActor ActorTipo { get; private set; }
    public Guid? ActorUsuarioId { get; private set; }
    public string? ActorNombre { get; private set; }
    public string ActorRol { get; private set; } = string.Empty;
    public string Accion { get; private set; } = string.Empty;
    public string EntidadTipo { get; private set; } = string.Empty;
    public string EntidadId { get; private set; } = string.Empty;
    public Guid? ProgramaId { get; private set; }
    public Guid? PersonaAfectadaId { get; private set; }
    public string? EstadoAnterior { get; private set; }
    public string? EstadoNuevo { get; private set; }
    public string? Justificacion { get; private set; }

    /// <summary>Datos relevantes ya enmascarados, como texto JSON exacto (forma parte del sello).</summary>
    public string Datos { get; private set; } = "{}";

    public string Correlacion { get; private set; } = string.Empty;
    public string HashAnterior { get; private set; } = string.Empty;
    public string Hash { get; private set; } = string.Empty;

    public Actor Actor => Actor.Restaurar(ActorTipo, ActorUsuarioId, ActorNombre, ActorRol);

    /// <summary>
    /// Valida la entrada según las reglas de la bitácora: acción con nombre, clave de origen y justificación cuando
    /// la acción la exige (RN-03). El actor y la entidad ya llegan validados por sus fábricas.
    /// </summary>
    public static Result Validar(EntradaDeBitacora entrada)
    {
        if (entrada.ClaveDeIdempotencia == Guid.Empty)
            return BitacoraErrors.ClaveSinValor;
        if (string.IsNullOrWhiteSpace(entrada.Accion))
            return BitacoraErrors.AccionSinNombre;
        if (CatalogoDeAcciones.ExigeJustificacion(entrada.Accion) && string.IsNullOrWhiteSpace(entrada.Justificacion))
            return BitacoraErrors.JustificacionObligatoria(entrada.Accion);
        return Result.Exito();
    }

    /// <summary>Sella la entrada como el registro <paramref name="secuencia"/>, encadenado a <paramref name="hashAnterior"/>.</summary>
    public static RegistroDeBitacora Sellar(EntradaDeBitacora entrada, long secuencia, string hashAnterior, DateTimeOffset registradoEn)
    {
        var registro = new RegistroDeBitacora
        {
            Id = Guid.NewGuid(),
            Secuencia = secuencia,
            ClaveDeIdempotencia = entrada.ClaveDeIdempotencia,
            Origen = entrada.Origen,
            OcurridoEn = AMicrosegundos(entrada.OcurridoEn),
            RegistradoEn = AMicrosegundos(registradoEn),
            ActorTipo = entrada.Actor.Tipo,
            ActorUsuarioId = entrada.Actor.UsuarioId,
            ActorNombre = entrada.Actor.Nombre,
            ActorRol = entrada.Actor.Rol,
            Accion = entrada.Accion.Trim(),
            EntidadTipo = entrada.Entidad.Tipo,
            EntidadId = entrada.Entidad.Id,
            ProgramaId = entrada.ProgramaId,
            PersonaAfectadaId = entrada.PersonaAfectadaId,
            EstadoAnterior = entrada.EstadoAnterior,
            EstadoNuevo = entrada.EstadoNuevo,
            Justificacion = entrada.Justificacion,
            Datos = entrada.Datos,
            Correlacion = entrada.Correlacion,
            HashAnterior = hashAnterior
        };
        registro.Hash = registro.CalcularHash();
        return registro;
    }

    /// <summary>Recalcula el sello con los valores actuales; si difiere de <see cref="Hash"/>, el registro fue alterado.</summary>
    public string CalcularHash()
    {
        // Forma canónica: JSON con orden de campos fijo; fechas en UTC con microsegundos (precisión de PostgreSQL).
        var canonica = JsonSerializer.Serialize(new object?[]
        {
            Id, Secuencia, ClaveDeIdempotencia, Origen, Fecha(OcurridoEn), Fecha(RegistradoEn),
            ActorTipo.ToString(), ActorUsuarioId, ActorNombre, ActorRol, Accion, EntidadTipo, EntidadId,
            ProgramaId, PersonaAfectadaId, EstadoAnterior, EstadoNuevo, Justificacion, Datos, Correlacion, HashAnterior
        });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonica))).ToLowerInvariant();
    }

    private static string Fecha(DateTimeOffset momento) =>
        momento.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.ffffffZ", System.Globalization.CultureInfo.InvariantCulture);

    private static DateTimeOffset AMicrosegundos(DateTimeOffset momento) =>
        momento.ToUniversalTime().AddTicks(-(momento.Ticks % 10));
}
