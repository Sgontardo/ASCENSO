using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Evaluaciones;

/// <summary>
/// Revisión de una postulación por un evaluador: un agregado por par postulación–evaluador
/// (docs/ddd/area-2/08-agregado-evaluacion.md).
/// <para>
/// HU-14: anulación por desactivación del miembro (CA-14.4). HU-16: nace Asignada con <see cref="Asignar"/>.
/// HU-17: declaración de conflicto de interés antes de ver el expediente. HU-18: borrador y envío con el puntaje.
/// </para>
/// </summary>
public sealed class Evaluacion : RaizDeAgregado
{
    private readonly List<NotaDeCriterio> _notas = new();

    private Evaluacion() { } // EF Core

    private Evaluacion(
        EvaluacionId id, CicloId cicloId, ProgramaId programaId, PostulacionId postulacionId,
        PostulanteId postulanteId, UsuarioId evaluadorId, EstadoEvaluacion estado)
    {
        Id = id;
        CicloId = cicloId;
        ProgramaId = programaId;
        PostulacionId = postulacionId;
        PostulanteId = postulanteId;
        EvaluadorId = evaluadorId;
        Estado = estado;
    }

    public EvaluacionId Id { get; private set; }
    public CicloId CicloId { get; private set; }
    public ProgramaId ProgramaId { get; private set; }
    public PostulacionId PostulacionId { get; private set; }

    /// <summary>Postulante de la postulación: excluye a los evaluadores con conflicto declarado con él (RD-52).</summary>
    public PostulanteId PostulanteId { get; private set; }
    public UsuarioId EvaluadorId { get; private set; }
    public EstadoEvaluacion Estado { get; private set; }
    public MotivoDeAnulacion? MotivoDeAnulacion { get; private set; }
    public DateTimeOffset? AnuladaEn { get; private set; }

    /// <summary>Momento de la asignación (HU-16); null en evaluaciones restauradas sin ella.</summary>
    public DateTimeOffset? AsignadaEn { get; private set; }

    /// <summary>Distingue la evaluación adicional solicitada por el Coordinador (HU-22) de una ordinaria de HU-16.</summary>
    public bool EsAdicional { get; private set; }

    /// <summary>
    /// Fecha límite propia de una evaluación adicional (HU-22, RD-91): obligatoria y futura en las adicionales y
    /// nula en las ordinarias. No cambia la fecha límite de revisión del ciclo.
    /// </summary>
    public FechaLimite? FechaLimiteAdicional { get; private set; }

    /// <summary>
    /// Marca técnica de la alerta única de vencimiento de una adicional (HU-22 FA-4, RD-94). No es un estado de
    /// negocio: la evaluación conserva Asignada o En borrador.
    /// </summary>
    public DateTimeOffset? VencimientoNotificadoEn { get; private set; }

    /// <summary>Declaración de conflicto de interés del evaluador; null mientras no declare (HU-17).</summary>
    public DeclaracionDeConflicto? Declaracion { get; private set; }

    /// <summary>Puntuación y comentario por criterio: el borrador (HU-18 FA-1) o lo enviado.</summary>
    public IReadOnlyList<NotaDeCriterio> Notas => _notas.AsReadOnly();

    /// <summary>Puntaje del evaluador, calculado al enviar (CA-18.1); null mientras no se envíe.</summary>
    public Puntaje? Puntaje { get; private set; }

    /// <summary>Último guardado del borrador (RD-65). Cambia la fila raíz en cada guardado (y su xmin).</summary>
    public DateTimeOffset? BorradorGuardadoEn { get; private set; }

    /// <summary>Momento del envío; desde entonces la evaluación no se modifica (CA-18.5).</summary>
    public DateTimeOffset? EnviadaEn { get; private set; }

    /// <summary>Una evaluación Anulada no cuenta para el mínimo ni para el consolidado (RD-07).</summary>
    public bool EsValida => Estado != EstadoEvaluacion.Anulada;

    /// <summary>
    /// El evaluador puede ver el expediente y la rúbrica: declaró sin conflicto y su evaluación no está Anulada
    /// (RN-02, CA-17.1).
    /// </summary>
    public bool PuedeVerExpediente => PuedeVerExpedienteCon(Estado, Declaracion?.TieneConflicto);

    /// <summary>La misma regla de <see cref="PuedeVerExpediente"/> para el lado de lectura (CQRS), sin cargar el agregado.</summary>
    public static bool PuedeVerExpedienteCon(EstadoEvaluacion estado, bool? tieneConflicto) =>
        tieneConflicto == false && estado != EstadoEvaluacion.Anulada;

