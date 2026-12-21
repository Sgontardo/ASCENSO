using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;
using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

/// <summary>Datos completos exigidos para el nacimiento del agregado <see cref="Beca"/> a partir de <c>OfertaAceptada</c>.</summary>
public sealed record DatosDeOtorgamiento(
    BecaId BecaId,
    OfertaId OfertaId,
    BecarioId BecarioId,
    PersonaId PersonaId,
    ProgramaId ProgramaId,
    UniversidadId UniversidadId,
    PeriodoAcademico Periodo,
    Guid PeriodoAcademicoId,
    Dinero MontoAprobadoDelPeriodo,
    int DuracionEnPeriodos,
    bool CompromisoExigido);

/// <summary>
/// Raíz de agregado del ciclo de vida de la beca (docs/ddd/area-5/06-agregado-beca.md).
/// </summary>
public sealed partial class Beca : RaizDeAgregado
{
    private readonly List<Renovacion> _renovaciones = [];

    private Beca(
        BecaId id,
        OfertaId ofertaId,
        BecarioId becarioId,
        PersonaId personaId,
        ProgramaId programaId,
        UniversidadId universidadId,
        PeriodoAcademico periodoActual,
        Guid periodoAcademicoId,
        Dinero montoAprobadoDelPeriodo,
        int duracionEnPeriodos,
        bool compromisoExigido,
        bool compromisoAprobado,
        EstadoBeca estado,
        int periodosCubiertos,
        long versionDeEstado)
    {
        Id = id;
        OfertaId = ofertaId;
        BecarioId = becarioId;
        PersonaId = personaId;
        ProgramaId = programaId;
        UniversidadId = universidadId;
        PeriodoActual = periodoActual;
        PeriodoAcademicoId = periodoAcademicoId;
        MontoAprobadoDelPeriodo = montoAprobadoDelPeriodo;
        DuracionEnPeriodos = duracionEnPeriodos;
        CompromisoExigido = compromisoExigido;
        CompromisoAprobado = compromisoAprobado;
        Estado = estado;
        PeriodosCubiertos = periodosCubiertos;
        VersionDeEstado = versionDeEstado;
    }

    public BecaId Id { get; }
    public OfertaId OfertaId { get; }
    public BecarioId BecarioId { get; }
    public PersonaId PersonaId { get; }
    public ProgramaId ProgramaId { get; }
    public UniversidadId UniversidadId { get; }
    public PeriodoAcademico PeriodoActual { get; private set; }
    public Guid PeriodoAcademicoId { get; private set; }
    public Dinero MontoAprobadoDelPeriodo { get; private set; }
    public int DuracionEnPeriodos { get; }
    public bool CompromisoExigido { get; }
    public bool CompromisoAprobado { get; private set; }
    public EstadoBeca Estado { get; private set; }
    public int PeriodosCubiertos { get; private set; }
    public long VersionDeEstado { get; private set; }
    public long? VersionFinanciera { get; private set; }
    public Suspension? SuspensionVigente { get; private set; }
    internal IReadOnlyList<Renovacion> Renovaciones => _renovaciones.AsReadOnly();

