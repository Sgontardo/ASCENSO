using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Usuarios;

/// <summary>
/// Usuario interno o evaluador externo (HU-75; docs/ddd/area-7/06-agregado-usuario.md). La cuenta (contraseña,
/// segundo factor, sesiones) vive en Keycloak con el mismo id; aquí viven el tipo, el alcance y el estado.
/// <para>Invariantes: I-U1 correo único (índice) · I-U3 nunca se borra, no hay método para eso · I-U4 la última
/// Dirección activa la cuida el caso de uso con un candado · I-U5 un externo solo es del comité · I-U7 el tipo no
/// combina permisos incompatibles.</para>
/// </summary>
public sealed class Usuario : RaizDeAgregado
{
    public const int LongitudMaximaDelNombre = 200;
    public const int LongitudMaximaDelMotivo = 500;

    private Usuario() { } // EF Core

    public UsuarioId Id { get; private set; }
    public Correo Correo { get; private set; } = null!;
    public string Nombre { get; private set; } = string.Empty;
    public ClaseDeUsuario Clase { get; private set; }
    public string Tipo { get; private set; } = string.Empty;
    public TipoDeAlcance AlcanceTipo { get; private set; }
    private List<Guid> _programas = new();

    public Alcance Alcance
    {
        get => Alcance.Restaurar(AlcanceTipo, _programas);
        private set
        {
            AlcanceTipo = value.Tipo;
            _programas = value.Programas.ToList();
        }
    }
    public string? Institucion { get; private set; }
    public EstadoDeUsuario Estado { get; private set; }
    public DateTimeOffset CreadoEn { get; private set; }
    public DateTimeOffset? DesactivadoEn { get; private set; }
    public string? MotivoDeDesactivacion { get; private set; }

    public bool EsDireccionActiva => Estado == EstadoDeUsuario.Activo && Tipo == TipoDeUsuario.Direccion;

    /// <summary>Personal de la Fundación (CA-75.1). Alcance: todos los programas o una lista.</summary>
    public static Result<Usuario> CrearInterno(
        UsuarioId id, Correo correo, string? nombre, TipoDeUsuario tipo, Alcance alcance, DateTimeOffset ahora)
    {
        if (alcance.Tipo == TipoDeAlcance.ComitesDe)
            return UsuariosErrors.InternoSinAlcanceDeComite;
        return Crear(id, correo, nombre, ClaseDeUsuario.Interno, tipo, alcance, null, ahora);
    }

    /// <summary>Evaluador externo: tipo de comité y alcance solo sobre comités (FA-2, CA-75.3).</summary>
    public static Result<Usuario> CrearEvaluadorExterno(
        UsuarioId id, Correo correo, string? nombre, string? institucion, TipoDeUsuario tipo, Alcance alcance,
        DateTimeOffset ahora)
    {
        if (!tipo.EsDeComite || alcance.Tipo != TipoDeAlcance.ComitesDe)
            return UsuariosErrors.ExternoSoloDeComite;
        if (string.IsNullOrWhiteSpace(institucion))
            return UsuariosErrors.InstitucionRequerida;
        return Crear(id, correo, nombre, ClaseDeUsuario.EvaluadorExterno, tipo, alcance, institucion.Trim(), ahora);
    }

    private static Result<Usuario> Crear(
        UsuarioId id, Correo correo, string? nombre, ClaseDeUsuario clase, TipoDeUsuario tipo, Alcance alcance,
        string? institucion, DateTimeOffset ahora)
    {
        var limpio = nombre?.Trim() ?? string.Empty;
        if (limpio.Length is 0 or > LongitudMaximaDelNombre)
            return UsuariosErrors.NombreRequerido;
        if (ChoqueDe(tipo) is { } choque)
            return choque;

        var usuario = new Usuario
        {
            Id = id,
            Correo = correo,
            Nombre = limpio,
            Clase = clase,
            Tipo = tipo.Codigo,
            Alcance = alcance,
            Institucion = institucion,
            Estado = EstadoDeUsuario.Activo,
            CreadoEn = ahora
        };
        usuario.Registrar(new UsuarioInternoCreado(id, clase, tipo.Codigo, alcance.Tipo, alcance.Programas, ahora));
        return usuario;
    }

