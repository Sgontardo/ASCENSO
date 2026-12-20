namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

public sealed class ReporteFinancieroFila
{
    public DateTimeOffset? ReencoladoEn { get; set; }
    public Guid Id { get; set; }
    public Guid SolicitanteId { get; set; }
    public string Rol { get; set; } = "";
    public string Criterios { get; set; } = "";
    public bool SegundoPlano { get; set; }
    public string Estado { get; set; } = "Pendiente";
    public string? RutaArchivo { get; set; }
    public string? Resultado { get; set; }
    public DateTimeOffset SolicitadoEn { get; set; }
    public DateTimeOffset? IniciadoEn { get; set; }
    public DateTimeOffset? FechaDeCorte { get; set; }
    public DateTimeOffset? ExpiraEn { get; set; }
}
