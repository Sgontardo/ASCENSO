using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Application.Recordatorios;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Consultas;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using MediatR;

namespace Ascenso.Comunicaciones.Application.Consultas;

// HU-65: el postulante o becario abre, escribe y cierra. HU-66: el Coordinador (o el alterno, o el Administrador
// financiero si se derivó) ve su bandeja, responde, deriva y cierra.

public sealed record AbrirConsulta(string? TipoDeExpediente, Guid ExpedienteId, string? Asunto, string? Texto, Guid? IdCliente,
    ArchivoSubido? Adjunto) : IRequest<Result<ConsultaDto>>, IComando;

public sealed record EscribirEnConsulta(Guid ConsultaId, string? Texto, Guid? IdCliente, ArchivoSubido? Adjunto)
    : IRequest<Result<MensajeDto>>, IComando;

public sealed record ResponderConsulta(Guid ConsultaId, string? Texto, Guid? IdCliente, ArchivoSubido? Adjunto)
    : IRequest<Result<MensajeDto>>, IComando;

public sealed record DerivarConsulta(Guid ConsultaId, string? Rol) : IRequest<Result<ConsultaDto>>, IComando;

public sealed record CerrarConsulta(Guid ConsultaId) : IRequest<Result<ConsultaDto>>, IComando;

/// <summary>Proceso del sistema (cada hora): consultas Abiertas por más días hábiles que el límite del programa (FA-1).</summary>
public sealed record DetectarConsultasSinRespuesta : IRequest<Result<int>>, IComando;

public sealed record ObtenerConsulta(Guid ConsultaId) : IRequest<Result<ConsultaDto>>, IConsulta;

public sealed record MisConsultas : IRequest<Result<IReadOnlyList<ResumenDeConsultaDto>>>, IConsulta;

public sealed record BandejaDeConsultas(string? Estado, Guid? ProgramaId) : IRequest<Result<IReadOnlyList<ResumenDeConsultaDto>>>, IConsulta;

public sealed record DescargarAdjuntoDeConsulta(Guid ConsultaId, Guid MensajeId) : IRequest<Result<ArchivoDeConsulta>>, IConsulta;

/// <summary>Tras confirmar un cambio, lo empuja en tiempo real al solicitante y a los responsables.</summary>
public sealed record AvisarCambioDeConsulta(Guid ConsultaId, Guid? MensajeId) : IRequest<Result>, IConsulta;

public sealed record ArchivoDeConsulta(string Nombre, string TipoDeContenido, byte[] Contenido);

