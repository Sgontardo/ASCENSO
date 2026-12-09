using Ascenso.Administracion.Domain.Calendario;
using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Application.Calendario;

/// <summary>Repositorio de la única instancia del calendario académico.</summary>
public interface ICalendarioAcademicoRepository
{
    /// <summary>El calendario con todos sus periodos; si todavía no existe, uno nuevo ya registrado.</summary>
    Task<CalendarioAcademico> ObtenerAsync(CancellationToken ct = default);
}

/// <summary>
/// Pregunta a las Áreas 1, 3 y 5 si un periodo tiene ciclos, programas o becas ligados (CA-78.6).
/// Devuelve null si no se pudo verificar: en ese caso no se elimina (fallo cerrado).
/// </summary>
public interface IConsultaDeUsoDePeriodo
{
    Task<bool?> EstaLigadoAsync(CodigoDePeriodo codigo, CancellationToken ct = default);
}

/// <summary>Fecha de hoy en la zona horaria de la Fundación (los periodos cambian a su medianoche).</summary>
public interface IFechaDeLaFundacion
{
    DateOnly Hoy { get; }
}

/// <summary>Lado de lectura del calendario (CQRS): sin seguimiento de cambios ni transacción.</summary>
public interface ILecturaDelCalendario
{
    Task<IReadOnlyList<PeriodoDto>> ListarAsync(DateOnly? desde, DateOnly? hasta, CancellationToken ct = default);
    Task<PeriodoDto?> ActualAsync(CancellationToken ct = default);
    Task<PeriodoDto?> PorIdAsync(PeriodoId id, CancellationToken ct = default);
    Task<PeriodoDto?> PorCodigoAsync(string codigo, CancellationToken ct = default);
}

/// <summary>
/// Periodo tal como lo ven las demás áreas (servicio abierto): <c>{ id, codigo, fechaInicio, fechaFin, estado }</c>.
/// Es el contrato que ya consumen Postulaciones y Desembolsos.
/// </summary>
public sealed record PeriodoDto(Guid Id, string Codigo, DateOnly FechaInicio, DateOnly FechaFin, EstadoDePeriodo Estado)
{
    public static PeriodoDto Desde(PeriodoAcademico periodo) =>
        new(periodo.Id.Valor, periodo.Codigo.Valor, periodo.Rango.Inicio, periodo.Rango.Fin, periodo.Estado);
}