    /// <summary>
    /// Crea la beca en estado <see cref="EstadoBeca.Otorgada"/> con el mismo <see cref="BecaId"/> emitido por Programas
    /// (<c>VersionDeEstado = 1</c>) y registra <see cref="BecaOtorgada"/>. Si <c>CompromisoExigido == false</c>,
    /// ejecuta <see cref="Activar"/> en la misma operación (INV-BEC-12, INV-BEC-13, INV-BEC-14).
    /// </summary>
    public static Result<Beca> Otorgar(DatosDeOtorgamiento datos, ContextoDeDecision decision)
    {
        ArgumentNullException.ThrowIfNull(datos);
        ArgumentNullException.ThrowIfNull(decision);

        if (datos.BecaId.Valor == Guid.Empty
            || datos.OfertaId.Valor == Guid.Empty
            || datos.BecarioId.Valor == Guid.Empty
            || datos.PersonaId.Valor == Guid.Empty
            || datos.ProgramaId.Valor == Guid.Empty
            || datos.UniversidadId.Valor == Guid.Empty)
        {
            return BecaErrors.IdentificadorRequerido;
        }

        if (datos.Periodo is null)
            return BecaErrors.PeriodoRequerido;
        if (datos.PeriodoAcademicoId == Guid.Empty)
            return BecaErrors.PeriodoAcademicoIdRequerido;
        if (!datos.MontoAprobadoDelPeriodo.EsPositivo)
            return BecaErrors.MontoDebeSerPositivo;
        if (datos.DuracionEnPeriodos <= 0)
            return BecaErrors.DuracionInvalida;

        var beca = new Beca(
            id: datos.BecaId,
            ofertaId: datos.OfertaId,
            becarioId: datos.BecarioId,
            personaId: datos.PersonaId,
            programaId: datos.ProgramaId,
            universidadId: datos.UniversidadId,
            periodoActual: datos.Periodo,
            periodoAcademicoId: datos.PeriodoAcademicoId,
            montoAprobadoDelPeriodo: datos.MontoAprobadoDelPeriodo,
            duracionEnPeriodos: datos.DuracionEnPeriodos,
            compromisoExigido: datos.CompromisoExigido,
            compromisoAprobado: false,
            estado: EstadoBeca.Otorgada,
            periodosCubiertos: 0,
            versionDeEstado: 1);

        beca.VersionFinanciera = 1;
        beca.Registrar(new BecaOtorgada(
            beca.Id.Valor,
            beca.OfertaId.Valor,
            beca.BecarioId.Valor,
            beca.PersonaId.Valor,
            beca.ProgramaId.Valor,
            beca.UniversidadId.Valor,
            beca.PeriodoActual.Codigo,
            beca.PeriodoAcademicoId,
            beca.MontoAprobadoDelPeriodo,
            beca.DuracionEnPeriodos,
            beca.CompromisoExigido,
            beca.VersionDeEstado,
            decision));

        if (!datos.CompromisoExigido)
        {
            var activacion = beca.Activar(decision);
            if (activacion.EsFallo)
                return activacion.Error;
        }

        return beca;
    }

    /// <summary>
    /// Activa una beca desde <see cref="EstadoBeca.Otorgada"/> fijando <c>PeriodosCubiertos = 1</c> e incrementando
    /// <see cref="VersionDeEstado"/>. Si ya está <see cref="EstadoBeca.Activa"/>, es idempotente y no registra evento (INV-BEC-14).
    /// Los estados finales son inmodificables (INV-BEC-02) y cualquier otro estado falla con transición no permitida (INV-BEC-01).
    /// </summary>
    public Result Activar(ContextoDeDecision decision)
    {
        ArgumentNullException.ThrowIfNull(decision);

        if (Estado == EstadoBeca.Activa)
            return Result.Exito();

        if (Estado.EsFinal())
            return BecaErrors.EstadoFinal(Estado);

        if (Estado != EstadoBeca.Otorgada || !Estado.PuedePasarA(EstadoBeca.Activa))
            return BecaErrors.TransicionNoPermitida(Estado, EstadoBeca.Activa);

        Estado = EstadoBeca.Activa;
        CompromisoAprobado = CompromisoExigido;
        PeriodosCubiertos = 1;
        VersionDeEstado++;

        VersionFinanciera = VersionDeEstado;
        Registrar(new BecaActivada(
            Id.Valor,
            BecarioId.Valor,
            PersonaId.Valor,
            ProgramaId.Valor,
            UniversidadId.Valor,
            PeriodoActual.Codigo,
            PeriodoAcademicoId,
            MontoAprobadoDelPeriodo,
            CompromisoExigido,
            VersionDeEstado,
            decision));

        return Result.Exito();
    }

