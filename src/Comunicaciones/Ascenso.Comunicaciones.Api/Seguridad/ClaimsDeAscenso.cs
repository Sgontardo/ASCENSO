namespace Ascenso.Comunicaciones.Api.Seguridad;

/// <summary>
/// Nombres de los claims y roles del JWT de Keycloak que usa este servicio, en un solo lugar. Son los mismos que
/// usan las demás áreas (Evaluación, Programas, Desembolsos).
/// </summary>
public static class ClaimsDeAscenso
{
    public const string Sujeto = "sub";
    public const string RolesDelRealm = "realm_access";
    public const string MetodosDeAutenticacion = "amr";
    public const string SegundoFactor = "otp";

    public const string RolDireccion = "Direccion";
    public const string RolCoordinador = "Coordinador";
    public const string RolAdministradorFinanciero = "AdministradorFinanciero";
    public const string RolMiembroDelComite = "MiembroDelComite";
    public const string RolPersonalInterno = "PersonalInterno";
    public const string RolIntegracion = "Integracion";
    public const string RolServicioInterno = "ServicioInterno";

    /// <summary>Política: Dirección de la Fundación con verificación en dos pasos.</summary>
    public const string PoliticaDireccion = "Direccion";

    /// <summary>
    /// Política del personal interno (base o tipos PersonalInterno) con verificación en dos pasos: los permisos,
    /// el tipo y el alcance se deciden en cada operación consultando IAutorizacion (HU-76 / HU-77).
    /// </summary>
    public const string PoliticaPersonal = "Personal";

    /// <summary>Política: llamadas servicio a servicio (rol Integracion o ServicioInterno).</summary>
    public const string PoliticaServicioInterno = "ServicioInterno";
}
