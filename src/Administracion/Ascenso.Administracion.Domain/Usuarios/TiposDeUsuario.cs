using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Usuarios;

/// <summary>
/// Catálogo definitivo y congelado de los 39 permisos del personal (D-A7-08; docs/acuerdos/contratos-interareas-areas6-7.md §6
/// y docs/ddd/area-7/07-agregado-tipo-de-usuario.md §2). Agregar una operación es un cambio de código; asignarla es configuración.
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

    /// <summary>La lista fija completa. Agregar una operación es un cambio de código; asignarla es configuración.</summary>
    public static IReadOnlySet<string> Todos { get; } = typeof(Permisos)
        .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
        .Where(f => f.IsLiteral && f.FieldType == typeof(string))
        .Select(f => (string)f.GetRawConstantValue()!)
        .ToHashSet(StringComparer.Ordinal);
}

/// <summary>
/// Tipo de usuario interno con sus permisos (HU-76; docs/ddd/area-7/07-agregado-tipo-de-usuario.md). La Dirección
/// edita los permisos de cualquier tipo y crea tipos nuevos; los cuatro base no se eliminan porque los demás servicios
/// los reconocen por su rol de Keycloak.
/// <para>Invariantes: I-T1 sin permisos incompatibles · I-T2 la Dirección conserva GestionarUsuarios y
/// GestionarTiposDeUsuario · I-T3 no se elimina con usuarios activos (lo cuenta el caso de uso) · I-T5 Postulante y
/// Becario no son tipos · RN-12 todo tipo interno exige segundo factor, sin forma de cambiarlo.</para>
/// </summary>
public sealed class TipoDeUsuario : RaizDeAgregado
{
    public const string Coordinador = nameof(Coordinador);
    public const string MiembroDelComite = nameof(MiembroDelComite);
    public const string AdministradorFinanciero = nameof(AdministradorFinanciero);
    public const string Direccion = nameof(Direccion);

    /// <summary>Rol del realm que reciben los usuarios de un tipo creado por la Dirección (los base tienen el suyo).</summary>
    public const string RolPersonalInterno = "PersonalInterno";

    public const int LongitudMaximaDelNombre = 60;

