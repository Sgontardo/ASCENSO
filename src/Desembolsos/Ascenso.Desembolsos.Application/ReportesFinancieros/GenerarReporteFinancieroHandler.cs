using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;
namespace Ascenso.Desembolsos.Application.ReportesFinancieros;

public interface IEncoladorDeReportes
{
    bool Disponible { get; }
    void Encolar(Guid id);
}
public record SolicitudGuardada(Guid Id, Guid Usuario, string Rol, Criterios Criterios, bool SegundoPlano);
public record ReporteGuardado(Guid Usuario, RespuestaReporte Respuesta, string? Ruta, DateTimeOffset? Expira);
public interface IReportes
{
    Task Agregar(SolicitudGuardada solicitud, CancellationToken ct);
    Task<ReporteGuardado?> Buscar(Guid id, CancellationToken ct);
    Task<SolicitudGuardada?> Iniciar(Guid id, CancellationToken ct);
    Task Completar(RespuestaReporte reporte, string? ruta, CancellationToken ct);
    Task Fallar(Guid id, CancellationToken ct);
}

public sealed class GenerarReporteFinancieroHandler(IReportes reportes, IEncoladorDeReportes cola,
    GeneradorDeReporteFinanciero generador, IUsuarioActual usuario, IAlmacenDeArchivos archivos, IReloj reloj)
    : IRequestHandler<GenerarReporteFinanciero, Result<RespuestaReporte>>, IRequestHandler<ConsultarReporte, Result<RespuestaReporte>>
{
    public static readonly Error Indisponible = new("Reporte.ServicioNoDisponible", "No se pudo generar el reporte con las fuentes disponibles.");
    public async Task<Result<RespuestaReporte>> Handle(GenerarReporteFinanciero request, CancellationToken ct)
    {
        var c = request.Criterios;
        if (!c.Valido) return Error.Validacion("Indique periodos válidos y, para exportar, elija CSV o PDF.");
        if (c.Grande && !cola.Disponible) return Indisponible;
        var id = Guid.NewGuid();
        var criterios = c with { Programas = request.Autorizados ?? c.Programas, Formato = c.FormatoNormalizado };
        await reportes.Agregar(new(id, usuario.UsuarioId.Valor, request.Rol, criterios, c.Grande), ct);
        if (c.Grande)
        {
            cola.Encolar(id);
            return new RespuestaReporte(id, "Generando reporte", criterios);
        }
        await generador.Ejecutar(id, ct);
        return (await reportes.Buscar(id, ct))!.Respuesta;
    }

    public async Task<Result<RespuestaReporte>> Handle(ConsultarReporte request, CancellationToken ct)
    {
        var guardado = await reportes.Buscar(request.Id, ct);
        if (guardado == null) return Error.NoEncontrado("Reporte inexistente.");
        var r = guardado.Respuesta;
        if (guardado.Usuario != usuario.UsuarioId.Valor || request.Autorizados is { } permitidos &&
            (r.Criterios.Programas is not { Length: > 0 } ids || ids.Except(permitidos).Any()))
            return Error.AccesoDenegado;
        if (!request.Archivo) return r;
        if (guardado.Ruta == null || guardado.Expira is not { } fin || fin <= reloj.Ahora)
            return Error.NoEncontrado("Archivo no disponible.");
        var plazo = fin - reloj.Ahora;
        var url = await archivos.Enlace(guardado.Ruta, plazo < TimeSpan.FromMinutes(15) ? plazo : TimeSpan.FromMinutes(15), ct);
        return r with { Filas = null, Url = url };
    }
}
