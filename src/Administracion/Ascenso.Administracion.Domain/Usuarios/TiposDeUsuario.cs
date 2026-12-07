namespace Ascenso.Administracion.Domain.Usuarios;

/// <summary>
/// Permisos de la lista fija (docs/ddd/area-7/07-agregado-tipo-de-usuario.md §2). Los de las Áreas 1 a 5 son la
/// propuesta del modelo hasta que cada área los confirme.
/// </summary>
public static class Permisos
{
    public const string VerificarPostulaciones = nameof(VerificarPostulaciones);
    public const string AnularResultadoNoElegible = nameof(AnularResultadoNoElegible);
    public const string PublicarConvocatorias = nameof(PublicarConvocatorias);
    public const string ConformarComite = nameof(ConformarComite);
    public const string ConfigurarRubrica = nameof(ConfigurarRubrica);
    public const string AsignarEvaluadores = nameof(AsignarEvaluadores);
    public const string CerrarRevision = nameof(CerrarRevision);
    public const string EmitirRanking = nameof(EmitirRanking);
    public const string ResolverCasosLimite = nameof(ResolverCasosLimite);
    public const string EvaluarPostulaciones = nameof(EvaluarPostulaciones);
    public const string RegistrarProgramas = nameof(RegistrarProgramas);
    public const string AprobarProgramas = nameof(AprobarProgramas);
    public const string RegistrarDonantesYAportes = nameof(RegistrarDonantesYAportes);
    public const string RegistrarConvenios = nameof(RegistrarConvenios);
    public const string ConfigurarProgramas = nameof(ConfigurarProgramas);
    public const string EmitirOfertas = nameof(EmitirOfertas);
    public const string RevisarCompromisos = nameof(RevisarCompromisos);
    public const string ProgramarDesembolsos = nameof(ProgramarDesembolsos);
    public const string ConfirmarDesembolsos = nameof(ConfirmarDesembolsos);
    public const string RegistrarIncidenciasDeDesembolso = nameof(RegistrarIncidenciasDeDesembolso);
    public const string ModificarDatosDePago = nameof(ModificarDatosDePago);
    public const string SuspenderBecas = nameof(SuspenderBecas);
    public const string RevocarBecas = nameof(RevocarBecas);
    public const string EvaluarPermanencia = nameof(EvaluarPermanencia);
    public const string EvaluarRenovaciones = nameof(EvaluarRenovaciones);
    public const string EvaluarPausas = nameof(EvaluarPausas);
    public const string ResponderConsultas = nameof(ResponderConsultas);
    public const string ConfigurarComunicacionesDelPrograma = nameof(ConfigurarComunicacionesDelPrograma);
    public const string GenerarReporteDeImpacto = nameof(GenerarReporteDeImpacto);
    public const string VerConsolidadoInstitucional = nameof(VerConsolidadoInstitucional);
    public const string ConsultarBitacora = nameof(ConsultarBitacora);
    public const string ExportarParaAuditoria = nameof(ExportarParaAuditoria);
    public const string ExportarReportes = nameof(ExportarReportes);
    public const string GestionarUsuarios = nameof(GestionarUsuarios);
    public const string GestionarTiposDeUsuario = nameof(GestionarTiposDeUsuario);
    public const string GestionarCalendario = nameof(GestionarCalendario);
    public const string VerPanelDeIndicadores = nameof(VerPanelDeIndicadores);
    public const string VerDatosSocioeconomicos = nameof(VerDatosSocioeconomicos);
    public const string DeclararConflictoDeInteres = nameof(DeclararConflictoDeInteres);
}

/// <summary>
/// Tipo de usuario interno con sus permisos. Su código es también el rol del realm de Keycloak que leen hoy los
/// demás servicios. La HU-76 permitirá a la Dirección crear y editar tipos; por ahora existen los cuatro base.
/// </summary>
public sealed record TipoDeUsuario(string Codigo, string Nombre, IReadOnlySet<string> Permisos)
{
    public const string Coordinador = nameof(Coordinador);
    public const string MiembroDelComite = nameof(MiembroDelComite);
    public const string AdministradorFinanciero = nameof(AdministradorFinanciero);
    public const string Direccion = nameof(Direccion);

    public bool EsDireccion => Codigo == Direccion;

    /// <summary>Un evaluador externo solo puede tener un tipo que únicamente evalúa (HU-75 FA-2, I-U5).</summary>
    public bool EsDeComite => Permisos.All(p => p is Usuarios.Permisos.EvaluarPostulaciones or Usuarios.Permisos.VerDatosSocioeconomicos);

