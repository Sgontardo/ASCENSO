using Ascenso.Programas.Application.Programas.Presupuesto;

namespace Ascenso.Programas.Infrastructure.Persistence.Entities;

/// <summary>HU-32: fila del modelo de lectura del presupuesto de un programa (CQRS).</summary>
public sealed class VistaPresupuestoDePrograma
{
    public Guid ProgramaId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public Guid CoordinadorId { get; set; }
    public string Estado { get; set; } = string.Empty;
    public decimal PresupuestoTotal { get; set; }
    public decimal OfertasEmitidas { get; set; }
    public decimal BecasSinDesembolsar { get; set; }
    public decimal RenovacionesPendientes { get; set; }
    public decimal Comprometido { get; set; }
    public decimal Desembolsado { get; set; }
    public decimal Disponible { get; set; }
    public int Cupo { get; set; }
    public int CupoDisponible { get; set; }
    public DateTimeOffset CalculadoEn { get; set; }

    public void Copiar(PresupuestoDeProgramaDto d)
    {
        Nombre = d.Nombre;
        CoordinadorId = d.CoordinadorId;
        Estado = d.Estado;
        PresupuestoTotal = d.PresupuestoTotal;
        OfertasEmitidas = d.OfertasEmitidas;
        BecasSinDesembolsar = d.BecasSinDesembolsar;
        RenovacionesPendientes = d.RenovacionesPendientes;
        Comprometido = d.Comprometido;
        Desembolsado = d.Desembolsado;
        Disponible = d.Disponible;
        Cupo = d.Cupo;
        CupoDisponible = d.CupoDisponible;
        CalculadoEn = d.CalculadoEn;
    }

    public PresupuestoDeProgramaDto ADto() => new(ProgramaId, Nombre, CoordinadorId, Estado, PresupuestoTotal, OfertasEmitidas,
        BecasSinDesembolsar, RenovacionesPendientes, Comprometido, Desembolsado, Disponible, Cupo, CupoDisponible, CalculadoEn);
}
