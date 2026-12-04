namespace Ascenso.Postulaciones.Domain.Comun;

public interface IEventoDeDominio
{
    Guid EventoId { get; }
    DateTimeOffset OcurridoEn { get; }
}
