using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.Pausas;

public interface IPausasDelTitular
{
    Task<Result<Guid>> Seleccionar(Guid persona, Guid? beca, Guid? solicitud, CancellationToken ct);
}

public record SolicitarPausa(Guid? BecaId, string Motivo, DateOnly Inicio, DateOnly Fin, Constancia Archivo)
    : IRequest<Result<PausaDto>>;
public record RetirarSolicitudDePausa(Guid SolicitudId, Guid? BecaId) : IRequest<Result>;
public record ObtenerMisPausas(Guid? BecaId) : IRequest<Result<MisPausas>>;
public record MisPausas(Guid BecaId, string EstadoBeca, int? DuracionMaximaDePausaEnDias,
    bool MaximoDisponible, bool PuedeSolicitar, PausaDto[] Solicitudes);
public record PausaDto(Guid SolicitudId, Guid BecaId, string Estado, string Motivo, DateOnly Inicio, DateOnly Fin,
    int DuracionEnDias, int DuracionMaximaAplicadaEnDias, bool Urgente, DateTimeOffset SolicitadaEn,
    DateTimeOffset? RetiradaEn, bool TieneJustificante, bool PuedeRetirar)
{
    public static PausaDto De(SolicitudDePausa p, EstadoBeca estado) =>
        new(p.Id, p.BecaId, p.Estado.ToString(), p.Motivo, p.Inicio, p.Fin, p.Fin.DayNumber - p.Inicio.DayNumber + 1,
            p.DuracionMaximaAplicadaEnDias, p.Urgente, p.SolicitadaEn, p.RetiradaEn, true,
            !estado.EsFinal() && p.Estado == EstadoSolicitudDePausa.Pendiente);
}

