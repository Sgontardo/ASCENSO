using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Calendario;

public interface IEstrategiaDeCalendario
{
    ModalidadDePago Modalidad { get; }

    Result<IReadOnlyList<DesembolsoPropuesto>> Proponer(
        MontoAprobado aprobado, PeriodoDelCalendario periodo, DestinosDePago destinos);
}

/// <summary>Una cuota por mes: FechaInicio + i meses mientras no pase de FechaFin. La última absorbe el redondeo.</summary>
public sealed class EstrategiaMensual : IEstrategiaDeCalendario
{
    public ModalidadDePago Modalidad => ModalidadDePago.Mensual;

    public Result<IReadOnlyList<DesembolsoPropuesto>> Proponer(
        MontoAprobado aprobado, PeriodoDelCalendario periodo, DestinosDePago destinos)
    {
        var fechas = new List<DateOnly>();
        for (var i = 0; ; i++)
        {
            // Siempre desde el inicio (no acumulativo): 31-ene → 28-feb → 31-mar.
            var fecha = periodo.FechaInicio.AddMonths(i);
            if (fecha > periodo.FechaFin)
                break;
            fechas.Add(fecha);
        }

        var cuotas = aprobado.Monto.Repartir(fechas.Count);
        if (cuotas.EsFallo)
            return cuotas.Error;

        var destinatario = Destinatario.ParaBecario(destinos.BecarioId);
        var propuestas = fechas
            .Select((fecha, i) => new DesembolsoPropuesto(cuotas.Valor[i], fecha, destinatario))
            .ToList();

        return Result.Exito<IReadOnlyList<DesembolsoPropuesto>>(propuestas);
    }
}

/// <summary>Un solo pago al becario por el total, al inicio del periodo.</summary>
public sealed class EstrategiaPorSemestre : IEstrategiaDeCalendario
{
    public ModalidadDePago Modalidad => ModalidadDePago.PorSemestre;

    public Result<IReadOnlyList<DesembolsoPropuesto>> Proponer(
        MontoAprobado aprobado, PeriodoDelCalendario periodo, DestinosDePago destinos) =>
        Result.Exito<IReadOnlyList<DesembolsoPropuesto>>(new[]
        {
            new DesembolsoPropuesto(aprobado.Monto, periodo.FechaInicio, Destinatario.ParaBecario(destinos.BecarioId))
        });
}

/// <summary>Un solo pago a la universidad aliada por el total, al inicio del periodo.</summary>
public sealed class EstrategiaPagoDirectoALaUniversidad : IEstrategiaDeCalendario
{
    public ModalidadDePago Modalidad => ModalidadDePago.PagoDirectoALaUniversidad;

    public Result<IReadOnlyList<DesembolsoPropuesto>> Proponer(
        MontoAprobado aprobado, PeriodoDelCalendario periodo, DestinosDePago destinos)
    {
        if (destinos.UniversidadId is not { } universidad)
            return PlanificacionErrors.SinUniversidadAliada;

        return Result.Exito<IReadOnlyList<DesembolsoPropuesto>>(new[]
        {
            new DesembolsoPropuesto(aprobado.Monto, periodo.FechaInicio, Destinatario.ParaUniversidad(universidad))
        });
    }
}