    public Result Suspender(
        TipoDeSuspension tipo,
        string? motivo,
        string? accionEsperada,
        DateOnly? fechaDeRevision,
        bool revisionIndefinida,
        ContextoDeDecision decision)
    {
        ArgumentNullException.ThrowIfNull(decision);

        if (Estado.EsFinal())
            return BecaErrors.EstadoFinal(Estado);
        if (!Estado.PuedePasarA(EstadoBeca.Suspendida))
            return BecaErrors.TransicionNoPermitida(Estado, EstadoBeca.Suspendida);
        if (!Enum.IsDefined(tipo))
            return BecaErrors.TipoDeSuspensionInvalido;
        if (string.IsNullOrWhiteSpace(motivo))
            return BecaErrors.MotivoDeSuspensionRequerido;
        if (string.IsNullOrWhiteSpace(accionEsperada))
            return BecaErrors.AccionEsperadaRequerida;

        var fechaDeDecision = DateOnly.FromDateTime(decision.Instante.Date);
        if (revisionIndefinida ? fechaDeRevision.HasValue || tipo == TipoDeSuspension.PausaSolicitada
            : !fechaDeRevision.HasValue || fechaDeRevision.Value <= fechaDeDecision)
        {
            return BecaErrors.FechaDeRevisionInvalida;
        }

        if (VersionFinanciera is not long anterior)
            return BecaErrors.BaseFinancieraAmbigua;

        var suspension = new Suspension(Guid.NewGuid(), tipo, motivo.Trim(), accionEsperada.Trim(),
            fechaDeRevision, decision);
        SuspensionVigente = suspension;
        Estado = EstadoBeca.Suspendida;
        VersionDeEstado++;

        VersionFinanciera = VersionDeEstado;
        Registrar(new BecaSuspendida(
            Id.Valor, suspension.Id, BecarioId.Valor, PersonaId.Valor, ProgramaId.Valor,
            suspension.Tipo, suspension.Motivo, suspension.AccionEsperada, suspension.FechaDeRevision,
            suspension.RevisionIndefinida, VersionDeEstado, anterior, decision));

        return Result.Exito();
    }

    public Result PosponerRevisionDeSuspension(DateOnly nuevaFecha, ContextoDeDecision decision)
    {
        ArgumentNullException.ThrowIfNull(decision);
        if (Estado != EstadoBeca.Suspendida || SuspensionVigente is not { } suspension)
            return new Error("Beca.SinSuspensionVigente", "La beca no tiene una suspensión vigente.");
        if (nuevaFecha <= DateOnly.FromDateTime(decision.Instante.Date))
            return BecaErrors.FechaDeRevisionInvalida;
        if (suspension.FechaDeRevision == nuevaFecha)
            return Result.Exito();

        suspension.PosponerRevision(nuevaFecha);
        VersionDeEstado++;
        Registrar(new FechaDeRevisionModificada(Id.Valor, suspension.Id, ProgramaId.Valor,
            nuevaFecha, VersionDeEstado, decision));
        return Result.Exito();
    }

    public Result RegistrarResultadoDeReserva(Guid operacionId, Guid? reservaId, ContextoDeDecision decision)
    {
        var r = BuscarRenovacion(operacionId);
        if (r is null) return Error.NoEncontrado("No existe la renovación.");
        if (r.Resultado == (reservaId.HasValue ? ResultadoDeReserva.Reservado : ResultadoDeReserva.SinReserva)
            && r.ReservaId == reservaId) return Result.Exito();
        var resultado = r.ConfirmarReserva(reservaId);
        if (resultado.EsFallo) return resultado;
        Registrar(reservaId.HasValue
            ? new PresupuestoReservado(r, Id.Valor, ProgramaId.Valor, decision)
            : new ReservaDePresupuestoRechazada(r, Id.Valor, ProgramaId.Valor, decision));
        return Result.Exito();
    }

    public Result<Renovacion> SolicitarRenovacion(Guid renovacionId, VentanaDeRenovacion ventana, Dinero? monto,
        ContextoDeDecision decision, Guid? coordinadorId = null)
    {
        ventana = VentanaEfectiva(ventana);
        var motivo = ElegibilidadDeRenovacion.Motivo(Estado, DuracionEnPeriodos - PeriodosCubiertos, ventana, decision.Instante);
        if (motivo != null) return Error.Conflicto(motivo);
        if (ventana.ProgramaId != ProgramaId || !ventana.EstaAbiertaEn(decision.Instante)
            || ventana.PeriodoAcademicoId == Guid.Empty || ventana.PeriodoAcademicoId == PeriodoAcademicoId
            || ventana.Periodo <= PeriodoActual || renovacionId == Guid.Empty || monto is { EsPositivo: false })
            return new Error("Renovacion.SolicitudInvalida", "La beca, el periodo o la ventana no admiten la renovación.");

        if (_renovaciones.Any(r => r.Id == renovacionId || r.PeriodoAcademicoId == ventana.PeriodoAcademicoId
            || r.Periodo == ventana.Periodo))
            return new Error("Renovacion.Duplicada", "Ya existe una solicitud de renovación para ese periodo.");

        var renovacion = new Renovacion(renovacionId, ventana.PeriodoAcademicoId, ventana.Periodo, monto, coordinadorId: coordinadorId);
        _renovaciones.Add(renovacion);
        Registrar(new RenovacionSolicitada(renovacionId, Id.Valor, BecarioId.Valor, PersonaId.Valor,
            ProgramaId.Valor, ventana.Periodo.Codigo, ventana.PeriodoAcademicoId, monto, decision, coordinadorId));
        return renovacion;
    }

