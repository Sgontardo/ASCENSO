using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;

namespace Ascenso.Desembolsos.Application.Calendario;

/// <summary>Un desembolso pedido por el Administrador financiero. Solo el tipo de destinatario: el id sale de la beca.</summary>
public sealed record DesembolsoSolicitado(decimal Monto, DateOnly Fecha, TipoDeDestinatario Destinatario);

public sealed record ProgramarCalendario(
    Guid BecaId, ModalidadDePago Modalidad, IReadOnlyList<DesembolsoSolicitado> Desembolsos)
    : IComando<CalendarioDto>;

public sealed record AgregarDesembolsoAlCalendario(Guid BecaId, DesembolsoSolicitado Desembolso)
    : IComando<CalendarioDto>;

public sealed record DesembolsoDto(
    Guid Id, decimal Monto, string Moneda, DateOnly Fecha,
    string DestinatarioTipo, Guid DestinatarioId, string Estado);

public sealed record CalendarioDto(
    Guid CalendarioId, Guid BecaId, Guid BecarioId, string Periodo, string Modalidad,
    decimal MontoAprobado, string Moneda, IReadOnlyList<DesembolsoDto> Desembolsos);

internal static class CalendarioMapeo
{
    public static CalendarioDto ADto(CalendarioDeDesembolsos c) => new(
        c.Id.Valor, c.BecaId.Valor, c.BecarioId.Valor, c.Periodo.Codigo, c.Modalidad.ToString(),
        c.MontoAprobadoDelPeriodo.Monto, c.MontoAprobadoDelPeriodo.Moneda,
        c.Desembolsos.Select(d => new DesembolsoDto(
            d.Id.Valor, d.Monto.Monto, d.Monto.Moneda, d.FechaProgramada,
            d.Destinatario.Tipo.ToString(), d.Destinatario.Id, d.Estado.ToString())).ToList());
}