    /// <summary>Roles fijos de las personas externas: no son tipos editables (FA-5).</summary>
    public static IReadOnlySet<string> RolesExternos { get; } =
        new HashSet<string>(new[] { "Postulante", "Becario", "BecarioA" }, StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> CodigosBase = new(StringComparer.Ordinal)
        { Coordinador, MiembroDelComite, AdministradorFinanciero, Direccion };

    private static readonly string[] ProtegidosDeDireccion = { Usuarios.Permisos.GestionarUsuarios, Usuarios.Permisos.GestionarTiposDeUsuario };

    private TipoDeUsuario() { } // EF Core

    /// <summary>Identificador estable sacado del nombre (p. ej. "AsistenteDePrograma"); es lo que guarda cada usuario.</summary>
    public string Codigo { get; private set; } = string.Empty;
    public string Nombre { get; private set; } = string.Empty;
    public bool EsBase { get; private set; }
    private List<string> _permisos = new();
    public IReadOnlySet<string> Permisos => _permisos.ToHashSet(StringComparer.Ordinal);
    public bool Eliminado { get; private set; }
    public DateTimeOffset? EliminadoEn { get; private set; }

    /// <summary>RN-12: siempre verdadero para un tipo interno; no existe un método para cambiarlo.</summary>
    public bool RequiereSegundoFactor => true;

    public bool EsDireccion => Codigo == Direccion;

    /// <summary>Un evaluador externo solo puede tener un tipo que únicamente evalúa (HU-75 FA-2, I-U5).</summary>
    public bool EsDeComite => _permisos.Count > 0 &&
        _permisos.All(p => p is Usuarios.Permisos.EvaluarPostulaciones or Usuarios.Permisos.VerDatosSocioeconomicos);

    /// <summary>Rol de Keycloak de los usuarios de este tipo.</summary>
    public string RolDelRealm => RolDelRealmPara(Codigo);

    public static string RolDelRealmPara(string codigo) => CodigosBase.Contains(codigo) ? codigo : RolPersonalInterno;

    /// <summary>Los cuatro tipos base con los permisos de la lista fija (semilla de la base y de las pruebas).</summary>
    public static IReadOnlyList<TipoDeUsuario> Base => new[]
    {
        DeBase(Coordinador, "Coordinador de programa",
            Usuarios.Permisos.VerificarPostulaciones, Usuarios.Permisos.AnularResultadoNoElegible,
            Usuarios.Permisos.PublicarConvocatorias, Usuarios.Permisos.ConformarComite, Usuarios.Permisos.ConfigurarRubrica,
            Usuarios.Permisos.AsignarEvaluadores, Usuarios.Permisos.CerrarRevision, Usuarios.Permisos.EmitirRanking,
            Usuarios.Permisos.ResolverCasosLimite, Usuarios.Permisos.ConfigurarProgramas, Usuarios.Permisos.EmitirOfertas,
            Usuarios.Permisos.RevisarCompromisos, Usuarios.Permisos.SuspenderBecas, Usuarios.Permisos.RevocarBecas,
            Usuarios.Permisos.EvaluarPermanencia, Usuarios.Permisos.EvaluarRenovaciones, Usuarios.Permisos.EvaluarPausas,
            Usuarios.Permisos.ResponderConsultas, Usuarios.Permisos.ConfigurarComunicacionesDelPrograma,
            Usuarios.Permisos.ConsultarBitacora, Usuarios.Permisos.VerDatosSocioeconomicos,
            Usuarios.Permisos.DeclararConflictoDeInteres),
        DeBase(MiembroDelComite, "Miembro del comité evaluador",
            Usuarios.Permisos.EvaluarPostulaciones, Usuarios.Permisos.VerDatosSocioeconomicos),
        DeBase(AdministradorFinanciero, "Administrador financiero",
            Usuarios.Permisos.ProgramarDesembolsos, Usuarios.Permisos.ConfirmarDesembolsos,
            Usuarios.Permisos.RegistrarIncidenciasDeDesembolso, Usuarios.Permisos.ModificarDatosDePago,
            Usuarios.Permisos.ResponderConsultas, Usuarios.Permisos.ExportarParaAuditoria, Usuarios.Permisos.ExportarReportes),
        DeBase(Direccion, "Dirección",
            Usuarios.Permisos.RegistrarProgramas, Usuarios.Permisos.AprobarProgramas,
            Usuarios.Permisos.RegistrarDonantesYAportes, Usuarios.Permisos.RegistrarConvenios,
            Usuarios.Permisos.ConfigurarComunicacionesDelPrograma, Usuarios.Permisos.GenerarReporteDeImpacto,
            Usuarios.Permisos.VerConsolidadoInstitucional, Usuarios.Permisos.ConsultarBitacora,
            Usuarios.Permisos.ExportarParaAuditoria, Usuarios.Permisos.ExportarReportes, Usuarios.Permisos.GestionarUsuarios,
            Usuarios.Permisos.GestionarTiposDeUsuario, Usuarios.Permisos.GestionarCalendario,
            Usuarios.Permisos.VerPanelDeIndicadores, Usuarios.Permisos.DeclararConflictoDeInteres)
    };

    /// <summary>
    /// Tipo nuevo de la Dirección (FA-2). Que el nombre no esté en uso lo comprueba el caso de uso con el código.
    /// </summary>
    public static Result<TipoDeUsuario> Crear(string? nombre, IEnumerable<string>? permisos, DateTimeOffset ahora)
    {
        var limpio = string.Join(' ', (nombre ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        if (limpio.Length is 0 or > LongitudMaximaDelNombre)
            return TiposDeUsuarioErrors.NombreRequerido;
        var codigo = CodigoPara(limpio);
        if (codigo.Length == 0)
            return TiposDeUsuarioErrors.NombreRequerido;
        if (RolesExternos.Contains(codigo) || codigo == RolPersonalInterno)
            return TiposDeUsuarioErrors.RolExternoNoEditable;

        var validos = Validar(codigo, permisos);
        if (validos.EsFallo) return validos.Error;

        var tipo = new TipoDeUsuario { Codigo = codigo, Nombre = limpio, _permisos = Ordenar(validos.Valor) };
        tipo.Registrar(new TipoDeUsuarioCreado(codigo, limpio, tipo._permisos.ToList(), ahora));
        return tipo;
    }

    /// <summary>
    /// Comprueba un conjunto de permisos para este tipo sin cambiar nada: lo usa la vista previa antes de confirmar.
    /// </summary>
    public Result<IReadOnlySet<string>> ValidarPermisos(IEnumerable<string>? permisos) => Validar(Codigo, permisos);

    /// <summary>Cambia los permisos con la lista anterior y la nueva en el evento (CA-76.5); rige desde la siguiente operación.</summary>
    public Result CambiarPermisos(IEnumerable<string>? nuevos, DateTimeOffset ahora)
    {
        if (Eliminado) return UsuariosErrors.TipoNoEncontrado;
        var validos = Validar(Codigo, nuevos);
        if (validos.EsFallo) return validos.Error;
        if (validos.Valor.SetEquals(_permisos))
            return TiposDeUsuarioErrors.SinCambios;

        var anteriores = _permisos.ToList();
        _permisos = Ordenar(validos.Valor);
        Registrar(new PermisosDeTipoCambiados(Codigo, anteriores, _permisos.ToList(), ahora));
        return Result.Exito();
    }

    /// <summary>
    /// Elimina un tipo creado por la Dirección que no tiene usuarios activos (FA-3, CA-76.3). Queda archivado para que
    /// el historial de los usuarios desactivados siga apuntando a él.
    /// </summary>
    public Result Eliminar(int usuariosActivos, DateTimeOffset ahora)
    {
        if (Eliminado) return UsuariosErrors.TipoNoEncontrado;
        if (EsBase) return TiposDeUsuarioErrors.TipoBaseNoSeElimina;
        if (usuariosActivos > 0) return TiposDeUsuarioErrors.TipoEnUso(usuariosActivos);

        Eliminado = true;
        EliminadoEn = ahora;
        Registrar(new TipoDeUsuarioEliminado(Codigo, ahora));
        return Result.Exito();
    }

    /// <summary>"Asistente de programa" → "AsistenteDePrograma": sin tildes ni signos, cada palabra con mayúscula.</summary>
    public static string CodigoPara(string nombre)
    {
        var sinTildes = new string(nombre.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
            .ToArray());
        var palabras = System.Text.RegularExpressions.Regex.Split(sinTildes, "[^A-Za-z0-9]+").Where(p => p.Length > 0);
        return string.Concat(palabras.Select(p => char.ToUpperInvariant(p[0]) + p[1..]));
    }

    private static Result<IReadOnlySet<string>> Validar(string codigo, IEnumerable<string>? permisos)
    {
        var conjunto = (permisos ?? Array.Empty<string>()).Select(p => p?.Trim() ?? string.Empty).ToHashSet(StringComparer.Ordinal);
        if (conjunto.Count == 0)
            return TiposDeUsuarioErrors.SinPermisos;
        var desconocidos = conjunto.Where(p => !Usuarios.Permisos.Todos.Contains(p)).Order().ToList();
        if (desconocidos.Count > 0)
            return TiposDeUsuarioErrors.PermisosDesconocidos(desconocidos);
        var choques = CatalogoDeIncompatibilidades.Choques(conjunto);
        if (choques.Count > 0)
            return TiposDeUsuarioErrors.PermisosIncompatibles(choques);
        if (codigo == Direccion && ProtegidosDeDireccion.Any(p => !conjunto.Contains(p)))
            return TiposDeUsuarioErrors.PermisosProtegidosDeDireccion;
        return Result.Exito<IReadOnlySet<string>>(conjunto);
    }

    private static List<string> Ordenar(IEnumerable<string> permisos) => permisos.Order(StringComparer.Ordinal).ToList();

    private static TipoDeUsuario DeBase(string codigo, string nombre, params string[] permisos) =>
        new() { Codigo = codigo, Nombre = nombre, EsBase = true, _permisos = Ordenar(permisos) };
}

/// <summary>Pares de permisos que no pueden convivir en un tipo (RD-24; docs/ddd/area-7/07 §3 y D-A7-04).</summary>
public static class CatalogoDeIncompatibilidades
{
    public static IReadOnlyList<(string A, string B)> Pares { get; } = new[]
    {
        (Permisos.ConfigurarRubrica, Permisos.ProgramarDesembolsos),
        (Permisos.ConfigurarRubrica, Permisos.ConfirmarDesembolsos),
        (Permisos.EvaluarPostulaciones, Permisos.EmitirRanking)
    };

    /// <summary>Todos los pares incompatibles que contiene el conjunto, para indicar cuáles chocan (FA-1).</summary>
    public static IReadOnlyList<(string A, string B)> Choques(IReadOnlySet<string> permisos) =>
        Pares.Where(par => permisos.Contains(par.A) && permisos.Contains(par.B)).ToList();

    /// <summary>El primer par incompatible que contiene el conjunto, si hay alguno.</summary>
    public static (string A, string B)? PrimerChoque(IReadOnlySet<string> permisos) =>
        Choques(permisos) is { Count: > 0 } choques ? choques[0] : null;
}