internal sealed class CasosDeConsultas :
    IRequestHandler<AbrirConsulta, Result<ConsultaDto>>,
    IRequestHandler<EscribirEnConsulta, Result<MensajeDto>>,
    IRequestHandler<ResponderConsulta, Result<MensajeDto>>,
    IRequestHandler<DerivarConsulta, Result<ConsultaDto>>,
    IRequestHandler<CerrarConsulta, Result<ConsultaDto>>,
    IRequestHandler<DetectarConsultasSinRespuesta, Result<int>>,
    IRequestHandler<ObtenerConsulta, Result<ConsultaDto>>,
    IRequestHandler<MisConsultas, Result<IReadOnlyList<ResumenDeConsultaDto>>>,
    IRequestHandler<BandejaDeConsultas, Result<IReadOnlyList<ResumenDeConsultaDto>>>,
    IRequestHandler<DescargarAdjuntoDeConsulta, Result<ArchivoDeConsulta>>,
    IRequestHandler<AvisarCambioDeConsulta, Result>
{
    public const string AvisoCerrada = "La consulta está cerrada. Si necesita algo más, abra una nueva consulta sobre el mismo expediente.";

    private readonly IConsultasRepository _consultas;
    private readonly IExpedientesConocidos _expedientes;
    private readonly IConflictosConocidos _conflictos;
    private readonly IAdjuntosDeConsultas _adjuntos;
    private readonly IPoliticaDeAdjuntos _politicaDeAdjuntos;
    private readonly ILecturaDeConsultas _lectura;
    private readonly IEmisorDeConsultas _emisor;
    private readonly IPoliticasDeComunicacionRepository _politicas;
    private readonly IHorarioDeLaFundacion _horario;
    private readonly AccesoAConsultas _acceso;
    private readonly IAutorizacion _autorizacion;
    private readonly IUsuarioActual _usuario;
    private readonly IReloj _reloj;

    public CasosDeConsultas(IConsultasRepository consultas, IExpedientesConocidos expedientes, IConflictosConocidos conflictos,
        IAdjuntosDeConsultas adjuntos, IPoliticaDeAdjuntos politicaDeAdjuntos, ILecturaDeConsultas lectura, IEmisorDeConsultas emisor,
        IPoliticasDeComunicacionRepository politicas, IHorarioDeLaFundacion horario, IDirectorioDeDestinatarios directorio,
        IUsuarioActual usuario, IReloj reloj, IAutorizacion autorizacion)
    {
        _consultas = consultas;
        _expedientes = expedientes;
        _conflictos = conflictos;
        _adjuntos = adjuntos;
        _politicaDeAdjuntos = politicaDeAdjuntos;
        _lectura = lectura;
        _emisor = emisor;
        _politicas = politicas;
        _horario = horario;
        _usuario = usuario;
        _reloj = reloj;
        _autorizacion = autorizacion;
        _acceso = new AccesoAConsultas(directorio, conflictos, autorizacion);
    }

    public async Task<Result<ConsultaDto>> Handle(AbrirConsulta comando, CancellationToken ct)
    {
        if (!Enum.TryParse<TipoDeExpediente>(comando.TipoDeExpediente, ignoreCase: true, out var tipo) || !Enum.IsDefined(tipo))
            return ConsultasErrors.TipoDeExpedienteInvalido;
        if (comando.IdCliente is { } idCliente && await _consultas.AbiertaConIdClienteAsync(_usuario.Id, idCliente, ct) is { } repetida)
            return Dto(repetida);
        if (await _expedientes.DelSolicitanteAsync(_usuario.Id, tipo, comando.ExpedienteId, ct) is not { } propio)
            return ConsultasErrors.ExpedienteNoEncontrado;

        var adjunto = Adjunto(comando.Adjunto);
        if (adjunto.EsFallo) return adjunto.Error;
        var consulta = Consulta.Abrir(propio.Solicitante, propio.Expediente, comando.Asunto, comando.Texto, adjunto.Valor, comando.IdCliente,
            _reloj.Ahora);
        if (consulta.EsFallo) return consulta.Error;
        var guardado = await GuardarAdjuntoAsync(consulta.Valor.Id, adjunto.Valor, comando.Adjunto, ct);
        if (guardado.EsFallo) return guardado.Error;
        _consultas.Agregar(consulta.Valor);
        return Dto(consulta.Valor);
    }

    public async Task<Result<MensajeDto>> Handle(EscribirEnConsulta comando, CancellationToken ct)
    {
        if (await _consultas.ObtenerAsync(comando.ConsultaId, ct) is not { } consulta || consulta.SolicitanteId != _usuario.Id)
            return ConsultasErrors.NoEncontrada;
        var adjunto = Adjunto(comando.Adjunto);
        if (adjunto.EsFallo) return adjunto.Error;
        var mensaje = consulta.EscribirComoSolicitante(_usuario.Id, comando.Texto, adjunto.Valor, comando.IdCliente, _reloj.Ahora);
        if (mensaje.EsFallo) return mensaje.Error;
        if (mensaje.Valor.AdjuntoId == adjunto.Valor?.Id)
        {
            var guardado = await GuardarAdjuntoAsync(consulta.Id, adjunto.Valor, comando.Adjunto, ct);
            if (guardado.EsFallo) return guardado.Error;
        }
        return Dto(mensaje.Valor);
    }

    public async Task<Result<MensajeDto>> Handle(ResponderConsulta comando, CancellationToken ct)
    {
        var atendible = await Atendible(comando.ConsultaId, ct);
        if (atendible.EsFallo) return atendible.Error;
        var (consulta, rol) = atendible.Valor;
        var adjunto = Adjunto(comando.Adjunto);
        if (adjunto.EsFallo) return adjunto.Error;
        var mensaje = consulta.Responder(_usuario.Id, rol, comando.Texto, adjunto.Valor, comando.IdCliente, _reloj.Ahora);
        if (mensaje.EsFallo) return mensaje.Error;
        if (mensaje.Valor.AdjuntoId == adjunto.Valor?.Id)
        {
            var guardado = await GuardarAdjuntoAsync(consulta.Id, adjunto.Valor, comando.Adjunto, ct);
            if (guardado.EsFallo) return guardado.Error;
        }
        return Dto(mensaje.Valor);
    }

    public async Task<Result<ConsultaDto>> Handle(DerivarConsulta comando, CancellationToken ct)
    {
        var atendible = await Atendible(comando.ConsultaId, ct);
        if (atendible.EsFallo) return atendible.Error;
        var (consulta, rol) = atendible.Valor;
        if (rol == Consulta.RolAdministradorFinanciero) return Error.AccesoDenegado;
        var derivada = consulta.Derivar(comando.Rol ?? string.Empty, _usuario.Id, _reloj.Ahora);
        return derivada.EsFallo ? derivada.Error : Dto(consulta);
    }

    public async Task<Result<ConsultaDto>> Handle(CerrarConsulta comando, CancellationToken ct)
    {
        if (await _consultas.ObtenerAsync(comando.ConsultaId, ct) is not { } consulta) return ConsultasErrors.NoEncontrada;
        var esSolicitante = consulta.SolicitanteId == _usuario.Id;
        if (!esSolicitante)
        {
            var rol = await _acceso.RolParaAtenderAsync(consulta.ProgramaId, consulta.PersonaId, consulta.DerivadaA, _usuario.Id, _usuario.Rol, ct);
            if (rol.EsFallo) return rol.Error;
        }
        var cierre = consulta.Cerrar(_usuario.Id, esSolicitante, _reloj.Ahora);
        return cierre.EsFallo ? cierre.Error : Dto(consulta);
    }

    public async Task<Result<int>> Handle(DetectarConsultasSinRespuesta comando, CancellationToken ct)
    {
        var ahora = _reloj.Ahora;
        var avisadas = 0;
        foreach (var id in await _consultas.AbiertasSinAvisoAsync(ct))
        {
            if (await _consultas.ObtenerAsync(id, ct) is not { } consulta) continue;
            var limite = await LimiteAsync(consulta.ProgramaId, ct);
            if (consulta.DetectarSinRespuesta(DiasHabiles(consulta.EsperandoDesde, ahora), limite, ahora)) avisadas++;
        }
        return avisadas;
    }

    public async Task<Result<ConsultaDto>> Handle(ObtenerConsulta consulta, CancellationToken ct)
    {
        if (await _consultas.ObtenerAsync(consulta.ConsultaId, ct) is not { } encontrada) return ConsultasErrors.NoEncontrada;
        if (encontrada.SolicitanteId == _usuario.Id) return Dto(encontrada);
        // Un postulante o becario que pide una consulta ajena recibe 404 sin consultar autorización (FA-2).
        if (_usuario.Rol is "Postulante" or "Becario" or "BecarioA") return ConsultasErrors.NoEncontrada;
        var rol = await _acceso.RolParaAtenderAsync(encontrada.ProgramaId, encontrada.PersonaId, encontrada.DerivadaA, _usuario.Id, _usuario.Rol, ct);
        return rol.EsFallo ? rol.Error : Dto(encontrada);
    }

    public async Task<Result<IReadOnlyList<ResumenDeConsultaDto>>> Handle(MisConsultas consulta, CancellationToken ct) =>
        Result.Exito(await _lectura.DelSolicitanteAsync(_usuario.Id, ct));

    /// <summary>Solo las de su alcance (CA-66.4), sin las de solicitantes con quienes declaró conflicto; Abiertas primero.</summary>
    public async Task<Result<IReadOnlyList<ResumenDeConsultaDto>>> Handle(BandejaDeConsultas consulta, CancellationToken ct)
    {
        EstadoDeConsulta? estado = null;
        if (!string.IsNullOrWhiteSpace(consulta.Estado))
        {
            if (!Enum.TryParse<EstadoDeConsulta>(consulta.Estado, ignoreCase: true, out var elegido) || !Enum.IsDefined(elegido))
                return Error.Validacion("El estado debe ser Abierta, Respondida o Cerrada.");
            estado = elegido;
        }

        var contexto = await _autorizacion.ObtenerAsync(_usuario.Id, _usuario.Rol, ct);
        if (contexto.EsFallo) return contexto.Error;
        var acceso = contexto.Valor;
        if (!acceso.Tiene(PermisosDeComunicaciones.ResponderConsultas)) return Error.AccesoDenegado;

        var esFinanciero = acceso.Tipo == Consulta.RolAdministradorFinanciero;
        var comoAlterno = (await _conflictos.PersonasComoAlternoAsync(_usuario.Id, ct)).ToHashSet();
        if (acceso.PostulantesComoAlterno is { } alternosRemotos) comoAlterno.UnionWith(alternosRemotos);
        var excluidas = (await _conflictos.PersonasConConflictoAsync(_usuario.Id, ct)).ToHashSet();
        if (acceso.PersonasConConflicto is { } conflictosRemotos) excluidas.UnionWith(conflictosRemotos);

        var visibles = new List<ResumenDeConsulta>();
        foreach (var fila in await _lectura.CandidatasDeBandejaAsync(estado, consulta.ProgramaId, ct))
        {
            var ve = esFinanciero
                ? fila.DerivadaA == Consulta.RolAdministradorFinanciero
                : comoAlterno.Contains(fila.PersonaId)
                  || (!excluidas.Contains(fila.PersonaId) && acceso.CubrePrograma(fila.ProgramaId));
            if (ve) visibles.Add(fila);
        }

        var ahora = _reloj.Ahora;
        var resultado = new List<ResumenDeConsultaDto>();
        foreach (var fila in visibles.OrderBy(f => f.Estado == EstadoDeConsulta.Abierta ? 0 : 1).ThenBy(f => f.EsperandoDesde))
        {
            int? dias = fila.Estado == EstadoDeConsulta.Abierta ? DiasHabiles(fila.EsperandoDesde, ahora) : null;
            var resaltada = dias is { } d && d > await LimiteAsync(fila.ProgramaId, ct);
            resultado.Add(new ResumenDeConsultaDto(fila.Id, fila.Asunto, fila.Estado.ToString(), fila.TipoDeExpediente.ToString(), fila.ExpedienteId,
                fila.ProgramaId, fila.DerivadaA, fila.UltimoMensaje, fila.UltimoMensajeEn,
                fila.Estado == EstadoDeConsulta.Abierta ? fila.EsperandoDesde : null, dias, resaltada));
        }
        return resultado;
    }

    public async Task<Result<ArchivoDeConsulta>> Handle(DescargarAdjuntoDeConsulta consulta, CancellationToken ct)
    {
        var visible = await Handle(new ObtenerConsulta(consulta.ConsultaId), ct);
        if (visible.EsFallo) return visible.Error;
        var adjunto = visible.Valor.Mensajes.FirstOrDefault(m => m.Id == consulta.MensajeId)?.Adjunto;
        if (adjunto is null) return ConsultasErrors.NoEncontrada;
        var lectura = await _adjuntos.LeerAsync(consulta.ConsultaId, adjunto.Id, ct);
        if (lectura.EsFallo) return lectura.Error;
        if (lectura.Valor is not { } contenido) return ConsultasErrors.NoEncontrada;
        return new ArchivoDeConsulta(adjunto.Nombre, adjunto.TipoDeContenido, contenido);
    }

    public async Task<Result> Handle(AvisarCambioDeConsulta aviso, CancellationToken ct)
    {
        if (await _consultas.ObtenerAsync(aviso.ConsultaId, ct) is not { } consulta) return Result.Exito();
        var responsables = await _acceso.ResponsablesAsync(consulta.ProgramaId, consulta.PersonaId, ct);
        var usuarios = new HashSet<UsuarioId> { consulta.SolicitanteId };
        if (responsables.EsExito) usuarios.UnionWith(responsables.Valor.Responsables);
        var mensaje = consulta.Mensajes.FirstOrDefault(m => m.Id == aviso.MensajeId);
        await _emisor.EmitirAsync(new CambioDeConsultaDto(consulta.Id, consulta.ProgramaId, consulta.Estado.ToString(),
                mensaje is null ? null : Dto(mensaje)), usuarios, consulta.DerivadaA == Consulta.RolAdministradorFinanciero, ct);
        return Result.Exito();
    }

    private async Task<Result<(Consulta Consulta, string Rol)>> Atendible(Guid id, CancellationToken ct)
    {
        if (await _consultas.ObtenerAsync(id, ct) is not { } consulta) return ConsultasErrors.NoEncontrada;
        var rol = await _acceso.RolParaAtenderAsync(consulta.ProgramaId, consulta.PersonaId, consulta.DerivadaA, _usuario.Id, _usuario.Rol, ct);
        return rol.EsFallo ? rol.Error : (consulta, rol.Valor);
    }

    private async Task<int> LimiteAsync(Guid programaId, CancellationToken ct) =>
        (await _politicas.ObtenerAsync(programaId, ct))?.DiasSinRespuesta ?? PoliticaDeComunicacion.DiasSinRespuestaPorDefecto;

    private int DiasHabiles(DateTimeOffset desde, DateTimeOffset hasta) =>
        CalendarioHabil.DiasHabilesEntre(_horario.ALaHoraLocal(desde).DateTime, _horario.ALaHoraLocal(hasta).DateTime,
            _horario.Feriados);

    private Result<AdjuntoDeMensaje?> Adjunto(ArchivoSubido? archivo)
    {
        if (archivo is null) return Result.Exito<AdjuntoDeMensaje?>(null);
        var adjunto = AdjuntoDeMensaje.Crear(archivo.Nombre, archivo.Contenido, _politicaDeAdjuntos.TamanoMaximoEnBytes);
        return adjunto.EsFallo ? adjunto.Error : adjunto.Valor;
    }

    private async Task<Result> GuardarAdjuntoAsync(Guid consultaId, AdjuntoDeMensaje? adjunto, ArchivoSubido? archivo,
        CancellationToken ct)
    {
        if (adjunto is null || archivo is null) return Result.Exito();
        return await _adjuntos.GuardarAsync(consultaId, adjunto.Id, adjunto.TipoDeContenido, archivo.Contenido, ct);
    }

    internal static MensajeDto Dto(MensajeDeConsulta m) => new(m.Id, m.RolDelAutor, !m.EsDelSolicitante, m.Texto,
        m.AdjuntoId is { } id ? new AdjuntoDto(id, m.NombreDelAdjunto!, m.TipoDelAdjunto!) : null, m.EnviadoEn, m.IdCliente);

    internal static ConsultaDto Dto(Consulta c) => new(c.Id, c.Asunto, c.Estado.ToString(), c.TipoDeExpediente.ToString(), c.ExpedienteId,
        c.ProgramaId, c.DerivadaA, c.CreadaEn, c.CerradaEn, c.Estado != EstadoDeConsulta.Cerrada,
        c.Estado == EstadoDeConsulta.Cerrada ? AvisoCerrada : null, c.Mensajes.OrderBy(m => m.EnviadoEn).Select(Dto).ToList());
}
