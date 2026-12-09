using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Usuarios;

public static class TiposDeUsuarioErrors
{
    public static readonly Error NombreRequerido = new("Validacion.NombreDeTipoRequerido",
        $"Indique el nombre del tipo de usuario (hasta {TipoDeUsuario.LongitudMaximaDelNombre} caracteres, con letras o números).");
    public static readonly Error SinPermisos =
        new("Validacion.TipoSinPermisos", "Marque al menos un permiso para el tipo de usuario.");

    public static Error PermisosDesconocidos(IEnumerable<string> permisos) => new("Validacion.PermisoDesconocido",
        $"Estos permisos no están en la lista de operaciones: {string.Join(", ", permisos)}.");

    public static readonly Error NombreEnUso =
        new("TiposDeUsuario.NombreEnUso", "Ya existe un tipo de usuario con ese nombre.");

    public static Error PermisosIncompatibles(IEnumerable<(string A, string B)> choques) => new("TiposDeUsuario.PermisosIncompatibles",
        "Estos permisos no pueden ir juntos en un mismo tipo: " + string.Join("; ", choques.Select(c => $"{c.A} con {c.B}")) + ".");

    public static readonly Error PermisosProtegidosDeDireccion = new("TiposDeUsuario.PermisosProtegidosDeDireccion",
        "Al tipo Dirección no se le pueden quitar los permisos de gestionar usuarios ni de gestionar tipos de usuario.");

    public static readonly Error RolExternoNoEditable = new("TiposDeUsuario.RolExternoNoEditable",
        "Postulante y Becario son roles fijos: solo ven sus propios datos y no se pueden editar.");

    public static Error TipoEnUso(int usuariosActivos) => new("TiposDeUsuario.TipoEnUso",
        $"El tipo tiene {usuariosActivos} usuario(s) activo(s): reasígnelos a otro tipo antes de eliminarlo.");

    public static readonly Error TipoBaseNoSeElimina = new("TiposDeUsuario.TipoBaseNoSeElimina",
        "Los tipos base no se eliminan; puede cambiar sus permisos.");

    public static readonly Error SinCambios =
        new("TiposDeUsuario.SinCambios", "Los permisos son los mismos de antes.");
}