    /// <summary>
    /// Fábrica (HU-16 paso 7): una evaluación Asignada por par postulación–evaluador, con
    /// <see cref="EvaluadorAsignado"/> para la bitácora y la notificación con la fecha límite de revisión.
    /// Las reglas de quién puede asignarse viven en <see cref="ServicioDeAsignacion"/>.
    /// </summary>
    public static Evaluacion Asignar(
        CicloId cicloId, ProgramaId programaId, PostulacionId postulacionId, PostulanteId postulanteId,
        UsuarioId evaluadorId, FechaLimite fechaLimite, DateTimeOffset ahora, Guid? loteId = null)
    {
        var evaluacion = new Evaluacion(EvaluacionId.Nuevo(), cicloId, programaId, postulacionId, postulanteId,
            evaluadorId, EstadoEvaluacion.Asignada) { AsignadaEn = ahora };

        evaluacion.Registrar(new EvaluadorAsignado(
            evaluacion.Id, programaId, cicloId, postulacionId, evaluadorId, fechaLimite.Valor, ahora)
        {
            LoteId = loteId
        });
        return evaluacion;
    }

    /// <summary>
    /// Fábrica (HU-22 pasos 2 y 3, RD-91): una evaluación adicional nace Asignada con su fecha límite propia y
    /// registra <see cref="EvaluacionAdicionalSolicitada"/>, no <see cref="EvaluadorAsignado"/>. No abre ni altera el
    /// periodo de revisión del ciclo. Las reglas de quién puede asignarse viven en <see cref="ServicioDeAsignacion"/>.
    /// </summary>
    public static Evaluacion AsignarAdicional(
        CicloId cicloId, ProgramaId programaId, PostulacionId postulacionId, PostulanteId postulanteId,
        UsuarioId evaluadorId, FechaLimite fechaLimite, DateTimeOffset ahora)
    {
        var evaluacion = new Evaluacion(EvaluacionId.Nuevo(), cicloId, programaId, postulacionId, postulanteId,
            evaluadorId, EstadoEvaluacion.Asignada)
        {
            AsignadaEn = ahora,
            EsAdicional = true,
            FechaLimiteAdicional = fechaLimite
        };

        evaluacion.Registrar(new EvaluacionAdicionalSolicitada(
            evaluacion.Id, programaId, cicloId, postulacionId, evaluadorId, fechaLimite.Valor, ahora));
        return evaluacion;
    }

    /// <summary>
    /// Crea una evaluación en un estado dado, sin eventos. Solo para pruebas y carga de datos mientras no
    /// existan los métodos de las HU-17 y HU-18 (p. ej. una Anulada por <see cref="Evaluaciones.MotivoDeAnulacion.Conflicto"/>).
    /// </summary>
    internal static Evaluacion Restaurar(
        EvaluacionId id, CicloId cicloId, ProgramaId programaId, PostulacionId postulacionId,
        UsuarioId evaluadorId, EstadoEvaluacion estado,
        PostulanteId postulanteId = default, MotivoDeAnulacion? motivoDeAnulacion = null,
        DeclaracionDeConflicto? declaracion = null, IReadOnlyCollection<NotaDeCriterio>? notas = null,
        bool esAdicional = false, FechaLimite? fechaLimiteAdicional = null,
        DateTimeOffset? vencimientoNotificadoEn = null, decimal? puntaje = null)
    {
        var evaluacion = new Evaluacion(id, cicloId, programaId, postulacionId, postulanteId, evaluadorId, estado)
        {
            MotivoDeAnulacion = motivoDeAnulacion,
            Declaracion = declaracion,
            EsAdicional = esAdicional,
            FechaLimiteAdicional = fechaLimiteAdicional,
            VencimientoNotificadoEn = vencimientoNotificadoEn,
            Puntaje = puntaje is { } valor ? Puntaje.Crear(valor).Valor : null
        };
        if (notas is not null)
            evaluacion._notas.AddRange(notas);
        return evaluacion;
    }

