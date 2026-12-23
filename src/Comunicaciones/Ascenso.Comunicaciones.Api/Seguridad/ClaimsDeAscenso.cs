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

    public const string RolPostulante = "Postulante";
    public const string RolBecario = "Becario";

    /// <summary>Alias del becario que el Área 7 conserva por compatibilidad (RolesExternos de TiposDeUsuario).</summary>
    public const string RolBecarioA = "BecarioA";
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

    /// <summary>
    /// Política del solicitante de una consulta (HU-65): postulante o becario. Que la consulta y el expediente sean
    /// suyos lo decide el caso de uso por <c>sub</c>.
    /// </summary>
    public const string PoliticaSolicitante = "Solicitante";

    /// <summary>
    /// Política de cualquier persona del portal (postulante, becario o personal). Excluye las cuentas de servicio M2M.
    /// El segundo factor del personal lo exige <c>SesionConDosPasosMiddleware</c>; lo que puede ver lo decide el caso de uso.
    /// </summary>
    public const string PoliticaUsuarioDelPortal = "UsuarioDelPortal";

    /// <summary>Roles del realm que corresponden a personas del portal (la universidad aliada es una API, no una persona).</summary>
    public static readonly string[] RolesDelPortal =
    {
        RolPostulante, RolBecario, RolBecarioA, RolCoordinador, RolMiembroDelComite, RolAdministradorFinanciero, RolDireccion, RolPersonalInterno
    };
}
