using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

public sealed partial class Beca
{
    private readonly List<SolicitudDePausa> _pausas = [];
    public IReadOnlyList<SolicitudDePausa> SolicitudesDePausa => _pausas.AsReadOnly();

    public Result<SolicitudDePausa> SolicitarPausa(Guid id, string motivo, DateOnly inicio, DateOnly fin,
        string extension, int maximo, DateOnly hoy, Guid coordinador, bool urgente, ContextoDeDecision decision,
        bool registrar = true)
    {
        if (decision.ActorId != PersonaId.Valor) return Error.AccesoDenegado;
        if (Estado is not (EstadoBeca.Activa or EstadoBeca.Renovada))
            return Error.Conflicto($"La beca en estado {Estado} no admite pausas.");
        if (_pausas.Any(p => p.Estado == EstadoSolicitudDePausa.Pendiente || p.Id == id))
            return Error.Conflicto("Ya existe una solicitud de pausa pendiente o registrada con ese identificador.");
        if (id == Guid.Empty || coordinador == Guid.Empty || string.IsNullOrWhiteSpace(motivo))
            return Error.Validacion("Se requiere motivo, identificador y coordinador.");
        if (extension is not ("pdf" or "jpg" or "jpeg" or "png"))
            return Error.Validacion("Adjunte un justificante PDF, JPEG o PNG.");
        var duracion = PoliticaDeDuracionDePausa.Validar(hoy, inicio, fin, maximo,
            _pausas.Where(p => p.Estado == EstadoSolicitudDePausa.Aprobada).Select(p => (p.Inicio, p.Fin)));
        if (duracion.EsFallo) return duracion.Error;
        var ruta = $"becas/{Id.Valor}/periodos/{PeriodoAcademicoId}/pausas/{id}/justificante.{extension}";
        var solicitud = new SolicitudDePausa(id, Id.Valor, PeriodoAcademicoId, motivo.Trim(), inicio, fin,
            ruta, maximo, coordinador, urgente, decision.ActorId, decision.Instante.ToUniversalTime());
        if (!registrar) return solicitud;
        _pausas.Add(solicitud);
        Registrar(new PausaSolicitada(id, Id.Valor, BecarioId.Valor, PersonaId.Valor, ProgramaId.Valor,
            coordinador, inicio, fin, urgente, decision));
        return solicitud;
    }

    public Result RetirarSolicitudDePausa(Guid id, ContextoDeDecision decision)
    {
        if (decision.ActorId != PersonaId.Valor) return Error.AccesoDenegado;
        var indice = _pausas.FindIndex(p => p.Id == id);
        if (indice < 0) return Error.NoEncontrado("Solicitud inexistente.");
        var p = _pausas[indice];
        if (Estado.EsFinal() || p.Estado != EstadoSolicitudDePausa.Pendiente)
            return Error.Conflicto("Solo se puede retirar una solicitud Pendiente de una beca no finalizada.");
        _pausas[indice] = p with { Estado = EstadoSolicitudDePausa.Retirada,
            RetiradaPor = decision.ActorId, RetiradaEn = decision.Instante.ToUniversalTime() };
        Registrar(new SolicitudDePausaRetirada(id, Id.Valor, BecarioId.Valor, PersonaId.Valor, ProgramaId.Valor,
            p.CoordinadorId, p.Inicio, p.Fin, decision));
        return Result.Exito();
    }

    public const string MotivoOperativo = "Pausa solicitada aprobada";
    public const string Regreso = "presentar constancia de reincorporación y matrícula al terminar la pausa";

    private Result<int> Pendiente(Guid id)
    {
        var i = _pausas.FindIndex(p => p.Id == id);
        if (i < 0) return Error.NoEncontrado("Solicitud inexistente.");
        if (Estado is not (EstadoBeca.Activa or EstadoBeca.Renovada) ||
            _pausas[i].Estado != EstadoSolicitudDePausa.Pendiente)
            return Error.Conflicto("La beca o la solicitud ya no admite evaluación.");
        return i;
    }

