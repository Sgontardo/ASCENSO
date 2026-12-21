using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Becarios;
using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Ofertas.Events;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Ofertas;

// ── Puertos ────────────────────────────────────────────────────────────────────

public interface IBecarioRepository
{
    Task<Becario?> ObtenerPorPostulanteAsync(Guid postulanteId, CancellationToken ct = default);
    Task<Becario?> ObtenerPorUsuarioAsync(Guid usuarioId, CancellationToken ct = default);
    Task<Becario?> ObtenerPorIdAsync(Guid becarioId, CancellationToken ct = default);
    Task<IReadOnlyList<Becario>> ObtenerPorIdsAsync(IReadOnlyCollection<Guid> becarioIds, CancellationToken ct = default);
    Task AgregarAsync(Becario becario, CancellationToken ct = default);
}

public interface ICompromisoRepository
{
    Task AgregarAsync(CompromisoDelBecario compromiso, CancellationToken ct = default);
    Task<CompromisoDelBecario?> ObtenerPorBecaAsync(Guid becaId, CancellationToken ct = default);
    Task<CompromisoDelBecario?> ObtenerPorIdAsync(Guid compromisoId, CancellationToken ct = default);

    /// <summary>HU-37 FA-3: compromisos Pendientes o Rechazados vencidos y sin alerta emitida.</summary>
    Task<IReadOnlyList<Guid>> ObtenerIdsPorAlertarAsync(DateTimeOffset ahora, CancellationToken ct = default);

    /// <summary>HU-38: compromisos En revisión de esos programas (bandeja del Coordinador).</summary>
    Task<IReadOnlyList<CompromisoDelBecario>> EnRevisionDeProgramasAsync(IReadOnlyCollection<Guid> programaIds, CancellationToken ct = default);
}

// ── Aceptar (pasos 3–8, FA-1, FA-3 a FA-5) ─────────────────────────────────────

public sealed record AceptacionDeOfertaDto(Guid OfertaId, Guid BecaId, Guid BecarioId, bool CompromisoPendiente, DateTimeOffset? FechaLimiteDeEntrega);

[RequiereTipoDeUsuario(TiposDeUsuario.Postulante, Requiere2FA = false)]
public sealed record AceptarOfertaCommand(Guid OfertaId) : IRequest<Result<AceptacionDeOfertaDto>>, ICommand;

public sealed class AceptarOfertaHandler : IRequestHandler<AceptarOfertaCommand, Result<AceptacionDeOfertaDto>>
{
    private const string Justificacion = "Aceptación de la oferta de beca (HU-35).";

    private readonly IOfertaRepository _ofertas;
    private readonly IProgramaRepository _programas;
    private readonly IBecarioRepository _becarios;
    private readonly ICompromisoRepository _compromisos;
    private readonly IBecasVigentesReader _becas;
    private readonly IPostulacionesSeleccionadasReader _seleccionadas;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public AceptarOfertaHandler(IOfertaRepository ofertas, IProgramaRepository programas, IBecarioRepository becarios,
        ICompromisoRepository compromisos, IBecasVigentesReader becas, IPostulacionesSeleccionadasReader seleccionadas,
        IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _ofertas = ofertas;
        _programas = programas;
        _becarios = becarios;
        _compromisos = compromisos;
        _becas = becas;
        _seleccionadas = seleccionadas;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result<AceptacionDeOfertaDto>> Handle(AceptarOfertaCommand cmd, CancellationToken ct)
    {
        var oferta = await _ofertas.ObtenerPorIdAsync(cmd.OfertaId, ct);
        if (oferta is null) return Fallo(OfertaErrors.NoEncontrada);
        if (oferta.PostulanteId != _actual.UsuarioId) return Fallo(OfertaErrors.NoEsDelPostulante);

        // Paso 5 (FA-4, CA-35.6): solo la regla B; la acumulación (regla A) ya se validó al emitir (RI-35.2).
        var becas = await _becas.DelPostulanteAsync(oferta.PostulanteId, oferta.Id, ct);
        var regla = ServicioDeNoDobleBeneficio.Verificar(becas, oferta.TipoDeCobertura == TipoCobertura.Total, permiteAcumulacion: true,
            oferta.PeriodoAcademicoId);

        // Becario: uno por postulante (INV-BCR-01).
        var becario = await _becarios.ObtenerPorPostulanteAsync(oferta.PostulanteId, ct);
        var nuevo = becario is null;
        if (becario is null)
        {
            var nombre = await _seleccionadas.ObtenerNombreAsync(oferta.PostulacionId, ct);
            var habilitado = Becario.Habilitar(oferta.PostulanteId, _actual.UsuarioId,
                await _seleccionadas.IdentificacionAsync(oferta.PostulacionId, ct) ?? string.Empty, oferta.Id,
                _reloj.Ahora, nombre);
            if (habilitado.EsFallo) return Fallo(habilitado.Error);
            becario = habilitado.Valor;
        }

        // Pasos 4–6: la oferta valida dueño, estado, plazo y regla B.
        var becaId = Guid.NewGuid();
        var aceptada = oferta.Aceptar(_actual.UsuarioId, regla, becaId, becario.Id, _reloj.Ahora);
        if (aceptada.EsFallo) return Fallo(aceptada.Error);

        var programa = await _programas.ObtenerParaReservarAsync(oferta.ProgramaId, ct);
        if (programa is null) return Fallo(ProgramaErrors.NoEncontrado);

        // FA-1: compromiso Pendiente si el programa lo exige (RN-17).
        CompromisoDelBecario? compromiso = null;
        if (oferta.ExigeCompromiso)
        {
            var requerido = CompromisoDelBecario.Requerir(becaId, becario.Id, oferta.Id, oferta.ProgramaId, programa.CoordinadorId,
                programa.Configuracion?.TextoDelCompromiso ?? string.Empty, programa.Configuracion?.Plazos?.DiasParaEntregarCompromiso ?? 0,
                _reloj.Ahora);
            if (requerido.EsFallo) return Fallo(requerido.Error);
            compromiso = requerido.Valor;
        }

        var vinculada = programa.VincularReservaABeca(oferta.ReservaId, oferta.Id, becaId);
        if (vinculada.EsFallo) return Fallo(vinculada.Error);

        if (compromiso is not null) await _compromisos.AgregarAsync(compromiso, ct);
        if (nuevo) await _becarios.AgregarAsync(becario, ct);
        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, oferta, Justificacion, ct);
        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, becario, Justificacion, ct);
        if (compromiso is not null)
            await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, compromiso, Justificacion, ct);

        return Result.Success(new AceptacionDeOfertaDto(oferta.Id, becaId, becario.Id, compromiso is not null, compromiso?.FechaLimiteDeEntrega));
    }

    private static Result<AceptacionDeOfertaDto> Fallo(Error error) => Result.Failure<AceptacionDeOfertaDto>(error);
}

