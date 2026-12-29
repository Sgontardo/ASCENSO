using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Ofertas.Events;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Programas.Reservas;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades;
using MediatR;

namespace Ascenso.Programas.Application.Ofertas;

// ── Puertos ────────────────────────────────────────────────────────────────────

public interface IOfertaRepository
{
    Task AgregarAsync(OfertaDeBeca oferta, CancellationToken ct = default);
    Task<OfertaDeBeca?> ObtenerPorIdAsync(Guid ofertaId, CancellationToken ct = default);

    /// <summary>Devuelve la obligación de compromiso registrada en la oferta aceptada, o null si no existe.</summary>
    Task<bool?> ObtenerExigenciaDeCompromisoAsync(Guid becaId, CancellationToken ct = default);

    /// <summary>INV-OFE-02: ¿la postulación ya tiene una oferta Emitida o Aceptada?</summary>
    Task<bool> ExisteVigenteParaPostulacionAsync(Guid postulacionId, CancellationToken ct = default);

    /// <summary>HU-36: ofertas que siguen Emitidas con la fecha límite anterior a <paramref name="ahora"/>.</summary>
    Task<IReadOnlyList<Guid>> ObtenerIdsEmitidasVencidasAsync(DateTimeOffset ahora, CancellationToken ct = default);

    /// <summary>Documentos de auditoría (Tarea 5.3): oferta aceptada que originó la beca, o null si no existe.</summary>
    Task<OfertaDeBeca?> ObtenerPorBecaAsync(Guid becaId, CancellationToken ct = default);
}

/// <summary>HU-34: postulación seleccionada en un ranking emitido o propuesta desde la lista de espera (bandeja).</summary>
public sealed record PostulacionSeleccionada(
    Guid PostulacionId,
    Guid CicloId,
    Guid ProgramaId,
    Guid PostulanteId,
    string NombreDelPostulante,
    string Identificacion,
    Guid UniversidadId,
    Guid CarreraId,
    Guid PeriodoAcademicoId,
    OrigenDeOferta Origen,
    bool TieneDiscrepancia);

/// <summary>Modelo de lectura <c>postulaciones_seleccionadas</c> (eventos del Área 2).</summary>
public interface IPostulacionesSeleccionadasReader
{
    /// <summary>La postulación si está en la bandeja (seleccionada o propuesta y todavía sin atender); null si no.</summary>
    Task<PostulacionSeleccionada?> ObtenerAsync(Guid postulacionId, CancellationToken ct = default);

    Task<IReadOnlyList<PostulacionSeleccionada>> PendientesDelProgramaAsync(Guid programaId, CancellationToken ct = default);

    /// <summary>La postulación ya se atendió (oferta emitida o rechazada por doble beneficio).</summary>
    Task RetirarDeLaBandejaAsync(Guid postulacionId, CancellationToken ct = default);

    /// <summary>HU-35: identificación del postulante de la postulación, aunque ya se haya atendido; null si no se conoce.</summary>
    Task<string?> IdentificacionAsync(Guid postulacionId, CancellationToken ct = default);

    Task<string?> IdentificacionDelTitularAsync(Guid postulacionId, Guid programaId, Guid postulanteId, CancellationToken ct);

    /// <summary>HU-68: nombre del postulante de la postulación, aunque ya se haya atendido; null si no se conoce.</summary>
    Task<string?> ObtenerNombreAsync(Guid postulacionId, CancellationToken ct = default);
}

/// <summary>Becas vigentes del postulante en todos los programas (RN-01, RF-01).</summary>
public interface IBecasVigentesReader
{
    /// <summary>Becas vigentes del postulante; <paramref name="excluirOferta"/> deja fuera la oferta que se está respondiendo (HU-35).</summary>
    Task<IReadOnlyList<BecaVigente>> DelPostulanteAsync(Guid postulanteId, Guid? excluirOferta = null, CancellationToken ct = default);
}

/// <summary>HU-34 paso 6: contenido de la carta de otorgamiento.</summary>
public sealed record DatosDeLaCarta(
    string NombreDelPostulante,
    string Identificacion,
    string Programa,
    string Universidad,
    string Carrera,
    string Cobertura,
    decimal MontoPorPeriodo,
    int DuracionEnPeriodos,
    IReadOnlyList<string> Condiciones,
    bool ExigeCompromiso,
    DateTimeOffset FechaLimiteDeRespuesta);

public interface IGeneradorDeCartaDeOtorgamiento
{
    /// <summary>Devuelve el PDF de la carta.</summary>
    byte[] Generar(DatosDeLaCarta datos);
}

// ── Emitir una oferta (pasos 2–8, FA-1 a FA-4) ─────────────────────────────────

