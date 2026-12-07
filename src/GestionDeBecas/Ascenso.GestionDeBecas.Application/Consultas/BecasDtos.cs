using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

namespace Ascenso.GestionDeBecas.Application.Consultas;

/// <summary>
/// Respuesta de <c>GET /api/seguimiento/becas/{becaId}/estado-para-pagos</c> para Desembolsos (design.md §6).
/// El estado se serializa siempre con el nombre exacto de <see cref="EstadoBeca"/> en texto (nunca numérico).
/// </summary>
public sealed record EstadoDeBecaParaPagosDto(Guid BecarioId, string Estado)
{
    public static EstadoDeBecaParaPagosDto Desde(Beca beca)
    {
        ArgumentNullException.ThrowIfNull(beca);
        return new EstadoDeBecaParaPagosDto(beca.BecarioId.Valor, beca.Estado.ToString());
    }
}

/// <summary>
/// Respuesta de <c>GET /api/seguimiento/becas/{becaId}</c> para Desembolsos (design.md §6).
/// El estado se serializa siempre como texto.
/// </summary>
public sealed record DetalleDeBecaDto(
    Guid BecarioId,
    Guid ProgramaId,
    Guid UniversidadId,
    string Estado,
    string Periodo,
    decimal MontoAprobadoDelPeriodo,
    bool CompromisoExigido,
    bool CompromisoAprobado,
    long VersionDeEstado)
{
    public static DetalleDeBecaDto Desde(Beca beca)
    {
        ArgumentNullException.ThrowIfNull(beca);
        return new DetalleDeBecaDto(
            beca.BecarioId.Valor,
            beca.ProgramaId.Valor,
            beca.UniversidadId.Valor,
            beca.Estado.ToString(),
            beca.PeriodoActual.Codigo,
            beca.MontoAprobadoDelPeriodo.Monto,
            beca.CompromisoExigido,
            beca.CompromisoAprobado,
            beca.VersionDeEstado);
    }
}