// ── Rechazar (FA-2, CA-35.3) ───────────────────────────────────────────────────

public sealed record RechazoDeOfertaDto(Guid OfertaId, decimal MontoLiberado);

[RequiereTipoDeUsuario(TiposDeUsuario.Postulante, Requiere2FA = false)]
public sealed record RechazarOfertaCommand(Guid OfertaId, string? Motivo) : IRequest<Result<RechazoDeOfertaDto>>, ICommand;

public sealed class RechazarOfertaHandler : IRequestHandler<RechazarOfertaCommand, Result<RechazoDeOfertaDto>>
{
    private readonly IOfertaRepository _ofertas;
    private readonly IProgramaRepository _programas;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public RechazarOfertaHandler(IOfertaRepository ofertas, IProgramaRepository programas, IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _ofertas = ofertas;
        _programas = programas;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result<RechazoDeOfertaDto>> Handle(RechazarOfertaCommand cmd, CancellationToken ct)
    {
        var oferta = await _ofertas.ObtenerPorIdAsync(cmd.OfertaId, ct);
        if (oferta is null) return Result.Failure<RechazoDeOfertaDto>(OfertaErrors.NoEncontrada);

        var ahora = _reloj.Ahora;
        var rechazada = oferta.Rechazar(_actual.UsuarioId, cmd.Motivo, ahora);
        if (rechazada.EsFallo) return Result.Failure<RechazoDeOfertaDto>(rechazada.Error);

        // HU-33 FA-4 en la misma transacción: el comprometido baja y el cupo sube (idempotente por oferta).
        var programa = await _programas.ObtenerParaReservarAsync(oferta.ProgramaId, ct);
        var liberacion = programa?.Liberar(oferta.Id, oferta.Id, ahora);
        var montoLiberado = liberacion is { EsExito: true } ? liberacion.Valor : 0m;

        var justificacion = oferta.MotivoDeRechazo ?? "Rechazo de la oferta de beca (HU-35 FA-2).";
        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, oferta, justificacion, ct,
            evento => evento is OfertaRechazada rechazo ? rechazo with { MontoLiberado = montoLiberado } : evento);
        if (programa is not null)
            await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, programa, justificacion, ct);
        return Result.Success(new RechazoDeOfertaDto(oferta.Id, montoLiberado));
    }
}

// ── Mi oferta (pasos 1–2) ──────────────────────────────────────────────────────

public sealed record MiOfertaDto(
    Guid OfertaId,
    Guid ProgramaId,
    string Estado,
    string TipoDeCobertura,
    decimal MontoPorPeriodo,
    int DuracionEnPeriodos,
    IReadOnlyList<string> Condiciones,
    bool ExigeCompromiso,
    DateTimeOffset FechaLimiteDeRespuesta,
    string Carta,
    DateTimeOffset? RespondidaEn,
    Guid? BecaId);

[RequiereTipoDeUsuario(TiposDeUsuario.Postulante, Requiere2FA = false)]
public sealed record MiOfertaQuery(Guid OfertaId) : IRequest<Result<MiOfertaDto>>;

