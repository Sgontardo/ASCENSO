using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

namespace Ascenso.GestionDeBecas.Domain.Seguimiento;

public record AvisoDeReporte(Guid BecaId, Guid BecarioId, Guid PersonaId, Guid ProgramaId, Guid PeriodoAcademicoId,
    string Periodo, int DiasDeAtraso, int NumeroDeAviso, DateTimeOffset Instante, Guid? CoordinadorId,
    DateOnly FechaLimiteDeEntrega, string AccionRequerida);
public record ReporteAcademicoNoEntregado(Guid AgregadoId, ContextoDeDecision Decision, AvisoDeReporte Contenido)
    : EventoDeDominio(Decision.Instante), IEventoConDecision;

public sealed partial class SeguimientoAcademico
{
    static readonly Guid Sistema = new("ec79481f-206f-4f8c-9081-9c6a798b4302");
    DateOnly? ultimoDia;
    int numero;
    Guid ultimoEvento;
    bool propuesta;

    public void RestaurarAvisos(DateOnly dia, int cantidad, Guid evento, bool propuestaExistente)
    {
        if (numero != 0 || cantidad < 1 || evento == Guid.Empty) throw new InvalidOperationException();
        (ultimoDia, numero, ultimoEvento, propuesta) = (dia, cantidad, evento, propuestaExistente);
    }

    public bool CorrespondeAviso(DateOnly hoy, int intervalo) =>
        intervalo > 0 && hoy > limite && Vigente?.Estado is not ("Recibido" or "Evaluado") &&
        (ultimoDia == null || hoy.DayNumber - ultimoDia.Value.DayNumber >= intervalo);

    public ReporteAcademicoNoEntregado Avisar(DateOnly hoy, int intervalo, DateTimeOffset ahora,
        Guid becario, Guid persona, Guid programa, Guid? coordinador)
    {
        if (!CorrespondeAviso(hoy, intervalo)) throw new InvalidOperationException("Aviso no aplicable.");
        var decision = ContextoDeDecision.Crear(Sistema, "Sistema", ahora, "Venció el plazo de entrega del reporte académico.").Valor;
        var evento = new ReporteAcademicoNoEntregado(Id, decision, new(becaId, becario, persona, programa,
            periodoId, periodo, hoy.DayNumber - limite.DayNumber, ++numero, ahora, coordinador, limite,
            Vigente?.Estado == "Pendiente" ? "Completar las condiciones pendientes del reporte" : "Entregar el reporte académico"));
        ultimoDia = hoy;
        ultimoEvento = evento.EventoId;
        Registrar(evento);
        return evento;
    }

    public ConsecuenciaPropuesta? Proponer(ConsecuenciaDePermanencia? consecuencia)
    {
        if (numero < 3 || propuesta || consecuencia == null || Vigente?.Estado is "Recibido" or "Evaluado") return null;
        propuesta = true;
        return new(Guid.NewGuid(), Id, "ReporteNoEntregado", ultimoEvento, consecuencia.Value, "Pendiente");
    }
}
