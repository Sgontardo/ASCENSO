namespace Ascenso.Evaluacion.Api.Seguridad;

/// <summary>
/// Nombres de los claims del JWT de Keycloak que usa este servicio, en un solo lugar.
/// Pendiente de confirmar con el Área 7 (design.md, Open Questions): si cambian, solo cambia este archivo.
/// </summary>
public static class ClaimsDeAscenso
{
    /// <summary>Identificador del usuario.</summary>
    public const string Sujeto = "sub";

    /// <summary>Objeto con los roles del realm: { "roles": [ ... ] }.</summary>
    public const string RolesDelRealm = "realm_access";

    /// <summary>Programas a cargo del Coordinador (uno o varios uuid).</summary>
    public const string ProgramasACargo = "programas";

    /// <summary>Métodos de autenticación usados en la sesión.</summary>
    public const string MetodosDeAutenticacion = "amr";

    /// <summary>Valor de "amr" que indica verificación en dos pasos.</summary>
    public const string SegundoFactor = "otp";

    public const string RolCoordinador = "Coordinador";

    /// <summary>Política: Coordinador de programa con verificación en dos pasos (D-A2-06).</summary>
    public const string PoliticaCoordinadorDelPrograma = "CoordinadorDelPrograma";
}
