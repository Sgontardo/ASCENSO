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

    /// <summary>Rol de servicio a servicio para consumir los eventos de integración de Área 3/4 (HU-24 RD-107).</summary>
    public const string RolIntegracion = "Integracion";

    /// <summary>Rol del Miembro del comité evaluador en Keycloak (el mismo que usa el directorio de la HU-14).</summary>
    public const string RolMiembroDelComite = "MiembroDelComite";

    /// <summary>Rol de realm de los tipos de usuario internos personalizados (HU-76, D-A7-08).</summary>
    public const string RolPersonalInterno = "PersonalInterno";

    /// <summary>Rol de servicio interno entre microservicios (Equal a Integracion en políticas de eventos).</summary>
    public const string RolServicioInterno = "ServicioInterno";

    /// <summary>Rol del Administrador financiero (bloqueado en rúbricas, CA-77.8).</summary>
    public const string RolAdministradorFinanciero = "AdministradorFinanciero";

    /// <summary>Política: Coordinador de programa con verificación en dos pasos (D-A2-06).</summary>
    public const string PoliticaCoordinadorDelPrograma = "CoordinadorDelPrograma";

    /// <summary>
    /// Política: Coordinador responsable o Jefatura activa del comité, con verificación en dos pasos (HU-23
    /// CA-23.5, RD-99). El alcance real por programa lo verifica el manejador con <c>ResolutorDeDecisor</c>.
    /// </summary>
    public const string PoliticaCoordinadorOJefaturaDelComite = "CoordinadorOJefaturaDelComite";

    /// <summary>Política: Miembro del comité evaluador con verificación en dos pasos (HU-17, D-A2-06).</summary>
    public const string PoliticaEvaluadorDelComite = "EvaluadorDelComite";

    /// <summary>
    /// Política de los endpoints de integración de Área 3/4 (HU-24 RD-107): rol <c>Integracion</c> para las
    /// llamadas servicio a servicio, o Coordinador con verificación en dos pasos para administración y pruebas E2E.
    /// </summary>
    public const string PoliticaIntegracionDeEventos = "IntegracionDeEventos";

    /// <summary>
    /// Política de los documentos de auditoría (Tarea 5.3, §7.1): JWT M2M de rol Integracion y audiencia de
    /// Evaluación; si se configura EVALUACION_AUDITORIA_CLIENT_ID exige también el claim azp.
    /// </summary>
    public const string PoliticaAuditoriaInterna = "AuditoriaInterna";
}