    /// <summary>
    /// El evaluador declara que no tiene conflicto con el postulante (HU-17 pasos 3 y 4, CA-17.2). Anulada →
    /// <see cref="EvaluacionErrors.Anulada"/> (RD-58); revisión cerrada → <see cref="EvaluacionErrors.RevisionCerrada"/>
    /// (FA-5); ya declarada → nada (RD-57). La fecha límite vencida no lo impide (RD-62).
    /// </summary>
    public Result DeclararSinConflicto(PeriodoDeRevision periodo, DateTimeOffset ahora)
    {
        var admite = AdmiteDeclaracion(periodo, ahora);
        if (admite.EsFallo)
            return admite;

        if (Declaracion is not null)
            return Result.Exito();

        Declaracion = DeclaracionDeConflicto.SinConflicto(ahora);
        Registrar(new DeclaracionSinConflictoRegistrada(Id, ProgramaId, CicloId, PostulacionId, EvaluadorId, ahora));
        return Result.Exito();
    }

    /// <summary>
    /// El evaluador declara conflicto de interés (HU-17 FA-1, CA-17.3), también con la evaluación En borrador o
    /// Enviada (FA-2, CA-17.4): queda Anulada con motivo <see cref="Evaluaciones.MotivoDeAnulacion.Conflicto"/>, ya
    /// no puede ver el expediente y deja de contar para el mínimo y el consolidado (RD-07). Es definitiva (RD-58).
    /// </summary>
    public Result DeclararConflicto(
        CausaDeConflicto causa, Justificacion explicacion, PeriodoDeRevision periodo, DateTimeOffset ahora)
    {
        var admite = AdmiteDeclaracion(periodo, ahora);
        if (admite.EsFallo)
            return admite;

        Declaracion = DeclaracionDeConflicto.ConConflicto(causa, explicacion, ahora);
        Estado = EstadoEvaluacion.Anulada;
        MotivoDeAnulacion = Evaluaciones.MotivoDeAnulacion.Conflicto;
        AnuladaEn = ahora;

        Registrar(new ConflictoDeInteresDeclarado(
            Id, ProgramaId, CicloId, PostulacionId, PostulanteId, EvaluadorId, causa, explicacion.Texto, ahora));
        Registrar(new EvaluacionAnulada(
            Id, ProgramaId, PostulacionId, EvaluadorId, Evaluaciones.MotivoDeAnulacion.Conflicto, ahora));
        return Result.Exito();
    }

    /// <summary>
    /// Ninguna declaración sobre una Anulada (RD-58) ni sobre una adicional ya Enviada (RD-91). Con la revisión
    /// cerrada, solo una adicional vigente puede declarar; la fecha límite propia vencida la rechaza (FA-5, RD-91).
    /// </summary>
    private Result AdmiteDeclaracion(PeriodoDeRevision periodo, DateTimeOffset ahora)
    {
        if (Estado == EstadoEvaluacion.Anulada)
            return EvaluacionErrors.Anulada;
        if (EsAdicional)
        {
            if (Estado == EstadoEvaluacion.Enviada)
                return EvaluacionErrors.YaEnviada;
            return EstaVigente(ahora) ? Result.Exito() : EvaluacionErrors.AdicionalVencida;
        }
        if (periodo.EstaCerrado)
            return EvaluacionErrors.RevisionCerrada;
        return Result.Exito();
    }

    /// <summary>Vigencia de la fecha límite propia de una adicional; una ordinaria no la tiene.</summary>
    private bool EstaVigente(DateTimeOffset ahora) =>
        !EsAdicional || FechaLimiteAdicional is { } limite && limite.EstaVigente(ahora);

    /// <summary>
    /// Guarda lo ingresado sin exigir completitud (HU-18 FA-1): reemplaza el borrador anterior (RD-65) y deja la
    /// evaluación En borrador. Toda puntuación ingresada debe estar en el rango de su criterio (RD-64). No registra
    /// eventos: el borrador no es una decisión y no va a la bitácora del negocio.
    /// </summary>
    public Result GuardarBorrador(
        IReadOnlyCollection<NotaDeCriterio> notas, Rubrica rubrica, PeriodoDeRevision periodo, DateTimeOffset ahora)
    {
        var admite = AdmiteRegistrarNotas(periodo, ahora);
        if (admite.EsFallo)
            return admite;

        var verificacion = rubrica.VerificarNotas(notas, exigirCompletas: false);
        if (verificacion.EsFallo)
            return verificacion;

        ReemplazarNotas(notas);
        Estado = EstadoEvaluacion.EnBorrador;
        BorradorGuardadoEn = ahora;
        return Result.Exito();
    }