public sealed class MiOfertaHandler : IRequestHandler<MiOfertaQuery, Result<MiOfertaDto>>
{
    private readonly IOfertaRepository _ofertas;
    private readonly IUsuarioActual _actual;

    public MiOfertaHandler(IOfertaRepository ofertas, IUsuarioActual actual)
    {
        _ofertas = ofertas;
        _actual = actual;
    }

    public async Task<Result<MiOfertaDto>> Handle(MiOfertaQuery query, CancellationToken ct)
    {
        var o = await _ofertas.ObtenerPorIdAsync(query.OfertaId, ct);
        // Una oferta ajena responde igual que una inexistente: no revela que existe.
        if (o is null || o.PostulanteId != _actual.UsuarioId) return Result.Failure<MiOfertaDto>(OfertaErrors.NoEncontrada);

        return Result.Success(new MiOfertaDto(o.Id, o.ProgramaId, o.Estado.ToString(), o.TipoDeCobertura.ToString(), o.MontoPorPeriodo.Valor,
            o.DuracionEnPeriodos, o.Condiciones, o.ExigeCompromiso, o.FechaLimiteDeRespuesta, o.Carta.Ruta, o.RespondidaEn, o.BecaId));
    }
}

// ── Bitácora (RN-03) ───────────────────────────────────────────────────────────

public sealed class OfertaAceptadaBitacoraHandler(IBitacora bitacora) : INotificationHandler<DomainEventNotification<OfertaAceptada>>
{
    public Task Handle(DomainEventNotification<OfertaAceptada> n, CancellationToken ct)
    {
        var e = n.DomainEvent;
        return bitacora.RegistrarAsync(new BitacoraEntry(nameof(OfertaAceptada), n.ActorId, n.ActorRol, e.OcurridoEn, e.OfertaId, n.Justificacion,
            new { e.ProgramaId, e.PostulacionId, e.BecaId, e.BecarioId, e.MontoPorPeriodo, e.ExigeCompromiso }), ct);
    }
}

public sealed class OfertaRechazadaBitacoraHandler(IBitacora bitacora) : INotificationHandler<DomainEventNotification<OfertaRechazada>>
{
    public Task Handle(DomainEventNotification<OfertaRechazada> n, CancellationToken ct)
    {
        var e = n.DomainEvent;
        return bitacora.RegistrarAsync(new BitacoraEntry(nameof(OfertaRechazada), n.ActorId, n.ActorRol, e.OcurridoEn, e.OfertaId,
            e.Motivo ?? n.Justificacion, new { e.ProgramaId, e.PostulacionId }), ct);
    }
}

public sealed class BecarioHabilitadoBitacoraHandler(IBitacora bitacora) : INotificationHandler<DomainEventNotification<BecarioHabilitado>>
{
    public Task Handle(DomainEventNotification<BecarioHabilitado> n, CancellationToken ct)
    {
        var e = n.DomainEvent;
        return bitacora.RegistrarAsync(new BitacoraEntry(nameof(BecarioHabilitado), n.ActorId, n.ActorRol, e.OcurridoEn, e.BecarioId, n.Justificacion,
            new { e.PostulanteId, e.OfertaId }), ct);
    }
}

public sealed class CompromisoRequeridoBitacoraHandler(IBitacora bitacora) : INotificationHandler<DomainEventNotification<CompromisoRequerido>>
{
    public Task Handle(DomainEventNotification<CompromisoRequerido> n, CancellationToken ct)
    {
        var e = n.DomainEvent;
        return bitacora.RegistrarAsync(new BitacoraEntry(nameof(CompromisoRequerido), n.ActorId, n.ActorRol, e.OcurridoEn, e.CompromisoId, n.Justificacion,
            new { e.BecaId, e.BecarioId, e.OfertaId, e.ProgramaId, e.FechaLimiteDeEntrega }), ct);
    }
}

[RequiereTipoDeUsuario(TiposDeUsuario.Postulante, Requiere2FA = false)]
public sealed record CartaDeMiOfertaQuery(Guid OfertaId) : IRequest<Result<byte[]>>;

public sealed class CartaDeMiOfertaHandler(IOfertaRepository ofertas, IUsuarioActual actual, IAlmacenDeDocumentos almacen)
    : IRequestHandler<CartaDeMiOfertaQuery, Result<byte[]>>
{
    public async Task<Result<byte[]>> Handle(CartaDeMiOfertaQuery query, CancellationToken ct)
    {
        var oferta = await ofertas.ObtenerPorIdAsync(query.OfertaId, ct);
        if (oferta is null || oferta.PostulanteId != actual.UsuarioId)
            return Result.Failure<byte[]>(OfertaErrors.NoEncontrada);

        var contenido = await almacen.LeerAsync(oferta.Carta.Ruta, ct);
        return contenido is null ? Result.Failure<byte[]>(OfertaErrors.NoEncontrada) : Result.Success(contenido);
    }
}
