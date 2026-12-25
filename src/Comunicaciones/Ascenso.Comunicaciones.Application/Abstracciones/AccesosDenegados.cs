using Ascenso.Comunicaciones.Domain.Comun;

namespace Ascenso.Comunicaciones.Application.Abstracciones;

/// <summary>
/// Puerto hacia el servicio de autorización del Área 7 (HU-77, CA-77.4): este servicio decide el acceso en su lado con
/// el contexto que le da Administración, así que debe informarle cada denegación para que quede en la bitácora como
/// <c>AccesoDenegado</c>. Informar nunca cambia la respuesta: si falla, solo se deja constancia en el log técnico.
/// </summary>
public interface IRegistroDeAccesosDenegados
{
    Task InformarAsync(AccesoDenegadoInformado acceso, CancellationToken ct = default);
}

/// <summary>Motivos del catálogo del Área 7 que este servicio puede informar.</summary>
public static class MotivosDeDenegacion
{
    public const string SinPermiso = nameof(SinPermiso);
    public const string DatoAjeno = nameof(DatoAjeno);
}

/// <summary>Una denegación: quién, qué operación (el nombre del caso de uso) y por qué.</summary>
public sealed record AccesoDenegadoInformado(UsuarioId Usuario, string Operacion, string Motivo);
