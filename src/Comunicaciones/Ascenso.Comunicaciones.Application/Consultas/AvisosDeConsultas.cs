using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Consultas;
using Ascenso.Comunicaciones.Domain.Notificaciones;

namespace Ascenso.Comunicaciones.Application.Consultas;

/// <summary>
/// Políticas de la consulta (08-agregado-consulta §5), al despacharse sus eventos: consulta nueva o sin respuesta →
/// Coordinador responsable (o alterno; si el responsable tiene conflicto y aún no hay alterno, la Dirección);
/// respuesta → solicitante; derivación → Administrador financiero.
/// </summary>
internal sealed class AvisosDeConsultas :
    IManejadorDeEvento<ConsultaAbierta>,
    IManejadorDeEvento<ConsultaRespondida>,
    IManejadorDeEvento<ConsultaDerivada>,
    IManejadorDeEvento<ConsultaSinRespuestaDetectada>
{
    private readonly IConsultasRepository _consultas;
    private readonly CreadorDeNotificaciones _creador;
    private readonly AccesoAConsultas _acceso;

    public AvisosDeConsultas(IConsultasRepository consultas, INotificacionesRepository notificaciones, IDirectorioDeDestinatarios directorio,
        ICanalesDelPrograma canales, IConflictosConocidos conflictos, IReloj reloj, IAutorizacion autorizacion)
    {
        _consultas = consultas;
        _creador = new CreadorDeNotificaciones(notificaciones, directorio, canales, reloj);
        _acceso = new AccesoAConsultas(directorio, conflictos, autorizacion);
    }

    public async Task<Result> Manejar(ConsultaAbierta evento, CancellationToken ct = default) =>
        await AlResponsable(evento.ConsultaId, evento, "ConsultaRecibida",
            c => $"Recibió una consulta nueva sobre {Expediente(c)}: \"{c.Asunto}\".", "Responda la consulta", ct);

    public async Task<Result> Manejar(ConsultaSinRespuestaDetectada evento, CancellationToken ct = default) =>
        await AlResponsable(evento.ConsultaId, evento, "ConsultaSinRespuesta",
            c => $"La consulta \"{c.Asunto}\" lleva {evento.DiasHabiles} días hábiles sin respuesta.", "Responda la consulta cuanto antes", ct);

    public async Task<Result> Manejar(ConsultaRespondida evento, CancellationToken ct = default)
    {
        if (await _consultas.ObtenerAsync(evento.ConsultaId, ct) is not { } consulta) return Result.Exito();
        var destinatario = consulta.TipoDeSolicitante == TipoDeSolicitante.Becario && consulta.BecarioId is { } becario
            ? DestinatarioSolicitado.Becario(becario)
            : DestinatarioSolicitado.Postulante(consulta.PersonaId);
        return await Crear(new SolicitudDeNotificacion("ConsultaRespondida", destinatario,
            $"La Fundación respondió su consulta \"{consulta.Asunto}\".", "Lea la respuesta", null, Enlace(consulta), consulta.ProgramaId), evento, ct);
    }

    public async Task<Result> Manejar(ConsultaDerivada evento, CancellationToken ct = default)
    {
        if (await _consultas.ObtenerAsync(evento.ConsultaId, ct) is not { } consulta) return Result.Exito();
        return await Crear(new SolicitudDeNotificacion("ConsultaDerivada", DestinatarioSolicitado.ConRol(Consulta.RolAdministradorFinanciero),
            $"Le derivaron una consulta sobre pagos: \"{consulta.Asunto}\".", "Responda la consulta", null, Enlace(consulta),
            consulta.ProgramaId), evento, ct);
    }

    private async Task<Result> AlResponsable(Guid consultaId, IEventoDeDominio evento, string tipo, Func<Consulta, string> queOcurrio,
        string accion, CancellationToken ct)
    {
        if (await _consultas.ObtenerAsync(consultaId, ct) is not { } consulta) return Result.Exito();
        var responsables = await _acceso.ResponsablesAsync(consulta.ProgramaId, consulta.PersonaId, ct);
        if (responsables.EsFallo) return responsables.Error;

        foreach (var responsable in responsables.Valor.Responsables)
        {
            var creado = await Crear(new SolicitudDeNotificacion(tipo, DestinatarioSolicitado.Usuario(responsable.Valor), queOcurrio(consulta),
                accion, null, Enlace(consulta), consulta.ProgramaId), evento, ct);
            if (creado.EsFallo) return creado;
        }
        if (responsables.Valor.HayConflictoSinAlterno)
            return await Crear(new SolicitudDeNotificacion($"{tipo}SinResponsable", DestinatarioSolicitado.ConRol(AccesoAConsultas.RolDireccion),
                "Llegó una consulta de un solicitante con quien el Coordinador del programa declaró un conflicto de interés.",
                "Asigne un responsable alterno", null, "/administracion/conflictos", consulta.ProgramaId), evento, ct);
        return Result.Exito();
    }

    private async Task<Result> Crear(SolicitudDeNotificacion solicitud, IEventoDeDominio evento, CancellationToken ct)
    {
        var creada = await _creador.CrearAsync(solicitud, new ReferenciaDeEvento(evento.EventoId, evento.GetType().Name, evento.OcurridoEn),
            new HashSet<(UsuarioId, string)>(), ct);
        return creada.EsFallo ? creada.Error : Result.Exito();
    }

    private static string Expediente(Consulta c) => c.TipoDeExpediente == TipoDeExpediente.Beca ? "una beca" : "una postulación";

    private static string Enlace(Consulta c) => $"/consultas/{c.Id}";
}