    public Result RechazarRenovacion(Renovacion r, string? motivo, ContextoDeDecision decision, DictamenDeRenovacion? dictamen = null)
    {
        if (string.IsNullOrWhiteSpace(motivo)) return Error.Validacion("El motivo es obligatorio.");
        if (!PuedeRenovar() || !_renovaciones.Contains(r) || r.Estado != EstadoDeRenovacion.PendienteDeEvaluacion ||
            r.Periodo <= PeriodoActual || dictamen?.Motivo == MotivoDeDictamen.EvaluacionNoDisponible)
            return Error.Conflicto("La solicitud no admite rechazo.");
        r.Decidir(EstadoDeRenovacion.Rechazada, decision, dictamen, motivo.Trim());
        Registrar(new RenovacionRechazada(r.Id, Id.Valor, BecarioId.Valor, PersonaId.Valor, ProgramaId.Valor,
            r.Periodo.Codigo, r.PeriodoAcademicoId, motivo.Trim(), decision));
        return Result.Exito();
    }

    public Result AprobarRenovacion(Renovacion renovacion, DictamenDeRenovacion dictamen, ContextoDeDecision decision)
    {
        if (!PuedeRenovar() || !_renovaciones.Contains(renovacion)
            || renovacion.Estado != EstadoDeRenovacion.PendienteDeEvaluacion || renovacion.Periodo <= PeriodoActual
            || renovacion.LiberacionPendiente || renovacion.Monto is null || renovacion.ReservaId is null || dictamen.Motivo != MotivoDeDictamen.Aprobable
            || dictamen.PeriodoEvaluadoId != PeriodoAcademicoId || dictamen.RenovacionId != renovacion.Id
            || dictamen.ReservaId != renovacion.ReservaId)
            return new Error("Renovacion.NoAprobable", "La solicitud no reúne las condiciones de aprobación.");

        renovacion.Decidir(EstadoDeRenovacion.Aprobada, decision, dictamen, decision.Justificacion);
        Estado = EstadoBeca.Renovada;
        Cierre = null;
        PeriodoActual = renovacion.Periodo;
        PeriodoAcademicoId = renovacion.PeriodoAcademicoId;
        MontoAprobadoDelPeriodo = renovacion.Monto.Value;
        PeriodosCubiertos++;
        VersionDeEstado++;
        VersionFinanciera = VersionDeEstado;
        Registrar(new RenovacionAprobada(renovacion.Id, Id.Valor, BecarioId.Valor, PersonaId.Valor,
            ProgramaId.Valor, PeriodoActual.Codigo, PeriodoAcademicoId, decision));
        Registrar(new BecaRenovada(Id.Valor, BecarioId.Valor, PersonaId.Valor, ProgramaId.Valor,
            UniversidadId.Valor, PeriodoActual.Codigo, PeriodoAcademicoId, MontoAprobadoDelPeriodo,
            CompromisoExigido, VersionDeEstado, decision));
        return Result.Exito();
    }

