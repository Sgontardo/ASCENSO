using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
namespace Ascenso.GestionDeBecas.Api.Controllers;

public record SolicitudDeConsecuencia(string? Justificacion, ConsecuenciaDePermanencia? NuevaConsecuencia,
    string? Motivo, string? AccionEsperada, DateOnly? FechaDeRevision, bool? RevisionIndefinida, string? Codigo)
{
    internal DatosConsecuencia Datos(Guid id, Guid actor) =>
        new(id, actor, Justificacion, NuevaConsecuencia, Motivo, AccionEsperada, FechaDeRevision, RevisionIndefinida, Codigo);
}

public record DescarteDeConsecuencia(string? Justificacion);
