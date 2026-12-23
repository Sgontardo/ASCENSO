namespace Ascenso.Reporteria.Api.Seguridad;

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

    /// <summary>Id del becario que Keycloak agrega al token de un becario (el mismo que usa Desembolsos).</summary>
    public const string BecarioId = "becarioId";

    public const string RolDireccion = "Direccion";
    public const string RolBecario = "Becario";

    /// <summary>Alias del becario que el Área 7 conserva por compatibilidad (RolesExternos de TiposDeUsuario).</summary>
    public const string RolBecarioA = "BecarioA";
    public const string RolCoordinador = "Coordinador";
    public const string RolAdministradorFinanciero = "AdministradorFinanciero";
    public const string RolMiembroDelComite = "MiembroDelComite";
    public const string RolIntegracion = "Integracion";
    public const string RolServicioInterno = "ServicioInterno";

    /// <summary>Política: Dirección de la Fundación con verificación en dos pasos.</summary>
    public const string PoliticaDireccion = "Direccion";

    /// <summary>Política: personal autenticado con verificación en dos pasos; el permiso fino lo decide el Área 7.</summary>
    public const string PoliticaPersonal = "Personal";

    /// <summary>Política: llamadas servicio a servicio (rol Integracion o ServicioInterno).</summary>
    public const string PoliticaServicioInterno = "ServicioInterno";

    /// <summary>
    /// Política del becario (HU-67): solo quien tiene el rol Becario ve o decide el consentimiento de presentación.
    /// Que la beca sea suya lo decide el caso de uso.
    /// </summary>
    public const string PoliticaBecario = "Becario";
}
