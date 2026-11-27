namespace Ascenso.Desembolsos.Domain.Comun;

/// <summary>Evento que pertenece a un becario; la bitácora lo usa para llenar becario_id.</summary>
public interface IEventoDeBecario : IEventoDeDominio
{
    BecarioId BecarioId { get; }
}
