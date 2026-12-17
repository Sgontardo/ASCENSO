using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Application.Calendario;

public sealed record SuspensionParaPagos(Guid SuspensionId, string Tipo, string Motivo, string AccionEsperada,
    DateOnly? FechaDeRevision, bool RevisionIndefinida);

public sealed record AplicarSuspensionDeBeca(Guid EventoId, BecaId BecaId, long VersionDeEstado,
    long VersionFinancieraAnterior, DateTimeOffset Instante, SuspensionParaPagos Suspension, Guid ProgramaId = default) : IComando;
