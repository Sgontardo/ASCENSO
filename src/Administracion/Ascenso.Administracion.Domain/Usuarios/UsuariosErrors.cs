using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Usuarios;

public static class UsuariosErrors
{
    public static readonly Error CorreoInvalido = new("Validacion.CorreoInvalido", "Ingrese un correo válido.");
    public static readonly Error NombreRequerido = new("Validacion.NombreRequerido", "Ingrese el nombre del usuario.");
    public static readonly Error AlcanceInvalido =
        new("Validacion.AlcanceInvalido", "El alcance \"todos los programas\" no lleva una lista de programas.");
    public static readonly Error AlcanceSinProgramas =
        new("Validacion.AlcanceSinProgramas", "Indique al menos un programa para el alcance.");
    public static readonly Error MotivoRequerido =
        new("Validacion.MotivoRequerido", "Indique el motivo de la desactivación.");
    public static readonly Error InstitucionRequerida =
        new("Validacion.InstitucionRequerida", "Indique la institución del evaluador externo.");

    public static readonly Error TipoNoEncontrado = new("Usuarios.TipoNoEncontrado", "El tipo de usuario no existe.");
    public static readonly Error UsuarioNoEncontrado = new("Usuarios.UsuarioNoEncontrado", "El usuario no existe.");

    public static readonly Error CorreoEnUso =
        new("Usuarios.CorreoEnUso", "El correo ya pertenece a otro usuario de la plataforma.");
    public static readonly Error CorreoDePostulante = new("Usuarios.CorreoDePostulanteOBecario",
        "El correo pertenece a un postulante o becario: la misma persona no puede ser personal de la Fundación.");

    public static Error PermisosIncompatibles(string a, string b) => new("Usuarios.PermisosIncompatibles",
        $"El tipo de usuario combina permisos incompatibles: {a} y {b}.");

    public static readonly Error ExternoSoloDeComite = new("Usuarios.ExternoSoloDeComite",
        "Un evaluador externo solo puede ser miembro del comité de uno o más programas.");
    public static readonly Error InternoSinAlcanceDeComite = new("Usuarios.AlcanceDeComiteSoloParaExternos",
        "El alcance por comité es solo para evaluadores externos; use todos los programas o una lista.");

    public static readonly Error YaDesactivado = new("Usuarios.YaDesactivado", "El usuario ya está desactivado.");
    public static readonly Error YaActivo = new("Usuarios.YaActivo", "El usuario ya está activo.");
    public static readonly Error UsuarioDesactivado =
        new("Usuarios.UsuarioDesactivado", "El usuario está desactivado; reactívelo antes de cambiarlo.");
    public static readonly Error SinCambios = new("Usuarios.SinCambios", "El tipo y el alcance son los mismos de antes.");

    public static readonly Error UltimaDireccion = new("Usuarios.UltimaDireccion",
        "Es el único usuario activo de Dirección: no se puede desactivar ni cambiar de tipo.");

    public static readonly Error TipoEliminadoAlReactivar = new("Usuarios.TipoDelUsuarioEliminado",
        "El tipo de este usuario fue eliminado: indique otro tipo para reactivarlo.");

    public static readonly Error SoloDesactivar = new("Usuarios.SoloDesactivar",
        "Un usuario nunca se borra porque conserva su historial; solo se puede desactivar.");
}
