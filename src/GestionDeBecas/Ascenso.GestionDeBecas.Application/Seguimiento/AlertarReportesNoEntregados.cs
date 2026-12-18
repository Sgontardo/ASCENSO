using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.Seguimiento;

namespace Ascenso.GestionDeBecas.Application.Seguimiento;

public record OpcionesDeAlertas(int Intervalo = 7, int Lote = 100, string? UrlBase = null);
public record IntervaloAcademico(DateOnly Inicio, DateOnly Fin);
public record CandidatoDeReporte(Guid Id, Guid BecaId, Guid PeriodoId, Guid ProgramaId, Guid UniversidadId,
    string? Tipo, DateTimeOffset? InicioPausa, DateOnly? FinPausa);
public interface IIntervaloAcademico
{
    Task<IntervaloAcademico?> Obtener(Guid periodo, CancellationToken ct);
}
public interface INotificador
{
    Guid Encolar(string tipo, string correlacion, DateTimeOffset ahora, object contenido);
}
public interface IAlertasDeReporte
{
    Task Registrar(CandidatoDeReporte candidato, DateOnly dia, DateTimeOffset ahora, int intervalo,
        ConfiguracionAcademica? configuracion, CancellationToken ct);
    Task Incidencia(CandidatoDeReporte candidato, string causa, DateTimeOffset ahora, CancellationToken ct);
    Task Resumir(DateTimeOffset ahora, CancellationToken ct);
}

public sealed class AlertarReportesNoEntregados(IIntervaloAcademico calendario, IConfiguracionDelPrograma programas,
    IAlertasDeReporte alertas, IReloj reloj, TimeZoneInfo zona, OpcionesDeAlertas opciones)
{
    public async Task Procesar(CandidatoDeReporte c, CancellationToken ct)
    {
        var ahora = reloj.Ahora.ToUniversalTime();
        DateOnly Local(DateTimeOffset t) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(t, zona).DateTime);
        if (c.Tipo == "PausaSolicitada")
        {
            var periodo = await calendario.Obtener(c.PeriodoId, ct);
            if (periodo == null || periodo.Inicio == default || periodo.Fin < periodo.Inicio ||
                c.InicioPausa == null || c.FinPausa == null)
            {
                await alertas.Incidencia(c, "IntervaloAcademico", ahora, ct);
                return;
            }
            if (Local(c.InicioPausa.Value) <= periodo.Inicio && c.FinPausa >= periodo.Fin) return;
        }
        var resultado = await programas.Obtener(c.ProgramaId, c.UniversidadId, ct);
        await alertas.Registrar(c, Local(ahora), ahora, opciones.Intervalo, resultado.EsExito ? resultado.Valor : null, ct);
    }
}