    /// <summary>Los cuatro tipos base con los permisos de la lista fija.</summary>
    public static IReadOnlyList<TipoDeUsuario> Base { get; } = new[]
    {
        new TipoDeUsuario(Coordinador, "Coordinador de programa", Conjunto(
            Usuarios.Permisos.VerificarPostulaciones, Usuarios.Permisos.AnularResultadoNoElegible,
            Usuarios.Permisos.PublicarConvocatorias, Usuarios.Permisos.ConformarComite, Usuarios.Permisos.ConfigurarRubrica,
            Usuarios.Permisos.AsignarEvaluadores, Usuarios.Permisos.CerrarRevision, Usuarios.Permisos.EmitirRanking,
            Usuarios.Permisos.ResolverCasosLimite, Usuarios.Permisos.ConfigurarProgramas, Usuarios.Permisos.EmitirOfertas,
            Usuarios.Permisos.RevisarCompromisos, Usuarios.Permisos.SuspenderBecas, Usuarios.Permisos.RevocarBecas,
            Usuarios.Permisos.EvaluarPermanencia, Usuarios.Permisos.EvaluarRenovaciones, Usuarios.Permisos.EvaluarPausas,
            Usuarios.Permisos.ResponderConsultas, Usuarios.Permisos.ConfigurarComunicacionesDelPrograma,
            Usuarios.Permisos.ConsultarBitacora, Usuarios.Permisos.VerDatosSocioeconomicos,
            Usuarios.Permisos.DeclararConflictoDeInteres)),
        new TipoDeUsuario(MiembroDelComite, "Miembro del comité evaluador", Conjunto(
            Usuarios.Permisos.EvaluarPostulaciones, Usuarios.Permisos.VerDatosSocioeconomicos)),
        new TipoDeUsuario(AdministradorFinanciero, "Administrador financiero", Conjunto(
            Usuarios.Permisos.ProgramarDesembolsos, Usuarios.Permisos.ConfirmarDesembolsos,
            Usuarios.Permisos.RegistrarIncidenciasDeDesembolso, Usuarios.Permisos.ModificarDatosDePago,
            Usuarios.Permisos.ResponderConsultas, Usuarios.Permisos.ExportarParaAuditoria, Usuarios.Permisos.ExportarReportes)),
        new TipoDeUsuario(Direccion, "Dirección", Conjunto(
            Usuarios.Permisos.RegistrarProgramas, Usuarios.Permisos.AprobarProgramas,
            Usuarios.Permisos.RegistrarDonantesYAportes, Usuarios.Permisos.RegistrarConvenios,
            Usuarios.Permisos.ConfigurarComunicacionesDelPrograma, Usuarios.Permisos.GenerarReporteDeImpacto,
            Usuarios.Permisos.VerConsolidadoInstitucional, Usuarios.Permisos.ConsultarBitacora,
            Usuarios.Permisos.ExportarParaAuditoria, Usuarios.Permisos.ExportarReportes, Usuarios.Permisos.GestionarUsuarios,
            Usuarios.Permisos.GestionarTiposDeUsuario, Usuarios.Permisos.GestionarCalendario,
            Usuarios.Permisos.VerPanelDeIndicadores, Usuarios.Permisos.DeclararConflictoDeInteres))
    };

    private static IReadOnlySet<string> Conjunto(params string[] permisos) => new HashSet<string>(permisos, StringComparer.Ordinal);
}

/// <summary>Pares de permisos que no pueden convivir en un tipo (RD-24; docs/ddd/area-7/07 §3).</summary>
public static class CatalogoDeIncompatibilidades
{
    public static IReadOnlyList<(string A, string B)> Pares { get; } = new[]
    {
        (Permisos.ConfigurarRubrica, Permisos.ProgramarDesembolsos),
        (Permisos.ConfigurarRubrica, Permisos.ConfirmarDesembolsos),
        (Permisos.EvaluarPostulaciones, Permisos.EmitirRanking)
    };

    /// <summary>El primer par incompatible que contiene el conjunto, si hay alguno.</summary>
    public static (string A, string B)? PrimerChoque(IReadOnlySet<string> permisos) =>
        Pares.Where(par => permisos.Contains(par.A) && permisos.Contains(par.B))
            .Select(par => ((string, string)?)par)
            .FirstOrDefault();
}