/// <summary>Resultado por postulación (FA-6): emitida, o no emitida con su motivo (y el disponible si fue por presupuesto).</summary>
public sealed record EmisionDeOfertaDto(
    Guid PostulacionId,
    bool Emitida,
    Guid? OfertaId,
    decimal? MontoPorPeriodo,
    DateTimeOffset? FechaLimiteDeRespuesta,
    string? Motivo,
    decimal? Disponible)
{
    public static EmisionDeOfertaDto NoEmitida(Guid postulacionId, string motivo, decimal? disponible = null)
        => new(postulacionId, false, null, null, null, motivo, disponible);
}

/// <summary>
/// HU-34: una postulación, una transacción. No es <see cref="IOperacionDelPrograma"/>: el alcance se verifica después
/// del bloqueo del programa (design decisión 3; HU-33 decisión 4).
/// </summary>
[RequiereTipoDeUsuario(TiposDeUsuario.Coordinador, TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.EmitirOfertas, PermisosDeProgramas.AprobarProgramas)]
public sealed record EmitirOfertaCommand(Guid ProgramaId, Guid PostulacionId) : IRequest<Result<EmisionDeOfertaDto>>, ICommand;

public sealed class EmitirOfertaHandler : IRequestHandler<EmitirOfertaCommand, Result<EmisionDeOfertaDto>>
{
    private const string Justificacion = "Emisión de oferta de beca (HU-34).";