    /// <summary>Cambia tipo y alcance con el valor anterior y el nuevo en el evento (FA-3, CA-75.4).</summary>
    public Result CambiarTipoYAlcance(TipoDeUsuario tipo, Alcance alcance, DateTimeOffset ahora)
    {
        if (Estado == EstadoDeUsuario.Desactivado)
            return UsuariosErrors.UsuarioDesactivado;
        if (ChoqueDe(tipo) is { } choque)
            return choque;
        if (Clase == ClaseDeUsuario.EvaluadorExterno && (!tipo.EsDeComite || alcance.Tipo != TipoDeAlcance.ComitesDe))
            return UsuariosErrors.ExternoSoloDeComite;
        if (Clase == ClaseDeUsuario.Interno && alcance.Tipo == TipoDeAlcance.ComitesDe)
            return UsuariosErrors.InternoSinAlcanceDeComite;
        if (tipo.Codigo == Tipo && alcance.Equals(Alcance))
            return UsuariosErrors.SinCambios;

        var (tipoAnterior, alcanceAnterior) = (Tipo, Alcance);
        Tipo = tipo.Codigo;
        Alcance = alcance;
        Registrar(new PermisosDeUsuarioCambiados(Id, tipoAnterior, Tipo, alcanceAnterior.Tipo, alcanceAnterior.Programas,
            Alcance.Tipo, Alcance.Programas, ahora));
        return Result.Exito();
    }

    /// <summary>Desactiva con motivo; nunca borra (FA-4, CA-75.6). Cerrar sus sesiones es del proveedor de identidad.</summary>
    public Result Desactivar(string? motivo, DateTimeOffset ahora)
    {
        if (Estado == EstadoDeUsuario.Desactivado)
            return UsuariosErrors.YaDesactivado;
        var limpio = motivo?.Trim() ?? string.Empty;
        if (limpio.Length is 0 or > LongitudMaximaDelMotivo)
            return UsuariosErrors.MotivoRequerido;

        Estado = EstadoDeUsuario.Desactivado;
        DesactivadoEn = ahora;
        MotivoDeDesactivacion = limpio;
        Registrar(new UsuarioDesactivado(Id, Tipo, Clase, limpio, ahora));
        return Result.Exito();
    }

    /// <summary>
    /// Vuelve a Activo conservando todo su historial (FA-7). Con <paramref name="nuevoTipo"/> cambia también de tipo,
    /// lo que hace falta si el suyo fue eliminado mientras estaba desactivado (HU-76 FA-3).
    /// </summary>
    public Result Reactivar(DateTimeOffset ahora, TipoDeUsuario? nuevoTipo = null)
    {
        if (Estado == EstadoDeUsuario.Activo)
            return UsuariosErrors.YaActivo;
        var cambiaDeTipo = nuevoTipo is not null && nuevoTipo.Codigo != Tipo;
        if (cambiaDeTipo)
        {
            if (ChoqueDe(nuevoTipo!) is { } choque)
                return choque;
            if (Clase == ClaseDeUsuario.EvaluadorExterno && !nuevoTipo!.EsDeComite)
                return UsuariosErrors.ExternoSoloDeComite;
        }

        Estado = EstadoDeUsuario.Activo;
        DesactivadoEn = null;
        MotivoDeDesactivacion = null;
        if (cambiaDeTipo)
        {
            var anterior = Tipo;
            Tipo = nuevoTipo!.Codigo;
            Registrar(new PermisosDeUsuarioCambiados(Id, anterior, Tipo, Alcance.Tipo, Alcance.Programas,
                Alcance.Tipo, Alcance.Programas, ahora));
        }
        Registrar(new UsuarioReactivado(Id, Tipo, ahora));
        return Result.Exito();
    }

    /// <summary>En su siguiente ingreso deberá vincular de nuevo su aplicación autenticadora (FA-6).</summary>
    public Result RestablecerSegundoFactor(DateTimeOffset ahora)
    {
        if (Estado == EstadoDeUsuario.Desactivado)
            return UsuariosErrors.UsuarioDesactivado;
        Registrar(new SegundoFactorRestablecido(Id, ahora));
        return Result.Exito();
    }

    // HU-74: el segundo factor vive en Keycloak; estos métodos solo dejan constancia de lo que pasó allá (bitácora).

    /// <summary>Abrió una sesión verificada en dos pasos.</summary>
    public void RegistrarSesionConDosPasos(DateTimeOffset ahora) => Registrar(new SesionIniciadaConDosPasos(Id, ahora));

    /// <summary>Vinculó su aplicación autenticadora (FA-1, y FA-4 después de un restablecimiento).</summary>
    public void RegistrarSegundoFactorConfigurado(DateTimeOffset ahora) => Registrar(new SegundoFactorConfigurado(Id, ahora));

    /// <summary>Falló <paramref name="intentos"/> códigos y el inicio de sesión quedó bloqueado hasta <paramref name="hasta"/>.</summary>
    public void RegistrarVerificacionEnDosPasosFallida(int intentos, DateTimeOffset hasta, DateTimeOffset ahora) =>
        Registrar(new VerificacionEnDosPasosFallida(Id, intentos, hasta, ahora));

    private static Error? ChoqueDe(TipoDeUsuario tipo) =>
        CatalogoDeIncompatibilidades.PrimerChoque(tipo.Permisos) is { } par ? UsuariosErrors.PermisosIncompatibles(par.A, par.B) : null;
}
