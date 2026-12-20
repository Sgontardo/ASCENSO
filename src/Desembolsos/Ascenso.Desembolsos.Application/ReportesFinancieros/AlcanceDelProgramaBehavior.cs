using Ascenso.Desembolsos.Application.Comportamientos;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;
namespace Ascenso.Desembolsos.Application.ReportesFinancieros;

public readonly record struct AlcancePermitido(bool Todos, Guid[] Programas);

public interface IAlcanceDeProgramas
{
    Task<Guid[]> Obtener(Guid usuario, CancellationToken ct);
}

public interface IAlcanceDeProgramasGlobal : IAlcanceDeProgramas
{
    Task<AlcancePermitido> ObtenerAlcance(Guid usuario, CancellationToken ct);
}

public abstract record SolicitudReporte : IRequest<Result<RespuestaReporte>>
{
    internal Guid[]? Autorizados { get; set; }
    internal string Rol { get; set; } = "";
}
public record GenerarReporteFinanciero(Criterios Criterios) : SolicitudReporte;
public record ConsultarReporte(Guid Id, bool Archivo) : SolicitudReporte;
public record RespuestaReporte(Guid Id, string Estado, Criterios Criterios, DateTimeOffset? FechaDeCorte = null,
    ReporteFinancieroDto[]? Filas = null, string? Url = null);

public static class AlcanceDelProgramaBehavior
{
    public static Guid[]? Filtrar(Guid[]? pedidos, Guid[] permitidos) =>
        permitidos.Length == 0 || pedidos?.Except(permitidos).Any() == true ? null :
        pedidos is { Length: > 0 } ? pedidos : permitidos;
}

public sealed class AlcanceDelProgramaBehavior<T, R>(IUsuarioActual usuario, IAlcanceDeProgramas alcance)
    : IPipelineBehavior<T, R> where T : SolicitudReporte where R : Result
{
    public async Task<R> Handle(T request, RequestHandlerDelegate<R> next, CancellationToken ct)
    {
        var rol = new[] { "AdministradorFinanciero", "Direccion", "Coordinador" }.FirstOrDefault(usuario.TieneRol);
        if (rol == null || !usuario.Tiene2FA || usuario.UsuarioId.Valor == Guid.Empty)
            return ResultadoDeFallo.Crear<R>(Error.AccesoDenegado);
        request.Rol = rol;
        if (rol == "Coordinador")
        {
            var permitido = alcance is IAlcanceDeProgramasGlobal global
                ? await global.ObtenerAlcance(usuario.UsuarioId.Valor, ct)
                : new AlcancePermitido(false, await alcance.Obtener(usuario.UsuarioId.Valor, ct));
            if (!permitido.Todos)
            {
                request.Autorizados = AlcanceDelProgramaBehavior.Filtrar((request as GenerarReporteFinanciero)?.Criterios.Programas, permitido.Programas);
                if (request.Autorizados == null) return ResultadoDeFallo.Crear<R>(Error.AccesoDenegado);
            }
        }
        return await next();
    }
}