    public Result RechazarPausa(Guid id, string? motivo, ContextoDeDecision decision)
    {
        if (string.IsNullOrWhiteSpace(motivo)) return Error.Validacion("Indique el motivo de rechazo.");
        var indice = Pendiente(id);
        if (indice.EsFallo) return indice.Error;
        var p = _pausas[indice.Valor];
        _pausas[indice.Valor] = p with { Estado = EstadoSolicitudDePausa.Rechazada,
            DecididaPor = decision.ActorId, DecididaEn = decision.Instante.ToUniversalTime(), MotivoRechazo = motivo.Trim() };
        Registrar(new PausaRechazada(id, Id.Valor, BecarioId.Valor, PersonaId.Valor, ProgramaId.Valor,
            decision.ActorId, p.Inicio, p.Fin, motivo.Trim(), decision));
        return Result.Exito();
    }

    public Result AprobarPausa(Guid id, DateOnly hoy, ContextoDeDecision decision)
    {
        var indice = Pendiente(id);
        if (indice.EsFallo) return indice.Error;
        var p = _pausas[indice.Valor];
        if (p.Fin <= hoy) return Error.Conflicto("El fin de la pausa debe ser posterior a hoy.");
        var aprobada = p with { Estado = EstadoSolicitudDePausa.Aprobada,
            DecididaPor = decision.ActorId, DecididaEn = decision.Instante.ToUniversalTime() };
        // Suspender valida antes de mutar. No registrar la aprobación hasta que tenga éxito.
        if (p.Inicio <= hoy)
        {
            var resultado = SuspenderPorPausa(aprobada, decision);
            if (resultado.EsFallo) return resultado.Error;
            aprobada = resultado.Valor;
        }
        _pausas[indice.Valor] = aprobada;
        Registrar(new PausaAprobada(id, Id.Valor, BecarioId.Valor, PersonaId.Valor, ProgramaId.Valor,
            decision.ActorId, p.Inicio, p.Fin, decision));
        return Result.Exito();
    }

    private Result<SolicitudDePausa> SuspenderPorPausa(SolicitudDePausa p, ContextoDeDecision decision)
    {
        var r = Suspender(TipoDeSuspension.PausaSolicitada, MotivoOperativo, Regreso, p.Fin, false, decision);
        if (r.EsFallo) return r.Error;
        return p with { AplicadaEn = decision.Instante.ToUniversalTime(), SuspensionId = SuspensionVigente!.Id };
    }

    public Result AplicarPausa(Guid id, DateOnly hoy, ContextoDeDecision decision)
    {
        var i = _pausas.FindIndex(p => p.Id == id);
        if (i < 0) return Error.NoEncontrado("Solicitud inexistente.");
        var p = _pausas[i];
        if (p.Estado != EstadoSolicitudDePausa.Aprobada || p.Inicio > hoy)
            return Error.Conflicto("La pausa aún no se puede aplicar.");
        if (p.AplicadaEn != null || p.NoAplicableEn != null) return Result.Exito();
        if (Estado is not (EstadoBeca.Activa or EstadoBeca.Renovada) || p.Fin <= hoy)
        {
            var causa = p.Fin <= hoy ? "Plazo vencido" : Estado.ToString();
            _pausas[i] = p with { NoAplicableEn = decision.Instante.ToUniversalTime(), CausaNoAplicacion = causa };
            Registrar(new PausaNoAplicada(id, Id.Valor, BecarioId.Valor, PersonaId.Valor, ProgramaId.Valor,
                p.DecididaPor ?? p.CoordinadorId, p.Inicio, p.Fin, causa, decision));
            return Result.Exito();
        }
        var resultado = SuspenderPorPausa(p, decision);
        if (resultado.EsFallo) return resultado.Error;
        _pausas[i] = resultado.Valor;
        return Result.Exito();
    }
}
