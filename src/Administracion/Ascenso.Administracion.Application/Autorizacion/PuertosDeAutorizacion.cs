using Ascenso.Administracion.Domain.Autorizacion;
using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Application.Autorizacion;

/// <summary>
/// Arma el contexto de autorización desde el modelo (usuario, tipo, alcance, conflictos y alternos) en cada operación,
/// para que un cambio rija desde la siguiente (CA-75.4, CA-76.1). Los roles del token solo sirven para reconocer a
/// Postulantes y Becarios, y al personal que aún no se dio de alta (transición).
/// </summary>
public interface IFuenteDeContextoDeAutorizacion
{
    Task<ContextoDeAutorizacion> ObtenerAsync(UsuarioId usuario, IReadOnlyCollection<string> rolesDelToken, CancellationToken ct = default);
}

public interface IAccesosDenegadosRepository
{
    /// <summary>
    /// Toma el candado del usuario dentro de la transacción y devuelve sus denegados desde <paramref name="desde"/> y si
    /// alguno ya disparó la alerta.
    /// </summary>
    Task<(int Previos, bool AlertaEnVentana)> BloquearYContarAsync(UsuarioId usuario, DateTimeOffset desde, CancellationToken ct = default);

    void Agregar(AccesoDenegadoRegistrado registro);
}

/// <summary>Marca un comando o consulta con el permiso que exige (HU-77); lo verifica <c>AutorizacionBehavior</c>.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class RequierePermisoAttribute(string permiso) : Attribute
{
    public string Permiso { get; } = permiso;
}

/// <summary>Request que actúa sobre un dato con programa, persona o dueño (alcance, conflicto y propiedad).</summary>
public interface IRecursoProtegido
{
    RecursoProtegido Recurso { get; }
}

public sealed record ContextoDeAutorizacionDto(
    Guid UsuarioId, ClaseDeSujeto Clase, bool Activo, string? Tipo, bool RequiereSegundoFactor,
    IReadOnlyList<string> Permisos, Domain.Usuarios.TipoDeAlcance Alcance, IReadOnlyList<Guid> Programas,
    IReadOnlyList<Guid> PersonasConConflicto, IReadOnlyList<Guid> PostulantesComoAlterno);

public sealed record DecisionDto(bool Permitido, string? Mensaje, bool VerDatosSensibles);
