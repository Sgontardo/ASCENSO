namespace Ascenso.Postulaciones.Application.Postulaciones;

public sealed record ResultadoExterno(Guid EventoId, string Tipo, DateTimeOffset OcurridoEn,
    Guid PostulacionId, Guid ProgramaId, Guid CicloId, Guid PostulanteId, Guid? OfertaId)
{
    public const string Rechazada = "PostulacionRechazada";
    public const string DobleBeneficio = "PostulacionRechazadaPorDobleBeneficio";
    public const string OfertaEmitida = "OfertaEmitida";
}

public interface IResultadosExternos
{
    Task RegistrarAsync(ResultadoExterno evento, CancellationToken ct);
}