    public Result Revocar(CausaDeRevocacion causa, string? motivo, ComprobanteOtp otp,
        string huellaEsperada, ContextoDeDecision decision)
    {
        if (!Estado.PuedePasarA(EstadoBeca.Revocada))
            return BecaErrors.TransicionNoPermitida(Estado, EstadoBeca.Revocada);
        if (!Enum.IsDefined(causa) || string.IsNullOrWhiteSpace(motivo) || decision is null ||
            string.IsNullOrWhiteSpace(decision.Justificacion))
            return BecaErrors.RevocacionInvalida;
        if (otp is null || otp.Exigir(Operacion.RevocarBeca, decision.ActorId, huellaEsperada).EsFallo)
            return ComprobanteOtpErrors.OtpRequerido;

        // La única base deducible en filas antiguas es el otorgamiento inicial sin activar.
        var anterior = VersionFinanciera ?? (Estado == EstadoBeca.Otorgada && VersionDeEstado == 1 ? 1 : 0);
        if (anterior < 1 || anterior > VersionDeEstado) return BecaErrors.BaseFinancieraAmbigua;
        var estadoAnterior = Estado;
        var suspensionId = SuspensionVigente?.Id;
        SuspensionVigente = null;
        Estado = EstadoBeca.Revocada;
        VersionDeEstado++;
        VersionFinanciera = VersionDeEstado;
        Registrar(new BecaRevocada(Id.Valor, suspensionId, BecarioId.Valor, PersonaId.Valor, ProgramaId.Valor,
            estadoAnterior, causa, motivo.Trim(), PeriodoAcademicoId, VersionDeEstado, anterior, decision));
        return Result.Exito();
    }

    public Result Reactivar(VerificacionDeMatricula evidencia, ContextoDeDecision decision)
    {
        if (Estado == EstadoBeca.Concluida) return Error.Conflicto("La beca está Concluida. Debe postular de nuevo.");
        if (Estado != EstadoBeca.Suspendida || SuspensionVigente is not { } suspension)
            return BecaErrors.TransicionNoPermitida(Estado, EstadoBeca.Activa);
        if (VersionFinanciera is not long anterior) return BecaErrors.BaseFinancieraAmbigua;
        if (string.IsNullOrWhiteSpace(decision.Justificacion) || evidencia.BecaId != Id.Valor ||
            evidencia.Periodo < PeriodoActual ||
            (evidencia.Periodo.Equals(PeriodoActual) != (evidencia.PeriodoId == PeriodoAcademicoId)))
            return Error.Validacion("La evidencia de matrícula o la decisión no corresponde a la beca.");
        SuspensionVigente = null;
        Estado = EstadoBeca.Activa;
        VersionDeEstado++;
        VersionFinanciera = VersionDeEstado;
        Registrar(new BecaReactivada(Id.Valor, suspension.Id, BecarioId.Valor, PersonaId.Valor, ProgramaId.Valor,
            evidencia.Periodo.Codigo, evidencia.PeriodoId, VersionDeEstado, anterior, decision));
        return Result.Exito();
    }

    private bool PuedeRenovar() => Estado.PuedePasarA(EstadoBeca.Renovada) && PeriodosCubiertos < DuracionEnPeriodos;

    public Renovacion? BuscarRenovacion(Guid renovacionId) => _renovaciones.SingleOrDefault(r => r.Id == renovacionId);

    public Renovacion? BuscarRenovacionDelPeriodo(Guid periodoId) =>
        _renovaciones.SingleOrDefault(r => r.PeriodoAcademicoId == periodoId);
    /// <summary>Rehidratación desde persistencia sin disparar invariantes de creación ni registrar eventos.</summary>
    internal static Beca Reconstituir(
        DatosDeOtorgamiento datos,
        EstadoBeca estado,
        long versionDeEstado,
        int periodosCubiertos,
        bool compromisoAprobado,
        IEnumerable<Renovacion>? renovaciones = null,
        long? versionFinanciera = null,
        Suspension? suspension = null, CierreDeRenovacion? cierre = null,
        IEnumerable<SolicitudDePausa>? pausas = null)
    {
        ArgumentNullException.ThrowIfNull(datos);

        var beca = new Beca(
            datos.BecaId,
            datos.OfertaId,
            datos.BecarioId,
            datos.PersonaId,
            datos.ProgramaId,
            datos.UniversidadId,
            datos.Periodo,
            datos.PeriodoAcademicoId,
            datos.MontoAprobadoDelPeriodo,
            datos.DuracionEnPeriodos,
            datos.CompromisoExigido,
            compromisoAprobado,
            estado,
            periodosCubiertos,
            versionDeEstado)
        {
            VersionFinanciera = versionFinanciera,
            SuspensionVigente = suspension
        };
        beca.Cierre = cierre;
        if (pausas != null) beca._pausas.AddRange(pausas);
        if (renovaciones is not null)
            beca._renovaciones.AddRange(renovaciones);
        return beca;
    }
}