    private readonly IPostulacionesSeleccionadasReader _seleccionadas;
    private readonly IProgramaRepository _programas;
    private readonly IOfertaRepository _ofertas;
    private readonly IBecasVigentesReader _becas;
    private readonly IUniversidadAliadaRepository _universidades;
    private readonly IGeneradorDeCartaDeOtorgamiento _cartas;
    private readonly IAlmacenDeDocumentos _almacen;
    private readonly ICompensaciones _compensaciones;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public EmitirOfertaHandler(IPostulacionesSeleccionadasReader seleccionadas, IProgramaRepository programas, IOfertaRepository ofertas,
        IBecasVigentesReader becas, IUniversidadAliadaRepository universidades, IGeneradorDeCartaDeOtorgamiento cartas,
        IAlmacenDeDocumentos almacen, ICompensaciones compensaciones, IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _seleccionadas = seleccionadas;
        _programas = programas;
        _ofertas = ofertas;
        _becas = becas;
        _universidades = universidades;
        _cartas = cartas;
        _almacen = almacen;
        _compensaciones = compensaciones;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result<EmisionDeOfertaDto>> Handle(EmitirOfertaCommand cmd, CancellationToken ct)
    {
        // Precondiciones (CA-34.3, CA-34.4, INV-OFE-02).
        var s = await _seleccionadas.ObtenerAsync(cmd.PostulacionId, ct);
        if (s is null || s.ProgramaId != cmd.ProgramaId) return Fallo(OfertaErrors.PostulacionNoSeleccionada);
        if (s.TieneDiscrepancia) return Fallo(OfertaErrors.PostulacionConDiscrepancia);
        if (await _ofertas.ExisteVigenteParaPostulacionAsync(s.PostulacionId, ct)) return Fallo(OfertaErrors.YaExisteParaLaPostulacion);

        // Programa bloqueado (HU-33): la reserva se decide con datos transaccionales.
        var programa = await _programas.ObtenerParaReservarAsync(cmd.ProgramaId, ct);
        if (programa is null) return Fallo(ProgramaErrors.NoEncontrado);
        var esCoordinador = string.Equals(_actual.Rol, TiposDeUsuario.Coordinador, StringComparison.OrdinalIgnoreCase);
        if (esCoordinador && !programa.EsResponsable(_actual.UsuarioId)) return Fallo(ProgramaErrors.AccesoDenegado);
        if (programa.Estado != EstadoPrograma.Vigente) return Fallo(ProgramaErrors.NoVigente);
        if (programa.Configuracion?.Plazos?.DiasParaResponderOferta is not { } dias) return Fallo(OfertaErrors.ProgramaSinConfiguracion);

        // Paso 2 (FA-1, CA-34.5): no doble beneficio con las becas vigentes de este momento.
        var becas = await _becas.DelPostulanteAsync(s.PostulanteId, null, ct);
        var doble = ServicioDeNoDobleBeneficio.Verificar(becas, programa.Cobertura is CoberturaTotal, programa.PermiteAcumulacion, s.PeriodoAcademicoId);
        if (doble.Impide)
        {
            await _seleccionadas.RetirarDeLaBandejaAsync(s.PostulacionId, ct);
            await PublicarAsync(new PostulacionRechazadaPorDobleBeneficio(s.PostulacionId, s.PostulanteId, programa.Id, s.CicloId,
                doble.Regla!.Value.ToString(), doble.Causante!.ProgramaId, _reloj.Ahora), ct);
            return Result.Success(EmisionDeOfertaDto.NoEmitida(s.PostulacionId, "NoDobleBeneficio"));
        }

        // Paso 3 (FA-3): monto del primer periodo con el costo vigente.
        var universidad = programa.Cobertura is CoberturaMontoFijo
            ? await _universidades.ObtenerPorIdAsync(s.UniversidadId, ct)
            : await _universidades.ObtenerParaCostoAsync(s.UniversidadId, ct);
        if (universidad is null) return Fallo(UniversidadErrors.NoEncontrada);
        var costo = universidad.ObtenerCosto(s.CarreraId, s.PeriodoAcademicoId)?.Monto;
        var monto = CalculadoraDeMontoDeOferta.Calcular(programa.Cobertura, costo);
        if (monto.EsFallo)
        {
            await PublicarAsync(new CostoDeMatriculaFaltante(s.UniversidadId, s.CarreraId, s.PeriodoAcademicoId, programa.Id, s.PostulacionId,
                "Emisión de oferta", _reloj.Ahora), ct);
            return Result.Success(EmisionDeOfertaDto.NoEmitida(s.PostulacionId, "CostoDeMatriculaFaltante"));
        }

        // Paso 4 (FA-2, CA-34.6): reserva de presupuesto y cupo; el rechazo queda en la bitácora.
        var ofertaId = Guid.NewGuid();
        var reserva = programa.Reservar(new SolicitudDeReserva(OrigenDeReserva.Oferta, ofertaId, s.PeriodoAcademicoId, monto.Valor.Valor, ofertaId), _reloj.Ahora);
        if (reserva.EsFallo) return Fallo(reserva.Error);
        if (!reserva.Valor.Aceptada)
        {
            await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, programa, Justificacion, ct);
            return Result.Success(EmisionDeOfertaDto.NoEmitida(s.PostulacionId, reserva.Valor.Motivo!.Value.ToString(), reserva.Valor.Disponible));
        }

        // Pasos 5–7 (FA-4, CA-34.7): la carta se genera y se guarda; si falla, se revierte todo (también la reserva).
        var condiciones = programa.Configuracion.Condiciones.Select(TextosDeLaCarta.TextoDeCondicion).ToList();
        var duracion = programa.Duracion.Valor;
        var limite = FechaLimite(_reloj.Ahora, dias);
        ReferenciaDeArchivo carta;
        try
        {
            var pdf = _cartas.Generar(new DatosDeLaCarta(s.NombreDelPostulante, s.Identificacion, programa.Nombre.Valor, universidad.Nombre.Valor,
                universidad.Carreras.FirstOrDefault(c => c.Id == s.CarreraId)?.Nombre.Valor ?? "—", TextosDeLaCarta.TextoDeCobertura(programa.Cobertura),
                monto.Valor.Valor, duracion, condiciones, programa.ExigeCompromiso, limite));
            carta = await _almacen.GuardarAsync(pdf, $"cartas/{programa.Id}/{ofertaId}.pdf", "application/pdf", ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Fallo(OfertaErrors.CartaNoGuardada);
        }
        _compensaciones.Agregar(token => _almacen.EliminarAsync(carta.Ruta, token));

        // Paso 8: la oferta Emitida con lo prometido copiado.
        var oferta = OfertaDeBeca.Emitir(ofertaId,
            new DatosDeOferta(s.PostulacionId, s.CicloId, programa.Id, s.PostulanteId, s.UniversidadId, s.CarreraId, s.PeriodoAcademicoId, s.Origen),
            programa.Cobertura.Tipo, costo?.Valor, monto.Valor, duracion, condiciones, programa.ExigeCompromiso, dias, carta,
            reserva.Valor.ReservaId!.Value, _reloj.Ahora);
        if (oferta.EsFallo) return Fallo(oferta.Error);

        await _ofertas.AgregarAsync(oferta.Valor, ct);
        await _seleccionadas.RetirarDeLaBandejaAsync(s.PostulacionId, ct);
        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, programa, Justificacion, ct);
        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, oferta.Valor, Justificacion, ct);

        return Result.Success(new EmisionDeOfertaDto(s.PostulacionId, true, oferta.Valor.Id, oferta.Valor.MontoPorPeriodo.Valor,
            oferta.Valor.FechaLimiteDeRespuesta, null, reserva.Valor.Disponible));
    }

    private Task PublicarAsync<TEvento>(TEvento evento, CancellationToken ct) where TEvento : DomainEvent
        => _publisher.Publish((object)new DomainEventNotification<TEvento>(evento, _actual.UsuarioId, _actual.Rol, Justificacion), ct);

    private static Result<EmisionDeOfertaDto> Fallo(Error error) => Result.Failure<EmisionDeOfertaDto>(error);

    /// <summary>INV-OFE-09: la misma regla del agregado, para imprimirla en la carta antes de crear la oferta.</summary>
    private static DateTimeOffset FechaLimite(DateTimeOffset ahora, int dias)
    {
        var dia = FechaDeCaracas.De(ahora).AddDays(dias);
        return new DateTimeOffset(dia.Year, dia.Month, dia.Day, 23, 59, 59, FechaDeCaracas.Desfase);
    }
}

