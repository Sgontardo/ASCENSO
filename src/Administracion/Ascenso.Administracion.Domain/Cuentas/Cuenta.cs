using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Usuarios;

namespace Ascenso.Administracion.Domain.Cuentas;

public enum EstadoDeCuenta
{
    PendienteDeVerificacion = 1,
    Activa = 2
}

/// <summary>
/// Cuenta de un postulante o becario (HU-73; docs/ddd/area-7/06-agregado-usuario.md). La contraseña, la verificación
/// del correo, el bloqueo y las sesiones viven en Keycloak con el mismo id; aquí viven el estado conocido, los roles y
/// la aceptación del tratamiento de datos.
/// <para>Invariantes: un correo pertenece a una sola cuenta (índice único) · la misma cuenta sirve como postulante y
/// como becario (CA-73.5) · el rol Postulante no se quita.</para>
/// </summary>
public sealed class Cuenta : RaizDeAgregado
{
    public const int LongitudMaximaDelNombre = 200;
    public const string RolPostulante = "Postulante";
    public const string RolBecario = "Becario";

    private Cuenta() { } // EF Core

    public UsuarioId Id { get; private set; }
    public Correo Correo { get; private set; } = null!;
    public string Nombre { get; private set; } = string.Empty;
    public EstadoDeCuenta Estado { get; private set; }
    public bool EsBecario { get; private set; }
    public DateTimeOffset CreadaEn { get; private set; }

    /// <summary>Aceptación del tratamiento de datos personales (requisito para crear la cuenta).</summary>
    public DateTimeOffset AceptoTratamientoDeDatosEn { get; private set; }

    public DateTimeOffset? VerificadaEn { get; private set; }

    /// <summary>Fin del último bloqueo por intentos fallidos (lo decide Keycloak; aquí queda para la bitácora y el aviso).</summary>
    public DateTimeOffset? BloqueadaHasta { get; private set; }

    public IReadOnlyList<string> Roles => EsBecario ? new[] { RolPostulante, RolBecario } : new[] { RolPostulante };

    /// <summary>Valida lo que pide el formulario antes de tocar el proveedor de identidad (pasos 1 a 3, FA-2).</summary>
    public static Result<(string Nombre, Correo Correo)> ValidarSolicitud(string? nombre, string? correo, string? contrasena,
        bool aceptaTratamientoDeDatos)
    {
        var limpio = nombre?.Trim() ?? string.Empty;
        if (limpio.Length is 0 or > LongitudMaximaDelNombre) return CuentasErrors.NombreRequerido;
        var direccion = Correo.Crear(correo);
        if (direccion.EsFallo) return direccion.Error;
        var politica = PoliticaDeContrasenas.Validar(contrasena);
        if (politica.EsFallo) return politica.Error;
        if (!aceptaTratamientoDeDatos) return CuentasErrors.TratamientoDeDatosNoAceptado;
        return (limpio, direccion.Valor);
    }

    /// <summary>La cuenta ya creada en el proveedor queda pendiente de verificación con el rol Postulante (paso 4).</summary>
    public static Cuenta Crear(UsuarioId id, Correo correo, string nombre, DateTimeOffset ahora)
    {
        var cuenta = new Cuenta
        {
            Id = id,
            Correo = correo,
            Nombre = nombre,
            Estado = EstadoDeCuenta.PendienteDeVerificacion,
            CreadaEn = ahora,
            AceptoTratamientoDeDatosEn = ahora
        };
        cuenta.Registrar(new CuentaCreada(id, RolPostulante, ahora));
        return cuenta;
    }

    /// <summary>El titular abrió el enlace de verificación (CA-73.1). Idempotente.</summary>
    public void VerificarCorreo(DateTimeOffset ahora)
    {
        if (Estado == EstadoDeCuenta.Activa) return;
        Estado = EstadoDeCuenta.Activa;
        VerificadaEn = ahora;
        Registrar(new CorreoVerificado(Id, ahora));
    }

    /// <summary>Keycloak bloqueó la cuenta por intentos fallidos (FA-4, CA-73.4). Un mismo bloqueo se registra una sola vez.</summary>
    public bool Bloquear(DateTimeOffset hasta, DateTimeOffset ahora)
    {
        if (BloqueadaHasta is { } vigente && vigente > ahora) return false;
        BloqueadaHasta = hasta;
        Registrar(new CuentaBloqueada(Id, hasta, ahora));
        return true;
    }

    /// <summary>
    /// El titular definió una contraseña nueva desde el enlace de recuperación (FA-5). No termina un bloqueo en curso:
    /// Keycloak lo mantiene hasta que vence, y la cuenta local refleja lo mismo.
    /// </summary>
    public void RegistrarContrasenaRestablecida(DateTimeOffset ahora)
    {
        Registrar(new ContrasenaRestablecida(Id, ahora));
    }

    /// <summary>Aceptó una oferta: la misma cuenta pasa a ser también de becario (FA-6, CA-73.5). Idempotente.</summary>
    public bool AsignarRolBecario(DateTimeOffset ahora)
    {
        if (EsBecario) return false;
        EsBecario = true;
        Registrar(new RolDeBecarioAsignado(Id, ahora));
        return true;
    }
}

/// <summary>Política de contraseñas (RF-37): al menos 10 caracteres, con letras y números. Keycloak aplica la misma.</summary>
public static class PoliticaDeContrasenas
{
    public const int LongitudMinima = 10;
    public const string Descripcion = "La contraseña debe tener al menos 10 caracteres, con letras y números.";

    public static Result Validar(string? contrasena) =>
        contrasena is { Length: >= LongitudMinima } && contrasena.Any(char.IsLetter) && contrasena.Any(char.IsDigit)
            ? Result.Exito()
            : CuentasErrors.ContrasenaDebil;
}

public static class CuentasErrors
{
    public static readonly Error NombreRequerido = new("Validacion.NombreRequerido", "Ingrese su nombre.");
    public static readonly Error ContrasenaDebil = new("Validacion.ContrasenaDebil", PoliticaDeContrasenas.Descripcion);
    public static readonly Error TratamientoDeDatosNoAceptado = new("Validacion.TratamientoDeDatosNoAceptado",
        "Para crear la cuenta debe aceptar el tratamiento de sus datos personales.");

    /// <summary>CA-73.3: el mismo mensaje sea cual sea la cuenta que ya tiene el correo, sin revelar sus datos.</summary>
    public static readonly Error CorreoNoDisponible = new("Cuentas.CorreoNoDisponible",
        "No se pudo crear la cuenta con este correo. Si ya tiene una cuenta, recupere su contraseña.");
}

// Eventos de las cuentas (docs/ddd/area-7/14-eventos-de-dominio.md). Sin correo ni nombre.

/// <summary>Cuenta de postulante creada, pendiente de verificar el correo (paso 5).</summary>
public sealed record CuentaCreada(UsuarioId CuentaId, string Rol, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>El titular verificó su correo y la cuenta quedó activa (paso 7).</summary>
public sealed record CorreoVerificado(UsuarioId CuentaId, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>Bloqueo temporal por intentos fallidos; Comunicaciones avisa al titular (FA-4).</summary>
public sealed record CuentaBloqueada(UsuarioId CuentaId, DateTimeOffset BloqueadaHasta, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>El titular definió una contraseña nueva (FA-5).</summary>
public sealed record ContrasenaRestablecida(UsuarioId CuentaId, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>La cuenta del postulante también es de becario (FA-6).</summary>
public sealed record RolDeBecarioAsignado(UsuarioId CuentaId, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);