public sealed class OperacionesDePausa(IPausasDelTitular consultas, IUsuarioActual usuario, IBecaRepository repo,
    IUnidadDeTrabajo unidad, IConfiguracionDelPrograma programas, IAlmacenDeArchivos archivos,
    IReloj reloj, TimeZoneInfo zona, PoliticaDeUrgenciaDePausa urgencia)
    : IRequestHandler<SolicitarPausa, Result<PausaDto>>, IRequestHandler<ObtenerMisPausas, Result<MisPausas>>,
      IRequestHandler<RetirarSolicitudDePausa, Result>
{
    private static readonly Error Inexistente = Error.NoEncontrado("Beca o solicitud inexistente.");
    private DateOnly Hoy(DateTimeOffset instante) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instante, zona).DateTime);

    private async Task<Result<Beca>> Obtener(Guid? id, CancellationToken ct)
    {
        var seleccion = await consultas.Seleccionar(usuario.PersonaId, id, null, ct);
        if (seleccion.EsFallo) return seleccion.Error;
        var beca = await repo.ObtenerPorIdAsync(new BecaId(seleccion.Valor), ct);
        if (beca == null || beca.PersonaId.Valor != usuario.PersonaId) return Inexistente;
        return beca;
    }

    private async Task<(int? Maximo, Guid Coordinador)> Configuracion(Beca b, CancellationToken ct)
    {
        var cfg = await programas.Obtener(b.ProgramaId.Valor, b.UniversidadId.Valor, ct);
        if (cfg.EsFallo || cfg.Valor.DuracionMaximaDePausaEnDias is not > 0 || cfg.Valor.CoordinadorId == Guid.Empty)
            return default;
        return (cfg.Valor.DuracionMaximaDePausaEnDias, cfg.Valor.CoordinadorId);
    }

    public async Task<Result<MisPausas>> Handle(ObtenerMisPausas q, CancellationToken ct)
    {
        var lectura = await Obtener(q.BecaId, ct);
        if (lectura.EsFallo) return lectura.Error;
        var b = lectura.Valor;
        var cfg = await Configuracion(b, ct);
        var puede = cfg.Maximo.HasValue && b.Estado is (EstadoBeca.Activa or EstadoBeca.Renovada)
            && !b.SolicitudesDePausa.Any(p => p.Estado == EstadoSolicitudDePausa.Pendiente);
        return new MisPausas(b.Id.Valor, b.Estado.ToString(), cfg.Maximo, cfg.Maximo.HasValue, puede,
            b.SolicitudesDePausa.OrderByDescending(p => p.SolicitadaEn).Select(p => PausaDto.De(p, b.Estado)).ToArray());
    }

    public async Task<Result<PausaDto>> Handle(SolicitarPausa q, CancellationToken ct)
    {
        if (!q.Archivo.Valida()) return Error.Validacion("Adjunte un justificante PDF, JPEG o PNG de hasta 10 MiB.");
        var lectura = await Obtener(q.BecaId, ct);
        if (lectura.EsFallo) return lectura.Error;
        var previa = lectura.Valor;
        var cfg = await Configuracion(previa, ct);
        if (cfg.Maximo is not int maximo)
            return new Error("Seguimiento.Dependencia", "Duración máxima o coordinador de pausa indisponible.");
        var id = Guid.NewGuid();
        var extension = Path.GetExtension(q.Archivo.Nombre).TrimStart('.').ToLowerInvariant();
        Result<SolicitudDePausa> Crear(Beca b, bool registrar)
        {
            var ahora = reloj.Ahora;
            var hoy = Hoy(ahora);
            var decision = ContextoDeDecision.Crear(usuario.PersonaId, "Becario", ahora, "Solicitud de pausa").Valor;
            return b.SolicitarPausa(id, q.Motivo, q.Inicio, q.Fin, extension, maximo, hoy, cfg.Coordinador,
                urgencia.EsUrgente(hoy, q.Inicio), decision, registrar);
        }

        var candidata = Crear(previa, false);
        if (candidata.EsFallo) return candidata.Error;
        var confirmada = false;
        try
        {
            try { await archivos.Subir(candidata.Valor.Justificante, q.Archivo, ct); }
            catch (IOException) { return new Error("Seguimiento.Dependencia", "No se pudo guardar el justificante."); }

            await unidad.IniciarTransaccionAsync(ct);
            var b = await repo.ObtenerPorIdConBloqueoAsync(previa.Id, ct);
            if (b == null || b.PersonaId.Valor != usuario.PersonaId) return Inexistente;
            if (b.PeriodoAcademicoId != previa.PeriodoAcademicoId)
                return Error.Conflicto("El periodo cambió durante la carga. Vuelva a solicitar la pausa.");
            var resultado = Crear(b, true);
            if (resultado.EsFallo) return resultado.Error;
            await repo.GuardarAsync(b, ct);
            await unidad.ConfirmarAsync(ct);
            confirmada = true;
            return PausaDto.De(resultado.Valor, b.Estado);
        }
        finally { if (!confirmada) await unidad.RevertirAsync(CancellationToken.None); }
    }

    public async Task<Result> Handle(RetirarSolicitudDePausa q, CancellationToken ct)
    {
        var seleccion = await consultas.Seleccionar(usuario.PersonaId, q.BecaId, q.SolicitudId, ct);
        if (seleccion.EsFallo) return seleccion.Error;
        await unidad.IniciarTransaccionAsync(ct);
        try
        {
            var b = await repo.ObtenerPorIdConBloqueoAsync(new BecaId(seleccion.Valor), ct);
            if (b == null || b.PersonaId.Valor != usuario.PersonaId) return Inexistente;
            var decision = ContextoDeDecision.Crear(usuario.PersonaId, "Becario", reloj.Ahora, "Retiro de solicitud de pausa");
            var resultado = b.RetirarSolicitudDePausa(q.SolicitudId, decision.Valor);
            if (resultado.EsFallo) return resultado;
            await repo.GuardarAsync(b, ct);
            await unidad.ConfirmarAsync(ct);
            return Result.Exito();
        }
        finally { await unidad.RevertirAsync(CancellationToken.None); }
    }
}
