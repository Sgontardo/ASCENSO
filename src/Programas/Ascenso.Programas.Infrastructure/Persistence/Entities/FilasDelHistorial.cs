namespace Ascenso.Programas.Infrastructure.Persistence.Entities;

/// <summary>HU-39: postulación en el historial (modelo de lectura).</summary>
public sealed class HistorialPostulacionFila
{
    public Guid PostulacionId { get; set; }
    public Guid PostulanteId { get; set; }
    public string Identificacion { get; set; } = string.Empty;
    public Guid ProgramaId { get; set; }
    public Guid CicloId { get; set; }
    public Guid? PeriodoAcademicoId { get; set; }
    public string Estado { get; set; } = string.Empty;
    public string? Motivo { get; set; }
    public DateTimeOffset RecibidaEn { get; set; }
    public DateTimeOffset ActualizadaEn { get; set; }
}

/// <summary>HU-39: beca en el historial (modelo de lectura).</summary>
public sealed class HistorialBecaFila
{
    public Guid BecaId { get; set; }
    public Guid PostulanteId { get; set; }
    public string Identificacion { get; set; } = string.Empty;
    public Guid ProgramaId { get; set; }
    public Guid PeriodoAcademicoId { get; set; }
    public string Cobertura { get; set; } = string.Empty;
    public bool EsCompleta { get; set; }
    public string Estado { get; set; } = string.Empty;
    public decimal MontoPorPeriodo { get; set; }
    public string? Motivo { get; set; }
    public DateTimeOffset OtorgadaEn { get; set; }
    public DateTimeOffset ActualizadaEn { get; set; }
}

/// <summary>HU-39: desembolso de una beca (Área 4) para el total desembolsado con devoluciones.</summary>
public sealed class HistorialDesembolsoFila
{
    public Guid DesembolsoId { get; set; }
    public Guid? BecaId { get; set; }
    public decimal Monto { get; set; }
    public decimal MontoDevuelto { get; set; }
    public DateTimeOffset RegistradoEn { get; set; }
}

/// <summary>HU-39: reporte académico de un periodo (Área 5): cumplimiento académico por periodo.</summary>
public sealed class HistorialReporteFila
{
    public Guid Id { get; set; }
    public Guid BecaId { get; set; }
    public Guid PeriodoAcademicoId { get; set; }
    public string Resultado { get; set; } = string.Empty;
    public DateTimeOffset RegistradoEn { get; set; }
}
