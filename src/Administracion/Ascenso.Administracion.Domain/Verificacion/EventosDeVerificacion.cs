using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Verificacion;

// Eventos del código de verificación de operaciones sensibles. El código nunca viaja en un evento ni en la bitácora.

public sealed record CodigoDeVerificacionEmitido(
    CodigoDeVerificacionId CodigoId, UsuarioId ActorId, string Operacion, DateTimeOffset VenceEn,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

public sealed record CodigoDeVerificacionUsado(
    CodigoDeVerificacionId CodigoId, UsuarioId ActorId, string Operacion, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn);

/// <summary>Se agotaron los intentos: puede ser un intento de adivinar el código.</summary>
public sealed record CodigoDeVerificacionBloqueado(
    CodigoDeVerificacionId CodigoId, UsuarioId ActorId, string Operacion, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn);