    /// <summary>
    /// Envía la evaluación (HU-18 pasos 5 a 8): exige todos los criterios puntuados en su rango y comentados (FA-2,
    /// FA-3), calcula el puntaje (CA-18.1), la deja Enviada e inmodificable (CA-18.5) y registra
    /// <see cref="EvaluacionEnviada"/> sin las notas (RD-69). Si algo falla, no cambia nada (RD-66).
    /// </summary>
    public Result Enviar(
        IReadOnlyCollection<NotaDeCriterio> notas, Rubrica rubrica, PeriodoDeRevision periodo, DateTimeOffset ahora)
    {
        var admite = AdmiteRegistrarNotas(periodo, ahora);
        if (admite.EsFallo)
            return admite;

        var verificacion = rubrica.VerificarNotas(notas, exigirCompletas: true);
        if (verificacion.EsFallo)
            return verificacion;

        ReemplazarNotas(notas);
        Puntaje = rubrica.CalcularPuntaje(notas);
        Estado = EstadoEvaluacion.Enviada;
        EnviadaEn = ahora;

        Registrar(new EvaluacionEnviada(Id, ProgramaId, CicloId, PostulacionId, EvaluadorId, Puntaje.Valor, ahora));
        return Result.Exito();
    }

    /// <summary>
    /// Anulada (FA-6), Enviada (FA-5, CA-18.5), sin declaración sin conflicto (RD-63) o con la revisión no abierta
    /// (FA-4) no se guarda ni se envía. La fecha límite de revisión vencida no lo impide (RD-68). Una adicional
    /// sustituye la revisión abierta por su fecha límite propia vigente y se rechaza al vencer (RD-91).
    /// </summary>
    private Result AdmiteRegistrarNotas(PeriodoDeRevision periodo, DateTimeOffset ahora)
    {
        if (Estado == EstadoEvaluacion.Anulada)
            return EvaluacionErrors.Anulada;
        if (Estado == EstadoEvaluacion.Enviada)
            return EvaluacionErrors.YaEnviada;
        if (!PuedeVerExpediente)
            return EvaluacionErrors.DeclaracionPendienteParaEvaluar;
        if (EsAdicional)
            return EstaVigente(ahora) ? Result.Exito() : EvaluacionErrors.AdicionalVencida;
        if (!periodo.EstaAbierto)
            return EvaluacionErrors.RevisionCerradaParaEvaluar;
        return Result.Exito();
    }

    private void ReemplazarNotas(IEnumerable<NotaDeCriterio> notas)
    {
        _notas.Clear();
        _notas.AddRange(notas);
    }

    /// <summary>
    /// Anula la evaluación porque su evaluador fue desactivado del comité (HU-14 FA-3, CA-14.4, RD-39).
    /// Solo aplica a evaluaciones Asignadas o En borrador; las Enviadas se conservan.
    /// </summary>
    public Result AnularPorDesactivacionDelMiembro(DateTimeOffset ahora)
    {
        if (Estado is not (EstadoEvaluacion.Asignada or EstadoEvaluacion.EnBorrador))
            return EvaluacionErrors.TransicionNoPermitida;

        Estado = EstadoEvaluacion.Anulada;
        MotivoDeAnulacion = Evaluaciones.MotivoDeAnulacion.MiembroDesactivado;
        AnuladaEn = ahora;

        Registrar(new EvaluacionAnulada(
            Id, ProgramaId, PostulacionId, EvaluadorId, Evaluaciones.MotivoDeAnulacion.MiembroDesactivado, ahora));
        return Result.Exito();
    }

    /// <summary>
    /// Registra una sola vez la alerta de vencimiento de una adicional que sigue Asignada o En borrador
    /// (HU-22 FA-4, RD-94). No cambia <see cref="Estado"/> ni reabre la revisión: solo guarda la marca técnica
    /// <see cref="VencimientoNotificadoEn"/> y registra <see cref="EvaluacionAdicionalVencida"/>.
    /// </summary>
    public Result RegistrarVencimientoAdicional(DateTimeOffset ahora)
    {
        if (!EsAdicional
            || Estado is not (EstadoEvaluacion.Asignada or EstadoEvaluacion.EnBorrador)
            || FechaLimiteAdicional is not { } limite
            || limite.EstaVigente(ahora)
            || VencimientoNotificadoEn is not null)
            return Result.Exito();

        VencimientoNotificadoEn = ahora;
        Registrar(new EvaluacionAdicionalVencida(
            Id, ProgramaId, CicloId, PostulacionId, EvaluadorId, limite.Valor, ahora));
        return Result.Exito();
    }
}
