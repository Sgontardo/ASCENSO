using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using C = Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.ConsecuenciaDePermanencia;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.CicloDeVida;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using MediatR;
namespace Ascenso.GestionDeBecas.Application.Seguimiento;

public record ReferenciaPropuesta(ConsecuenciaPropuesta Propuesta, Guid BecaId, Guid PersonaId, Guid BecarioId,
    Guid ProgramaId, Guid UniversidadId, string Estado, long Version)
{
    public bool Terminal => Estado is "Concluida" or "Revocada";
    public string Motivo => Propuesta.Origen == "ReporteNoEntregado" ? "Reporte académico no entregado" : "Incumplimiento de condiciones académicas";
    public string Accion => Propuesta.Origen == "ReporteNoEntregado" ? "Entregar el reporte académico pendiente." : "Presentar un plan de recuperación académica.";
}

public interface IAccesoConsecuencias : IAutorizacionDeSuspension
{
    Task<Result> VerificarVisibilidadAsync(Guid actor, Guid programa, Guid persona, CancellationToken ct);
    Task<Result<bool>> Conflicto(Guid actor, Guid persona, CancellationToken ct);
}

public record PropuestaBloqueada(SeguimientoAcademico Seguimiento, ConsecuenciaPropuesta Propuesta);
public interface IConsecuencias
{
    Task<ReferenciaPropuesta?> Buscar(Guid id, CancellationToken ct);
    Task<PropuestaBloqueada?> Bloquear(Guid seguimiento, Guid propuesta, Guid beca, CancellationToken ct);
    void Guardar(SeguimientoAcademico seguimiento);
}

public record Antecedente(string Tipo, DateTimeOffset Instante, string? Motivo);
public record DetalleIncumplimiento(string Periodo, Incumplimiento[] Incumplidas, ReporteAcademico? Reporte, Antecedente[] Historial);
public interface IIncumplimientos
{
    Task<ReferenciaPropuesta[]> Pendientes(CancellationToken ct);
    Task<DetalleIncumplimiento?> Detalle(ReferenciaPropuesta fila, CancellationToken ct);
}
