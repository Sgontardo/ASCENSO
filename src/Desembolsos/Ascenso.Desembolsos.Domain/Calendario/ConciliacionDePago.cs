using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Calendario;

/// <summary>
/// Pago confirmado después de que la beca cambió a Suspendida, Revocada o Concluida (HU-43 decisión 4).
/// Queda pendiente en la bandeja del Administrador financiero; el sistema solo registra, no revierte.
/// </summary>
public sealed class ConciliacionDePago : RaizDeAgregado
{
    private ConciliacionDePago(
        Guid id, BecaId becaId, BecarioId becarioId, DesembolsoId desembolsoId, Dinero monto,
        EstadoDeBecaParaCalendario estadoDeLaBeca, DateTimeOffset instanteDelCambio,
        DateTimeOffset confirmadoEn, DateTimeOffset detectadaEn, bool pendiente)
    {
        Id = id;
        BecaId = becaId;
        BecarioId = becarioId;
        DesembolsoId = desembolsoId;
        Monto = monto;
        EstadoDeLaBeca = estadoDeLaBeca;
        InstanteDelCambio = instanteDelCambio;
        ConfirmadoEn = confirmadoEn;
        DetectadaEn = detectadaEn;
        Pendiente = pendiente;
    }

    public Guid Id { get; }
    public BecaId BecaId { get; }
    public BecarioId BecarioId { get; }
    public DesembolsoId DesembolsoId { get; }
    public Dinero Monto { get; }
    public EstadoDeBecaParaCalendario EstadoDeLaBeca { get; }
    public DateTimeOffset InstanteDelCambio { get; }
    public DateTimeOffset ConfirmadoEn { get; }
    public DateTimeOffset DetectadaEn { get; }
    public bool Pendiente { get; }

    /// <summary>Estrictamente posterior: un pago confirmado en el mismo instante del cambio no se marca.</summary>
    public static bool EsPosterior(DateTimeOffset confirmadoEn, DateTimeOffset instanteDelCambio) =>
        confirmadoEn > instanteDelCambio;

    public static bool EstadoConcilia(EstadoDeBecaParaCalendario estado) =>
        estado is EstadoDeBecaParaCalendario.Suspendida
            or EstadoDeBecaParaCalendario.Revocada
            or EstadoDeBecaParaCalendario.Concluida;

    public static ConciliacionDePago Detectar(
        BecaId becaId, BecarioId becarioId, DesembolsoId desembolsoId, Dinero monto,
        EstadoDeBecaParaCalendario estadoDeLaBeca, DateTimeOffset instanteDelCambio,
        DateTimeOffset confirmadoEn, DateTimeOffset ahora)
    {
        var conciliacion = new ConciliacionDePago(
            Guid.NewGuid(), becaId, becarioId, desembolsoId, monto, estadoDeLaBeca,
            instanteDelCambio, confirmadoEn, ahora, pendiente: true);

        conciliacion.Registrar(new PagoPosteriorAlCambioDeEstado(
            becaId, becarioId, desembolsoId, monto.Monto, monto.Moneda, estadoDeLaBeca.ToString(),
            instanteDelCambio, confirmadoEn, ahora));

        return conciliacion;
    }

    /// <summary>Solo para repositorios y pruebas: recompone una conciliación existente, sin eventos.</summary>
    internal static ConciliacionDePago Reconstituir(
        Guid id, BecaId becaId, BecarioId becarioId, DesembolsoId desembolsoId, Dinero monto,
        EstadoDeBecaParaCalendario estadoDeLaBeca, DateTimeOffset instanteDelCambio,
        DateTimeOffset confirmadoEn, DateTimeOffset detectadaEn, bool pendiente) =>
        new(id, becaId, becarioId, desembolsoId, monto, estadoDeLaBeca, instanteDelCambio,
            confirmadoEn, detectadaEn, pendiente);
}