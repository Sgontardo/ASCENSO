using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using FluentValidation;
using MediatR;

namespace Ascenso.Comunicaciones.Application.Recordatorios;

/// <summary>Abre, cumple o anula los plazos que indica un evento de otra área. Idempotente; devuelve cuántos tocó.</summary>
public sealed record AplicarEventoDePlazos(Guid EventoId, string Tipo, JsonElement Contenido) : IRequest<Result<int>>, IComando;

/// <summary>Si hoy toca recordar el plazo, crea la notificación y anota la antelación. Devuelve si recordó.</summary>
public sealed record RecordarPlazo(Guid PlazoId) : IRequest<Result<bool>>, IComando;

/// <summary>El Coordinador del programa o la Dirección cambian los días de antelación (FA-2, CA-63.3).</summary>
public sealed record CambiarAntelacionesDelPrograma(Guid ProgramaId, IReadOnlyList<int>? Dias)
    : IRequest<Result<PoliticaDeComunicacionDto>>, IComando;

/// <summary>HU-64 CA-64.1: si el lote de asignaciones del evaluador ya se cerró, le envía un solo aviso con la cantidad.</summary>
public sealed record AvisarAsignacionesAlComite(Guid PlazoId) : IRequest<Result<bool>>, IComando;

/// <summary>HU-64 CA-64.2 a CA-64.4: recuerda al evaluador sus pendientes; el último recordatorio es urgente.</summary>
public sealed record RecordarAlComite(Guid PlazoId) : IRequest<Result<bool>>, IComando;

/// <summary>HU-64 FA-4: el Coordinador del programa o la Dirección cambian las horas de antelación del comité.</summary>
public sealed record CambiarAntelacionesDelComite(Guid ProgramaId, IReadOnlyList<int>? Horas)
    : IRequest<Result<PoliticaDeComunicacionDto>>, IComando;

/// <summary>HU-66 FA-1: el Coordinador del programa o la Dirección cambian los días hábiles sin respuesta de las consultas.</summary>
public sealed record CambiarDiasSinRespuestaDelPrograma(Guid ProgramaId, int Dias) : IRequest<Result<PoliticaDeComunicacionDto>>, IComando;

internal sealed class ValidadorDeCambioDeAntelaciones : AbstractValidator<CambiarAntelacionesDelPrograma>
{
    public ValidadorDeCambioDeAntelaciones()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("Indique el programa.");
        RuleFor(c => c.Dias).NotNull().WithMessage(RecordatoriosErrors.CantidadDeAntelacionesInvalida.Descripcion);
    }
}

internal sealed class ValidadorDeCambioDeAntelacionesDelComite : AbstractValidator<CambiarAntelacionesDelComite>
{
    public ValidadorDeCambioDeAntelacionesDelComite()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("Indique el programa.");
        RuleFor(c => c.Horas).NotNull().WithMessage(RecordatoriosErrors.CantidadDeHorasInvalida.Descripcion);
    }
}

internal sealed class ValidadorDeDiasSinRespuesta : AbstractValidator<CambiarDiasSinRespuestaDelPrograma>
{
    public const string CodigoDiasSinRespuesta = "Validacion.DiasSinRespuesta";

    public ValidadorDeDiasSinRespuesta()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("Indique el programa.");
        RuleFor(c => c.Dias).InclusiveBetween(1, PoliticaDeComunicacion.DiasSinRespuestaMaximo)
            .WithErrorCode(CodigoDiasSinRespuesta)
            .WithMessage($"Los días sin respuesta van de 1 a {PoliticaDeComunicacion.DiasSinRespuestaMaximo}.");
    }
}