/// <summary>HU-34 paso 6: textos de la carta y de las condiciones copiadas en la oferta.</summary>
public static class TextosDeLaCarta
{
    public static string TextoDeCobertura(Cobertura cobertura) => cobertura switch
    {
        CoberturaParcial p => $"Cobertura parcial ({p.Porcentaje} %)",
        CoberturaMontoFijo => "Monto fijo por periodo",
        _ => "Cobertura total"
    };

    public static string TextoDeCondicion(CondicionDePermanencia c)
    {
        var limites = (c.Minimo, c.Maximo) switch
        {
            ({ } min, { } max) => $": entre {min:0.##} y {max:0.##}",
            ({ } min, null) => $": mínimo {min:0.##}",
            (null, { } max) => $": máximo {max:0.##}",
            _ => string.Empty
        };
        return $"{c.Nombre}{limites}{(c.Obligatoria ? " (obligatoria)" : string.Empty)}";
    }
}

// ── Bandeja de postulaciones seleccionadas (paso 1) ────────────────────────────

[RequiereTipoDeUsuario(TiposDeUsuario.Coordinador, TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.EmitirOfertas, PermisosDeProgramas.AprobarProgramas)]
public sealed record PostulacionesSeleccionadasQuery(Guid ProgramaId)
    : IRequest<Result<IReadOnlyList<PostulacionSeleccionada>>>, IOperacionDelPrograma;

public sealed class PostulacionesSeleccionadasHandler
    : IRequestHandler<PostulacionesSeleccionadasQuery, Result<IReadOnlyList<PostulacionSeleccionada>>>
{
    private readonly IPostulacionesSeleccionadasReader _seleccionadas;

    public PostulacionesSeleccionadasHandler(IPostulacionesSeleccionadasReader seleccionadas) => _seleccionadas = seleccionadas;

    public async Task<Result<IReadOnlyList<PostulacionSeleccionada>>> Handle(PostulacionesSeleccionadasQuery query, CancellationToken ct)
        => Result.Success(await _seleccionadas.PendientesDelProgramaAsync(query.ProgramaId, ct));
}

// ── Bitácora (RN-03) ───────────────────────────────────────────────────────────

public sealed class OfertaEmitidaBitacoraHandler(IBitacora bitacora) : INotificationHandler<DomainEventNotification<OfertaEmitida>>
{
    public Task Handle(DomainEventNotification<OfertaEmitida> n, CancellationToken ct)
    {
        var e = n.DomainEvent;
        return bitacora.RegistrarAsync(new BitacoraEntry(nameof(OfertaEmitida), n.ActorId, n.ActorRol, e.OcurridoEn, e.OfertaId,
            n.Justificacion, new { e.ProgramaId, e.PostulacionId, e.PeriodoAcademicoId, e.MontoPorPeriodo, e.DuracionEnPeriodos, e.FechaLimiteDeRespuesta, e.Origen }), ct);
    }
}

public sealed class PostulacionRechazadaPorDobleBeneficioBitacoraHandler(IBitacora bitacora)
    : INotificationHandler<DomainEventNotification<PostulacionRechazadaPorDobleBeneficio>>
{
    public Task Handle(DomainEventNotification<PostulacionRechazadaPorDobleBeneficio> n, CancellationToken ct)
    {
        var e = n.DomainEvent;
        return bitacora.RegistrarAsync(new BitacoraEntry(nameof(PostulacionRechazadaPorDobleBeneficio), n.ActorId, n.ActorRol, e.OcurridoEn,
            e.PostulacionId, "No doble beneficio (HU-34 FA-1).", new { e.ProgramaId, e.Regla, e.ProgramaDeLaBecaVigente }), ct);
    }
}

public sealed class CostoDeMatriculaFaltanteBitacoraHandler(IBitacora bitacora) : INotificationHandler<DomainEventNotification<CostoDeMatriculaFaltante>>
{
    public Task Handle(DomainEventNotification<CostoDeMatriculaFaltante> n, CancellationToken ct)
    {
        var e = n.DomainEvent;
        return bitacora.RegistrarAsync(new BitacoraEntry(nameof(CostoDeMatriculaFaltante), n.ActorId, n.ActorRol, e.OcurridoEn, e.UniversidadId,
            n.Justificacion, new { e.CarreraId, e.PeriodoAcademicoId, e.ProgramaId, e.PostulacionId, e.OperacionBloqueada }), ct);
    }
}
