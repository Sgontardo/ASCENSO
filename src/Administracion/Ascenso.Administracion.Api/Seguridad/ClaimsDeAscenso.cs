namespace Ascenso.Administracion.Api.Seguridad;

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
    public const string RolIntegracion = "Integracion";
    public const string RolServicioInterno = "ServicioInterno";

    /// <summary>Política: Dirección de la Fundación con verificación en dos pasos.</summary>
    public const string PoliticaDireccion = "Direccion";

    /// <summary>
    /// Política: personal autenticado con verificación en dos pasos (RN-12). El permiso de cada operación lo verifica
    /// después el servicio de autorización con el tipo de usuario vigente (HU-77), no el rol del token.
    /// </summary>
    public const string PoliticaPersonal = "Personal";

    /// <summary>Política: llamadas servicio a servicio (rol Integracion o ServicioInterno).</summary>
    public const string PoliticaServicioInterno = "ServicioInterno";
}
