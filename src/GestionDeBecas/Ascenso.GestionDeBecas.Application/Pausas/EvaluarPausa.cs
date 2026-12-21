using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Conclusion;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.Pausas;

public interface IAccesoAPausas : IAccesoConsecuencias;
public interface ILectorDeJustificante
{
    Task<Result<Constancia>> Leer(string ruta, CancellationToken ct);
}
public record CasoDePausa(SolicitudDePausa Solicitud, Guid Programa, Guid Persona);
public interface IConsultasDePausa
{
    Task<CasoDePausa[]> Consultar(Guid? id, CancellationToken ct);
    Task<(Guid Solicitud, Guid Beca)[]> PorAplicar(DateOnly hoy, Guid? despues, CancellationToken ct);
}
public record PausaPorEvaluar(Guid SolicitudId, Guid BecaId, Guid ProgramaId, Guid PersonaId, string Motivo,
    DateOnly Inicio, DateOnly Fin, int DuracionEnDias, int DuracionMaximaAplicadaEnDias, string Justificante,
    bool DetalleFinancieroDisponible, bool? HayProgramados);
public record ObtenerPausasPorEvaluar : IRequest<Result<PausaPorEvaluar[]>>;
public record ObtenerJustificante(Guid Id) : IRequest<Result<Constancia>>;
public record AprobarPausa(Guid Id) : IRequest<Result>;
public record RechazarPausa(Guid Id, string? Motivo) : IRequest<Result>;

public sealed class EvaluarPausa(IConsultasDePausa consultas, IAccesoAPausas acceso, IUsuarioActual usuario,
    IBecaRepository repo, IUnidadDeTrabajo unidad, IReloj reloj, TimeZoneInfo zona,
    IConsultaDeDesembolsosPendientes pagos, ILectorDeJustificante archivos)
    : IRequestHandler<ObtenerPausasPorEvaluar, Result<PausaPorEvaluar[]>>,
      IRequestHandler<ObtenerJustificante, Result<Constancia>>, IRequestHandler<AprobarPausa, Result>,
      IRequestHandler<RechazarPausa, Result>
{
    private async Task<Result> Autorizar(CasoDePausa c, bool bandeja, CancellationToken ct)
    {
        var actor = usuario.PersonaId;
        var permiso = bandeja ? await acceso.VerificarVisibilidadAsync(actor, c.Programa, c.Persona, ct)
            : await acceso.VerificarAsync(actor, c.Programa, c.Persona, ct);
        if (permiso.EsFallo) return permiso;
        var conflicto = await acceso.Conflicto(actor, c.Persona, ct);
        if (conflicto.EsFallo) return conflicto.Error;
        return conflicto.Valor ? Error.AccesoDenegado : Result.Exito();
    }

    public async Task<Result<PausaPorEvaluar[]>> Handle(ObtenerPausasPorEvaluar q, CancellationToken ct)
    {
        var filas = new List<PausaPorEvaluar>();
        foreach (var c in await consultas.Consultar(null, ct))
        {
            var permiso = await Autorizar(c, true, ct);
            if (permiso.EsFallo)
            {
                if (permiso.Error.Codigo == Error.AccesoDenegado.Codigo) continue;
                return permiso.Error;
            }
            var p = c.Solicitud;
            bool? hay = null;
            try { hay = await pagos.HayProgramados(p.BecaId, p.PeriodoAcademicoId, ct); }
            catch (Exception ex) when (!ct.IsCancellationRequested &&
                ex is HttpRequestException or TimeoutException or OperationCanceledException or System.Text.Json.JsonException)
            { /* D14 es informativo. */ }
            filas.Add(new(p.Id, p.BecaId, c.Programa, c.Persona, p.Motivo, p.Inicio, p.Fin,
                p.Fin.DayNumber - p.Inicio.DayNumber + 1, p.DuracionMaximaAplicadaEnDias,
                $"/api/seguimiento/pausas/{p.Id}/justificante", hay.HasValue, hay));
        }
        return filas.ToArray();
    }

    private async Task<Result<CasoDePausa>> Resolver(Guid id, CancellationToken ct)
    {
        var c = (await consultas.Consultar(id, ct)).SingleOrDefault();
        if (c == null) return Error.NoEncontrado("Solicitud inexistente.");
        var permiso = await Autorizar(c, false, ct);
        if (permiso.EsFallo) return permiso.Error;
        return c;
    }

    public async Task<Result<Constancia>> Handle(ObtenerJustificante q, CancellationToken ct)
    {
        var r = await Resolver(q.Id, ct);
        if (r.EsFallo) return r.Error;
        if (r.Valor.Solicitud.Estado != EstadoSolicitudDePausa.Pendiente) return Error.AccesoDenegado;
        return await archivos.Leer(r.Valor.Solicitud.Justificante, ct);
    }

    public Task<Result> Handle(AprobarPausa q, CancellationToken ct) => Decidir(q.Id, true, null, ct);
    public Task<Result> Handle(RechazarPausa q, CancellationToken ct) => Decidir(q.Id, false, q.Motivo, ct);

    private async Task<Result> Decidir(Guid id, bool aprobar, string? motivo, CancellationToken ct)
    {
        var r = await Resolver(id, ct);
        if (r.EsFallo) return r.Error;
        var c = r.Valor;
        if (!aprobar && string.IsNullOrWhiteSpace(motivo)) return Error.Validacion("Indique el motivo de rechazo.");
        await unidad.IniciarTransaccionAsync(ct);
        try
        {
            var b = await repo.ObtenerPorIdConBloqueoAsync(new BecaId(c.Solicitud.BecaId), ct);
            if (b == null || b.ProgramaId.Valor != c.Programa || b.PersonaId.Valor != c.Persona)
                return Error.Conflicto("La beca cambió.");
            var ahora = TimeZoneInfo.ConvertTime(reloj.Ahora, zona);
            var decision = ContextoDeDecision.Crear(usuario.PersonaId, "Coordinador", ahora,
                aprobar ? Beca.MotivoOperativo : motivo);
            if (decision.EsFallo) return decision.Error;
            var resultado = aprobar ? b.AprobarPausa(id, DateOnly.FromDateTime(ahora.Date), decision.Valor)
                : b.RechazarPausa(id, motivo, decision.Valor);
            if (resultado.EsFallo) return resultado;
            await repo.GuardarAsync(b, ct);
            await unidad.ConfirmarAsync(ct);
            return Result.Exito();
        }
        finally { await unidad.RevertirAsync(CancellationToken.None); }
    }
}
