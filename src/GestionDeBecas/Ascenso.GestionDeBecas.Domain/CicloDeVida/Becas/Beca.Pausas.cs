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
}
