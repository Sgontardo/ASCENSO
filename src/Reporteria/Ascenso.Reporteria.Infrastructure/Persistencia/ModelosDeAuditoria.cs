namespace Ascenso.Reporteria.Infrastructure.Persistencia;

// Proyecciones de solo lectura para la exportación para auditoría (HU-72), alimentadas por los eventos de
// Programas, Desembolsos y Evaluación. No son agregados: se reconstruyen reprocesando los eventos.

/// <summary>Beca otorgada y su programa (OfertaAceptada): permite ubicar los desembolsos, que no traen el programa.</summary>
public sealed class BecaProyectada
{
    public Guid BecaId { get; set; }
    public Guid ProgramaId { get; set; }
    public Guid OfertaId { get; set; }
    public Guid BecarioId { get; set; }
    public DateTimeOffset OtorgadaEn { get; set; }

    /// <summary>Otorgada, Activa, Suspendida, Revocada o Concluida (eventos del Área 5).</summary>
    public string Estado { get; set; } = "Otorgada";

    /// <summary>Día de la Fundación en que quedó Revocada o Concluida (HU-67 FA-3).</summary>
    public DateOnly? FinalizadaEl { get; set; }

    /// <summary>Última renovación (BecaRenovada), para la tasa de renovación del reporte de impacto (HU-68).</summary>
    public DateTimeOffset? RenovadaEn { get; set; }
}

/// <summary>Becario y su usuario de Keycloak (BecarioHabilitado de Programas).</summary>
public sealed class BecarioProyectado
{
    public Guid BecarioId { get; set; }
    public Guid UsuarioId { get; set; }
    public Guid PostulanteId { get; set; }

    /// <summary>Solo si el evento lo trae; se muestra únicamente a donantes y con consentimiento (HU-67/68).</summary>
    public string? Nombre { get; set; }
}

/// <summary>Donante (DonanteRegistrado); el nombre solo si el evento lo trae.</summary>
public sealed class DonanteProyectado
{
    public Guid DonanteId { get; set; }
    public string? Nombre { get; set; }
    public string? Tipo { get; set; }
}

/// <summary>Pago confirmado (DesembolsoPagado) y, si regresó, lo devuelto (DesembolsoDevuelto).</summary>
public sealed class DesembolsoProyectado
{
    public Guid DesembolsoId { get; set; }
    public Guid BecaId { get; set; }
    public decimal Monto { get; set; }
    public string Moneda { get; set; } = string.Empty;
    public string Referencia { get; set; } = string.Empty;
    public string DestinatarioTipo { get; set; } = string.Empty;
    public Guid DestinatarioId { get; set; }

    /// <summary>Solo los últimos 4 dígitos, como llega de Desembolsos.</summary>
    public string? CuentaEnmascarada { get; set; }

    /// <summary>Nulo mientras solo se conoce la devolución (los eventos pueden llegar desordenados).</summary>
    public DateTimeOffset? PagadoEn { get; set; }
    public decimal MontoDevuelto { get; set; }
    public DateTimeOffset? DevueltoEn { get; set; }
}

/// <summary>Aporte de un donante (AporteRegistrado) o su ajuste (AporteAjustado, con monto positivo o negativo).</summary>
public sealed class AporteProyectado
{
    public Guid AporteId { get; set; }
    public Guid ProgramaId { get; set; }
    public Guid? DonanteId { get; set; }
    public decimal Monto { get; set; }
    public DateTimeOffset RegistradoEn { get; set; }

    /// <summary>Periodo académico del aporte (id del calendario del Área 7, tal como lo envía Programas).</summary>
    public Guid? PeriodoAcademicoId { get; set; }
    public Guid? AjusteDe { get; set; }
    public string? Justificacion { get; set; }
}

/// <summary>Último estado del presupuesto de un programa (PresupuestoDelProgramaActualizado).</summary>
public sealed class PresupuestoProyectado
{
    public Guid ProgramaId { get; set; }
    public decimal Total { get; set; }
    public decimal Comprometido { get; set; }
    public decimal Desembolsado { get; set; }
    public decimal Disponible { get; set; }
    public DateTimeOffset ActualizadoEn { get; set; }
}

/// <summary>Referencia a un documento de soporte que vive en el área que lo produjo.</summary>
public sealed class DocumentoProyectado
{
    public string Tipo { get; set; } = string.Empty;
    public Guid ReferenciaId { get; set; }
    public Guid? ProgramaId { get; set; }

    /// <summary>Para los comprobantes, el programa sale de la beca.</summary>
    public Guid? BecaId { get; set; }
    public DateTimeOffset Fecha { get; set; }
    public DateOnly? VigenteDesde { get; set; }
    public DateOnly? VigenteHasta { get; set; }
    public string Descripcion { get; set; } = string.Empty;
}

/// <summary>El ZIP generado, hasta que vence su enlace.</summary>
public sealed class PaqueteGuardado
{
    public Guid ExportacionId { get; set; }
    public byte[] Contenido { get; set; } = Array.Empty<byte>();
    public DateTimeOffset GuardadoEn { get; set; }
}
