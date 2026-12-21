namespace Ascenso.Programas.Application.Autorizacion;

/// <summary>
/// Tipos de usuario del JWT que usa el Área 3 (lenguaje del Área 7: "tipo de usuario").
/// </summary>
public static class TiposDeUsuario
{
    public const string Direccion = "Direccion";
    public const string Coordinador = "Coordinador";
    public const string AdministradorFinanciero = "AdministradorFinanciero";
    /// <summary>Tipo interno personalizado (rol de realm PersonalInterno, HU-76, D-A7-08): opera por permiso y alcance.</summary>
    public const string PersonalInterno = "PersonalInterno";
    /// <summary>Cuenta de servicio de otra área (client credentials): sin persona, sin 2FA (design HU-30, decisión 7).</summary>
    public const string Integracion = "Integracion";
    /// <summary>Cuenta de servicio interno entre microservicios (audiencia propia, sin 2FA).</summary>
    public const string ServicioInterno = "ServicioInterno";

    /// <summary>HU-35: el postulante responde su oferta (solo sesión iniciada; la HU no exige segundo factor).</summary>
    public const string Postulante = "Postulante";

    /// <summary>HU-37: el becario carga su compromiso (rol que el Área 7 asigna con BecarioHabilitado).</summary>
    public const string Becario = "Becario";
}

/// <summary>
/// Declara qué tipos de usuario pueden ejecutar un comando o consulta y si exige verificación en dos pasos
/// (RN-12). Lo lee <see cref="Behaviors.AutorizacionBehavior{TRequest,TResponse}"/>. Un request sin este
/// atributo nunca se ejecuta (seguro por defecto, design HU-27 decisión 5).
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = false)]
public sealed class RequiereTipoDeUsuarioAttribute : Attribute
{
    public RequiereTipoDeUsuarioAttribute(params string[] tipos) => Tipos = tipos;

    public IReadOnlyList<string> Tipos { get; }

    public bool Requiere2FA { get; init; } = true;

    public bool Permite(string? tipoDeUsuario)
        => tipoDeUsuario is not null &&
           Tipos.Any(t => string.Equals(t, tipoDeUsuario, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Marca un comando o consulta que actúa sobre un programa: el Coordinador solo puede ejecutarlo
/// si es el responsable de ese programa (CA-27.6). Lo verifica <see cref="Behaviors.AlcanceDelProgramaBehavior{TRequest,TResponse}"/>.
/// </summary>
public interface IOperacionDelPrograma
{
    Guid ProgramaId { get; }
}
