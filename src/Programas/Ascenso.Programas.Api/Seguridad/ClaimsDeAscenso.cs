using Ascenso.Programas.Application.Autorizacion;

namespace Ascenso.Programas.Api.Seguridad;

/// <summary>
/// Nombres de los claims y roles del JWT de Keycloak que usa este servicio, en un solo lugar (copiado del Área 2).
/// Pendiente de confirmar con el Área 7 (design, Open Questions): si cambian, solo cambia este archivo.
/// </summary>
public static class ClaimsDeAscenso
{
    /// <summary>Identificador del usuario.</summary>
    public const string Sujeto = "sub";

    /// <summary>Objeto con los roles del realm: { "roles": [ ... ] }.</summary>
    public const string RolesDelRealm = "realm_access";

    /// <summary>Métodos de autenticación usados en la sesión.</summary>
    public const string MetodosDeAutenticacion = "amr";

    /// <summary>Valor de "amr" que indica verificación en dos pasos (RN-12).</summary>
    public const string SegundoFactor = "otp";

    /// <summary>Rol de servicio a servicio para entregar eventos de integración (design decisión 8).</summary>
    public const string RolIntegracion = TiposDeUsuario.Integracion;

    /// <summary>Tipos de usuario del Área 3; deben existir como roles del realm "ascenso".</summary>
    public static readonly IReadOnlyList<string> TiposDeUsuarioDelArea =
        [TiposDeUsuario.Direccion, TiposDeUsuario.Coordinador, TiposDeUsuario.AdministradorFinanciero, TiposDeUsuario.Integracion,
         TiposDeUsuario.Postulante, TiposDeUsuario.Becario];

    public const string PoliticaDireccion = "RequiereDireccion2FA";
    public const string PoliticaCoordinador = "RequiereCoordinador2FA";
    public const string PoliticaUsuarioInterno = "RequiereUsuarioInterno2FA";
    public const string PoliticaFinanzasODireccion = "RequiereFinanzasODireccion2FA";
    public const string PoliticaIntegracionDeEventos = "IntegracionDeEventos";
    public const string PoliticaConveniosParaIntegracion = "ConveniosParaIntegracion";
    public const string PoliticaReservasDePresupuesto = "ReservasDePresupuesto";
    public const string PoliticaCondicionesParaCiclos = "CondicionesParaCiclos";
    public const string PoliticaPresupuestoDelPrograma = "PresupuestoDelPrograma2FA";
    public const string PoliticaPostulante = "RequierePostulante";
    public const string PoliticaBecario = "RequiereBecario";
    public const string PoliticaHistorial = "HistorialDeBecas2FA";
    public const string PoliticaBeneficiosParaPostular = "BeneficiosParaPostular";
    public const string PoliticaDesembolsos = "HabilitaDesembolsos";
}
