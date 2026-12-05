using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;

namespace Ascenso.Desembolsos.Application.Calendario;

/// <summary>Bandeja "Becas por programar". Sin periodo, usa el periodo actual.</summary>
public sealed record ObtenerBecasPorProgramar(string? Periodo) : IConsulta<IReadOnlyList<BecaPorProgramarDto>>;

/// <summary>Vista previa del calendario según la modalidad. No guarda nada.</summary>
public sealed record ProponerCalendario(Guid BecaId, ModalidadDePago Modalidad) : IConsulta<PropuestaDeCalendarioDto>;

public sealed record DesembolsoPropuestoDto(decimal Monto, string Moneda, DateOnly Fecha, string DestinatarioTipo);

public sealed record PropuestaDeCalendarioDto(
    Guid BecaId, string Periodo, string Modalidad, decimal MontoAprobado, string Moneda,
    IReadOnlyList<DesembolsoPropuestoDto> Desembolsos);
