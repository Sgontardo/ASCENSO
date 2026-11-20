using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Comites;

/// <summary>
/// Usuario con el rol de Miembro del comité evaluador (Área 7), tal como lo entrega el directorio
/// de evaluadores, listo para incorporarse a un comité.
/// </summary>
public sealed record MiembroCandidato(UsuarioId UsuarioId, string Nombre, TipoDeMiembro Tipo);
