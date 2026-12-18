using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
namespace Ascenso.GestionDeBecas.Application.Seguimiento;

public static class EvaluarPermanencia
{
    public static void AlRecibir(ContextoReporte b, ConfiguracionAcademica config)
    {
        var s = b.Seguimiento;
        if (s.Vigente is { Estado: "Recibido" } reporte &&
            s.EventosPendientes.Any(x => x is ReporteAcademicoRecibido or ReporteAcademicoCertificadoPorUniversidad))
            s.Evaluar(config, b.BecarioId, b.PersonaId, b.ProgramaId, reporte.EntregadoEn);
    }

    public static Result Corregir(ContextoReporte b, ConfiguracionAcademica config, Guid reporte,
        DatosAcademicos datos, Dictionary<string,string> constancias, ContextoDeDecision decision)
    {
        if (decision.Rol != "Coordinador" || decision.ActorId != config.CoordinadorId || b.Certificado != null ||
            b.Seguimiento.Vigente?.Certificacion != null) return Error.AccesoDenegado;
        var resultado = b.Seguimiento.Recibir(datos, config, constancias, reporte, null,
            DateOnly.FromDateTime(decision.Instante.UtcDateTime), decision, b.BecarioId, b.PersonaId, b.ProgramaId);
        if (resultado.EsExito) AlRecibir(b, config);
        return resultado;
    }
}
