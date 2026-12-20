using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;
namespace Ascenso.Desembolsos.Application.ReportesFinancieros;

public interface IPresupuestoProgramaPort
{
    Task<Guid[]> Listar(CancellationToken ct);
    Task<Presupuesto> ObtenerResumen(Guid programaId, string periodo, CancellationToken ct);
}
public interface IReporteFinancieroQueries
{
    Task<CifrasLocales> Leer(Guid programa, string periodo, string moneda, CancellationToken ct);
}
public interface IExportadorDeReporte
{
    string Formato { get; }
    byte[] Generar(ReporteFinancieroDto[] filas, DateTimeOffset corte);
}
public interface IAlmacenDeArchivos
{
    Task Guardar(string ruta, byte[] datos, CancellationToken ct);
    Task<string> Enlace(string ruta, TimeSpan vigencia, CancellationToken ct);
    Task Eliminar(string ruta, CancellationToken ct);
}
