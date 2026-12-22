namespace Ascenso.Desembolsos.Api.Seguridad;

/// <summary>
/// Nombres de los claims del JWT de Keycloak, en un solo lugar. "becarioId" e "identificacion"
/// están pendientes de confirmar con el Área 7: si cambian, solo cambia este archivo.
/// </summary>
public static class ClaimsDeAscenso
{
    public const string Sujeto = "sub";
    public const string ClienteAutorizado = "azp";
    public const string Reportes = "ReportesFinancieros";
    public const string RolesDelRealm = "realm_access";
    public const string BecarioId = "becarioId";
    public const string Identificacion = "identificacion";
    public const string MetodosDeAutenticacion = "amr";
    public const string SegundoFactor = "otp";

    public const string RolBecario = Application.Abstracciones.RolesDeAscenso.Becario;
    public const string RolAdministradorFinanciero = Application.Abstracciones.RolesDeAscenso.AdministradorFinanciero;
    public const string RolIntegracion = "Integracion";

    public const string PoliticaBecario = "Becario";
    public const string PoliticaAdministradorFinanciero = "AdministradorFinanciero";
    public const string PoliticaIntegracion = "Integracion";
    public const string PoliticaAuditoriaInterna = "AuditoriaInterna";
    public const string PoliticaFinanzasOIntegracion = "AdministradorFinancieroOIntegracion";
}
