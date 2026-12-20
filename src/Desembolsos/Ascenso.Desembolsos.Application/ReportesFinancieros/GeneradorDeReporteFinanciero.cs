using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;
namespace Ascenso.Desembolsos.Application.ReportesFinancieros;

public sealed class GeneradorDeReporteFinanciero(IReportes reportes, IPresupuestoProgramaPort presupuesto,
    IReporteFinancieroQueries consultas, IReloj reloj, IEnumerable<IExportadorDeReporte> exportadores,
    IAlmacenDeArchivos almacen, IAlcanceDeProgramas alcance)
{
    public async Task Ejecutar(Guid id, CancellationToken ct)
    {
        var solicitud = await reportes.Iniciar(id, ct);
        if (solicitud == null) return;
        string? ruta = null;
        try
        {
            var c = solicitud.Criterios;
            var corte = reloj.Ahora;
            var programas = c.Programas is { Length: > 0 } ? c.Programas : await presupuesto.Listar(ct);
            if (solicitud.SegundoPlano && solicitud.Rol == "Coordinador")
            {
                var permitido = alcance is IAlcanceDeProgramasGlobal global
                    ? await global.ObtenerAlcance(solicitud.Usuario, ct)
                    : new AlcancePermitido(false, await alcance.Obtener(solicitud.Usuario, ct));
                if (!permitido.Todos && programas.Except(permitido.Programas).Any())
                    throw new UnauthorizedAccessException();
            }
            var filas = new List<ReporteFinancieroDto>();
            foreach (var programa in programas.Distinct())
                foreach (var periodo in c.Periodos)
                {
                    var p = await presupuesto.ObtenerResumen(programa, periodo, ct);
                    if (c.Donante != null && !p.Aportes.Any(a => a.DonanteId == c.Donante)) continue;
                    var local = await consultas.Leer(programa, periodo, p.Moneda, ct);
                    if (Calculador.Consolidar(p, local, c.Donante) is { } r) filas.Add(r);
                }
            var resultado = new RespuestaReporte(id, filas.Count == 0 ? "Sin datos" : "Completado", c, corte, filas.ToArray());
            if (filas.Count > 0 && c.Exportar && c.Formato != null)
            {
                var exportador = exportadores.Single(x => x.Formato == c.Formato);
                ruta = $"reportes-financieros/{id:N}.{c.Formato.ToLowerInvariant()}";
                await almacen.Guardar(ruta, exportador.Generar(resultado.Filas!, corte), ct);
            }
            await reportes.Completar(resultado, ruta, ct);
        }
        catch
        {
            if (ruta != null)
            {
                try { await almacen.Eliminar(ruta, CancellationToken.None); }
                catch { /* Mejor esfuerzo: el lifecycle del bucket cubre cualquier residuo. */ }
            }
            await reportes.Fallar(id, CancellationToken.None);
            throw;
        }
    }
}
