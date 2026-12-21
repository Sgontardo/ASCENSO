using Ascenso.Programas.Application.Autorizacion;

namespace Ascenso.Programas.Api.Seguridad;

/// <summary>
/// Nombres de los claims y roles del JWT de Keycloak que usa este servicio, en un solo lugar (copiado del Área 2).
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

    /// <summary>Rol de servicio interno entre microservicios (§5.1).</summary>
    public const string RolServicioInterno = TiposDeUsuario.ServicioInterno;

    /// <summary>Rol de realm de los tipos internos personalizados (HU-76, D-A7-08).</summary>
    public const string RolPersonalInterno = TiposDeUsuario.PersonalInterno;

    /// <summary>Tipos de usuario del Área 3; deben existir como roles del realm "ascenso".</summary>
    public static readonly IReadOnlyList<string> TiposDeUsuarioDelArea =
        [TiposDeUsuario.Direccion, TiposDeUsuario.Coordinador, TiposDeUsuario.AdministradorFinanciero,
         TiposDeUsuario.PersonalInterno, TiposDeUsuario.Integracion, TiposDeUsuario.ServicioInterno,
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
    /// <summary>Servicio a servicio interno (§5.3): roles Integracion o ServicioInterno.</summary>
    public const string PoliticaServicioInterno = "ServicioInterno";
    /// <summary>Documentos de auditoría (§7.1): rol Integracion y, si está configurado, azp autorizado.</summary>
    public const string PoliticaAuditoriaInterna = "AuditoriaInterna";
}
