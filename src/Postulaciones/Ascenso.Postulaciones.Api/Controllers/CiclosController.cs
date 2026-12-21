using Ascenso.Postulaciones.Api.Http;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.DobleBeneficio;
using Ascenso.Postulaciones.Application.Ciclos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Controllers;

[ApiController]
public sealed class CiclosController(ISender sender) : ControllerBase
{
    [HttpGet("programas/{programaId:guid}/nuevo-ciclo")]
    [Authorize(Policy = PoliticasDeAutorizacion.CoordinadorDelPrograma)]
    public async Task<IActionResult> DatosParaNuevoCiclo(Guid programaId, CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(new DatosParaNuevoCicloQuery(programaId), ct));

    [HttpGet("programas/{programaId:guid}/nuevo-ciclo/periodos")]
    [Authorize(Policy = PoliticasDeAutorizacion.CoordinadorDelPrograma)]
    public async Task<IActionResult> PeriodosParaNuevoCiclo(Guid programaId, CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(new PeriodosParaNuevoCicloQuery(programaId), ct));

    [HttpPost("programas/{programaId:guid}/ciclos")]
    [Authorize(Policy = PoliticasDeAutorizacion.CoordinadorDelPrograma)]
    public async Task<IActionResult> Publicar(Guid programaId, DatosDeCiclo datos, CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(new PublicarCicloCommand(programaId, datos), ct),
            ciclo => CreatedAtAction(nameof(Obtener), new { cicloId = ciclo.Id }, ciclo));

    [HttpPut("ciclos/{cicloId:guid}")]
    [Authorize(Policy = PoliticasDeAutorizacion.CoordinadorDelPrograma)]
    public async Task<IActionResult> Modificar(Guid cicloId, DatosDeCiclo datos, CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(new ModificarCicloCommand(cicloId, datos), ct));

    [HttpGet("ciclos/{cicloId:guid}")]
    [Authorize(Policy = PoliticasDeAutorizacion.LecturaDeCiclos)]
    public async Task<IActionResult> Obtener(Guid cicloId, CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(
            new ObtenerCicloQuery(cicloId, User.IsInRole("ServicioInterno")), ct));

    [HttpGet("ciclos/{cicloId:guid}/verificacion-doble-beneficio")]
    [Authorize(Policy = PoliticasDeAutorizacion.Postulante)]
    public async Task<IActionResult> VerificarDobleBeneficio(Guid cicloId, CancellationToken cancellationToken)
    {
        var resultado = await sender.Send(new VerificarElegibilidadParaPostularQuery(cicloId), cancellationToken);
        return ResultadoHttp.AActionResult(resultado);
    }

    [HttpPost("ciclos/{cicloId:guid}/cierre/reprocesar")]
    [Authorize(Policy = PoliticasDeAutorizacion.ReprocesarCierre)]
    public async Task<IActionResult> ReprocesarCierre(Guid cicloId, CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(new ReprocesarCierreCommand(cicloId), ct),
            trabajo => Accepted(trabajo));

    [HttpGet("internos/periodos/{codigo}/en-uso")]
    [Authorize(Policy = PoliticasDeAutorizacion.ServicioInterno)]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> PeriodoEnUso(string codigo, CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(new ConsultarUsoDePeriodoQuery(codigo), ct));
}
