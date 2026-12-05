using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;

namespace Ascenso.Desembolsos.Api.Http;

public sealed record PropuestaDeCalendarioHttp(ModalidadDePago? Modalidad)
{
    public ProponerCalendario AConsulta(Guid becaId) =>
        new(becaId, Modalidad ?? (ModalidadDePago)(-1));
}

public sealed record ProgramarCalendarioHttp(
    ModalidadDePago? Modalidad,
    IReadOnlyList<DesembolsoSolicitado>? Desembolsos)
{
    public ProgramarCalendario AComando(Guid becaId) =>
        new(becaId, Modalidad ?? (ModalidadDePago)(-1), Desembolsos ?? Array.Empty<DesembolsoSolicitado>());
}