internal sealed class ManejadoresDeRecordatorios :
    IRequestHandler<AplicarEventoDePlazos, Result<int>>,
    IRequestHandler<RecordarPlazo, Result<bool>>,
    IRequestHandler<CambiarAntelacionesDelPrograma, Result<PoliticaDeComunicacionDto>>,
    IRequestHandler<AvisarAsignacionesAlComite, Result<bool>>,
    IRequestHandler<RecordarAlComite, Result<bool>>,
    IRequestHandler<CambiarAntelacionesDelComite, Result<PoliticaDeComunicacionDto>>,
    IRequestHandler<CambiarDiasSinRespuestaDelPrograma, Result<PoliticaDeComunicacionDto>>
{
    /// <summary>Las asignaciones de un evaluador que llegan con menos de un minuto entre sí forman un solo lote.</summary>
    public static readonly TimeSpan VentanaDelLote = TimeSpan.FromMinutes(1);

    private const string RolDireccion = "Direccion";
    private const string RolCoordinador = "Coordinador";

    private readonly CatalogoDePlazos _catalogo;
    private readonly IPlazosRepository _plazos;
    private readonly IPoliticasDeComunicacionRepository _politicas;
    private readonly CreadorDeNotificaciones _creador;
    private readonly IDirectorioDeDestinatarios _directorio;
    private readonly IHorarioDeLaFundacion _horario;
    private readonly IUsuarioActual _usuario;
    private readonly IReloj _reloj;
    private readonly IAutorizacion _autorizacion;
    private readonly IBecasVigentesParaPlazos? _becasVigentes;

    public ManejadoresDeRecordatorios(CatalogoDePlazos catalogo, IPlazosRepository plazos,
        IPoliticasDeComunicacionRepository politicas, INotificacionesRepository notificaciones,
        IDirectorioDeDestinatarios directorio, ICanalesDelPrograma canalesDelPrograma, IHorarioDeLaFundacion horario,
        IUsuarioActual usuario, IReloj reloj, IAutorizacion autorizacion, IBecasVigentesParaPlazos? becasVigentes = null)
    {
        _catalogo = catalogo;
        _plazos = plazos;
        _politicas = politicas;
        _directorio = directorio;
        _horario = horario;
        _usuario = usuario;
        _reloj = reloj;
        _autorizacion = autorizacion;
        _becasVigentes = becasVigentes;
        _creador = new CreadorDeNotificaciones(notificaciones, directorio, canalesDelPrograma, reloj);
    }

    public async Task<Result<int>> Handle(AplicarEventoDePlazos comando, CancellationToken ct)
    {
        IReadOnlyList<AccionSobrePlazo> acciones;
        try
        {
            acciones = _catalogo.Traducir(comando.Tipo, comando.Contenido);
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException)
        {
            return Error.Validacion(ex.Message); // evento ilegible: no se reintenta
        }

        var ahora = _reloj.Ahora;
        var tocados = 0;
        foreach (var accion in acciones)
        {
            if (accion.Operacion == OperacionSobrePlazo.QuitarEvaluacion)
            {
                foreach (var plazo in await _plazos.PendientesConEvaluacionAsync(accion.EvaluacionId, ct))
                    plazo.QuitarEvaluacion(accion.EvaluacionId, ahora);
                tocados++;
                continue;
            }

            if (accion.Operacion == OperacionSobrePlazo.AnularPorResponsable)
            {
                foreach (var plazo in await _plazos.PendientesDelComiteDelResponsableAsync(accion.ResponsableId, ct))
                    plazo.Anular(ahora);
                tocados++;
                continue;
            }

            if (accion.Operacion == OperacionSobrePlazo.AnularPorBecario)
            {
                var programaDelBecario = accion.ProgramaId == Guid.Empty ? (Guid?)null : accion.ProgramaId;
                foreach (var plazo in await _plazos.PendientesDelBecarioAsync(accion.ResponsableId, programaDelBecario, ct))
                    plazo.Anular(ahora);
                tocados++;
                continue;
            }

            if (accion.Operacion == OperacionSobrePlazo.AbrirParaBecasVigentes)
            {
                var fechaDeApertura = accion.FechaSoloDia is { } fechaSoloDia
                    ? _horario.FinDelDiaLocal(fechaSoloDia)
                    : accion.FechaLimite;
                var periodoAcademicoId = accion.PeriodoAcademicoId ?? accion.ReferenciaId;
                if (periodoAcademicoId == Guid.Empty)
                    return Error.Validacion("AbrirParaBecasVigentes requiere periodoAcademicoId.");
                IReadOnlyList<BecaVigente> becas;
                if (accion.BecaId is { } becaDirecta && accion.BecarioId is { } becarioDirecto)
                {
                    var programaDeLaBeca = accion.ProgramaIdOpcional
                                           ?? (accion.ProgramaId != Guid.Empty ? accion.ProgramaId : Guid.Empty);
                    becas = new[] { new BecaVigente(becaDirecta, becarioDirecto, programaDeLaBeca) };
                }
                else
                {
                    becas = _becasVigentes is null
                        ? Array.Empty<BecaVigente>()
                        : await _becasVigentes.VigentesAsync(accion.ProgramaIdOpcional, ct);
                }

                foreach (var beca in becas)
                {
                    var referencia = accion.Tipo == TipoDePlazo.VentanaDeRenovacion
                        ? CatalogoDePlazos.ReferenciaDeVentanaDeRenovacion(beca.BecaId, periodoAcademicoId)
                        : CatalogoDePlazos.ReferenciaDeReporteAcademico(beca.BecaId, periodoAcademicoId);
                    if (await _plazos.ExisteCumplidoAsync(accion.Tipo, referencia, ct))
                        continue;

                    var pendientesDeLaBeca = await _plazos.PendientesDeAsync(accion.Tipo, referencia, ct);
                    if (pendientesDeLaBeca.Count > 0)
                    {
                        foreach (var pendiente in pendientesDeLaBeca)
                            pendiente.Reprogramar(fechaDeApertura, ahora);
                        continue;
                    }

                    var programaId = beca.ProgramaId != Guid.Empty ? beca.ProgramaId : accion.ProgramaId;
                    var abierto = Plazo.Abrir(accion.Tipo, TipoDeDestinatario.Becario, beca.BecarioId, referencia,
                        programaId, fechaDeApertura, ahora, accion.Periodo);
                    if (abierto.EsFallo)
                        return abierto.Error;
                    _plazos.Agregar(abierto.Valor);
                }
                tocados++;
                continue;
            }

            var pendientes = await _plazos.PendientesDeAsync(accion.Tipo, accion.ReferenciaId, ct);
            var fechaLimite = accion.FechaSoloDia is { } soloDia
                ? _horario.FinDelDiaLocal(soloDia)
                : accion.FechaLimite;
            switch (accion.Operacion)
            {
                case OperacionSobrePlazo.AgregarEvaluacion:
                    var delComite = pendientes.FirstOrDefault();
                    if (delComite is null)
                    {
                        var abierto = Plazo.Abrir(accion.Tipo, accion.TipoDeResponsable, accion.ResponsableId, accion.ReferenciaId,
                            accion.ProgramaId, accion.FechaLimite, ahora);
                        if (abierto.EsFallo)
                            return abierto.Error;
                        delComite = abierto.Valor;
                        _plazos.Agregar(delComite);
                    }
                    delComite.AgregarEvaluacion(accion.EvaluacionId, accion.FechaLimite, accion.Avisar, ahora, accion.LoteId);
                    break;
                case OperacionSobrePlazo.Abrir when pendientes.Count > 0:
                    foreach (var plazo in pendientes)
                        plazo.Reprogramar(fechaLimite, ahora);
                    break;
                case OperacionSobrePlazo.Abrir:
                    var nuevo = Plazo.Abrir(accion.Tipo, accion.TipoDeResponsable, accion.ResponsableId, accion.ReferenciaId,
                        accion.ProgramaId, fechaLimite, ahora, accion.Periodo);
                    if (nuevo.EsFallo)
                        return nuevo.Error;
                    _plazos.Agregar(nuevo.Valor);
                    break;
                case OperacionSobrePlazo.Cumplir:
                    foreach (var plazo in pendientes)
                        plazo.Cumplir(ahora);
                    break;
                case OperacionSobrePlazo.Anular:
                    foreach (var plazo in pendientes)
                        plazo.Anular(ahora);
                    break;
            }
            tocados++;
        }
        return tocados;
    }

    public async Task<Result<bool>> Handle(RecordarPlazo comando, CancellationToken ct)
    {
        if (await _plazos.ObtenerAsync(new PlazoId(comando.PlazoId), ct) is not { } plazo)
            return RecordatoriosErrors.PlazoNoEncontrado;
        if (plazo.Tipo == TipoDePlazo.RevisionDelComite)
            return false; // el comité se recuerda por horas (RecordarAlComite)

        var ahora = _reloj.Ahora;
        var hoy = _horario.Hoy;
        var politica = await _politicas.ObtenerAsync(plazo.ProgramaId, ct) ?? PoliticaDeComunicacion.PorDefecto(plazo.ProgramaId, ahora);
        var fechaLimiteLocal = _horario.ALaHoraLocal(plazo.FechaLimite);
        if (plazo.DebeRecordarse(hoy, DateOnly.FromDateTime(fechaLimiteLocal.DateTime), politica.AntelacionesPara(hoy)) is not { } antelacion)
            return false;

        // La referencia del recordatorio es fija por plazo, fecha y antelación: si el proceso se reanuda, el índice
        // único de notificaciones impide duplicarlo (FA-4).
        var evento = new ReferenciaDeEvento(IdDelRecordatorio(plazo, antelacion), "RecordatorioDePlazo", ahora);
        var creada = await _creador.CrearAsync(ContenidoDeRecordatorios.Para(plazo, antelacion, fechaLimiteLocal),
            evento, new HashSet<(UsuarioId, string)>(), ct);
        if (creada.EsFallo)
            return creada.Error;

        plazo.RegistrarRecordatorio(antelacion, ahora);
        return true;
    }

    public async Task<Result<PoliticaDeComunicacionDto>> Handle(CambiarAntelacionesDelPrograma comando, CancellationToken ct)
    {
        var permiso = await PuedeConfigurar(comando.ProgramaId, ct);
        if (permiso.EsFallo)
            return permiso.Error;

        var ahora = _reloj.Ahora;
        var politica = await _politicas.ObtenerAsync(comando.ProgramaId, ct);
        if (politica is null)
        {
            politica = PoliticaDeComunicacion.PorDefecto(comando.ProgramaId, ahora);
            _politicas.Agregar(politica);
        }

        var cambio = politica.CambiarAntelaciones(comando.Dias, _horario.Hoy, ahora);
        return cambio.EsFallo ? cambio.Error : Dto(politica, _horario.Hoy);
    }

    public async Task<Result<bool>> Handle(AvisarAsignacionesAlComite comando, CancellationToken ct)
    {
        if (await _plazos.ObtenerAsync(new PlazoId(comando.PlazoId), ct) is not { } plazo)
            return RecordatoriosErrors.PlazoNoEncontrado;

        var ahora = _reloj.Ahora;
        var lotes = plazo.LotesListosParaAvisar(ahora, VentanaDelLote);
        if (lotes.Count == 0)
            return false;

        foreach (var lote in lotes)
        {
            var clave = lote.LoteId is { } loteId
                ? $"{plazo.Id.Valor:N}|lote|{loteId:N}|{plazo.AvisosEnviados + 1}"
                : $"{plazo.Id.Valor:N}|aviso|{plazo.AvisosEnviados + 1}";
            var evento = new ReferenciaDeEvento(IdFijo(clave), "AsignacionesAlComite", ahora);
            var creada = await _creador.CrearAsync(
                ContenidoDeRecordatorios.AvisoDeAsignaciones(plazo, lote.Cantidad, _horario.ALaHoraLocal(plazo.FechaLimite)),
                evento, new HashSet<(UsuarioId, string)>(), ct);
            if (creada.EsFallo)
                return creada.Error;

            plazo.RegistrarAvisoDeLote(lote.LoteId, ahora);
        }
        return true;
    }

    public async Task<Result<bool>> Handle(RecordarAlComite comando, CancellationToken ct)
    {
        if (await _plazos.ObtenerAsync(new PlazoId(comando.PlazoId), ct) is not { } plazo)
            return RecordatoriosErrors.PlazoNoEncontrado;

        var ahora = _reloj.Ahora;
        var politica = await _politicas.ObtenerAsync(plazo.ProgramaId, ct) ?? PoliticaDeComunicacion.PorDefecto(plazo.ProgramaId, ahora);
        var antelaciones = politica.AntelacionesDelComite;
        if (plazo.DebeRecordarseAlComite(ahora, antelaciones) is not { } recordatorio)
            return false;

        var fechaLocal = _horario.ALaHoraLocal(plazo.FechaLimite);
        var evento = new ReferenciaDeEvento(IdFijo($"{plazo.Id.Valor:N}|{plazo.FechaLimite.UtcTicks}|comite|{recordatorio.Horas}"),
            "RecordatorioAlComite", ahora);
        var creadas = new HashSet<(UsuarioId, string)>();
        var creada = await _creador.CrearAsync(ContenidoDeRecordatorios.RecordatorioAlComite(plazo, recordatorio, fechaLocal), evento, creadas, ct);
        if (creada.EsFallo)
            return creada.Error;
        if (recordatorio.Urgente)
        {
            var copia = await _creador.CrearAsync(ContenidoDeRecordatorios.CopiaAlCoordinador(plazo, recordatorio, fechaLocal), evento, creadas, ct);
            if (copia.EsFallo)
                return copia.Error;
        }

        plazo.RegistrarRecordatorioAlComite(recordatorio, antelaciones, ahora);
        return true;
    }

    public async Task<Result<PoliticaDeComunicacionDto>> Handle(CambiarAntelacionesDelComite comando, CancellationToken ct)
    {
        var permiso = await PuedeConfigurar(comando.ProgramaId, ct);
        if (permiso.EsFallo)
            return permiso.Error;

        var ahora = _reloj.Ahora;
        var politica = await _politicas.ObtenerAsync(comando.ProgramaId, ct);
        if (politica is null)
        {
            politica = PoliticaDeComunicacion.PorDefecto(comando.ProgramaId, ahora);
            _politicas.Agregar(politica);
        }

        var cambio = politica.CambiarAntelacionesDelComite(comando.Horas, ahora);
        return cambio.EsFallo ? cambio.Error : Dto(politica, _horario.Hoy);
    }

    public async Task<Result<PoliticaDeComunicacionDto>> Handle(CambiarDiasSinRespuestaDelPrograma comando, CancellationToken ct)
    {
        var permiso = await PuedeConfigurar(comando.ProgramaId, ct);
        if (permiso.EsFallo)
            return permiso.Error;

        var ahora = _reloj.Ahora;
        var politica = await _politicas.ObtenerAsync(comando.ProgramaId, ct);
        if (politica is null)
        {
            politica = PoliticaDeComunicacion.PorDefecto(comando.ProgramaId, ahora);
            _politicas.Agregar(politica);
        }

        var cambio = politica.CambiarDiasSinRespuesta(comando.Dias, ahora);
        return cambio.EsFallo ? cambio.Error : Dto(politica, _horario.Hoy);
    }

    /// <summary>Configurar la política exige el permiso del catálogo y alcance sobre el programa (HU-76 / HU-77).</summary>
    private async Task<Result> PuedeConfigurar(Guid programaId, CancellationToken ct)
    {
        var contexto = await _autorizacion.ObtenerAsync(_usuario.Id, _usuario.Rol, ct);
        if (contexto.EsFallo)
            return contexto.Error;
        return contexto.Valor.Tiene(PermisosDeComunicaciones.ConfigurarComunicacionesDelPrograma)
               && contexto.Valor.CubrePrograma(programaId)
            ? Result.Exito()
            : Error.AccesoDenegado;
    }

    internal static PoliticaDeComunicacionDto Dto(PoliticaDeComunicacion politica, DateOnly hoy) => new(
        politica.ProgramaId, politica.AntelacionesPara(hoy).Dias, politica.Antelaciones.Dias,
        politica.VigenteDesde > hoy ? politica.VigenteDesde : null, politica.AntelacionesDelComite.Horas, politica.DiasSinRespuesta);

    private static Guid IdDelRecordatorio(Plazo plazo, int antelacion) =>
        IdFijo($"{plazo.Id.Valor:N}|{plazo.FechaLimite.UtcTicks}|{antelacion}");

    private static Guid IdFijo(string clave) => new(SHA256.HashData(Encoding.UTF8.GetBytes(clave)).AsSpan(0, 16));
}
