using Ascenso.Programas.Api.Common;
using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Periodos;
using Ascenso.Programas.Application.Programas.Configurar;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

/// <summary>
/// GET /internos/programas/{programaId}/responsables (§3.1): conserva intacta la ruta singular /responsable.
/// </summary>
[ApiController]
[Route("internos/programas/{programaId:guid}/responsables")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaCondicionesParaCiclos)]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class ResponsablesDeProgramaController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ResponsablesDeProgramaDto>> Obtener(Guid programaId, CancellationToken ct)
    {
        var resultado = await sender.Send(new ConsultarResponsablesDePrograma(programaId), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }
}

/// <summary>GET /internos/periodos/{codigo}/en-uso (CA-78.6, §8.1).</summary>
[ApiController]
[Route("internos/periodos")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaServicioInterno)]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class PeriodosEnUsoController(ISender sender) : ControllerBase
{
    [HttpGet("{codigo}/en-uso")]
    public async Task<ActionResult<UsoDePeriodoDto>> EnUso(string codigo, CancellationToken ct)
    {
        var resultado = await sender.Send(new ConsultarUsoDePeriodoQuery(codigo), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }
}

/// <summary>Configuración académica por programa y universidad para Gestión de Becas (§1, Área 5).</summary>
[ApiController]
[Route("internos/programas/{programaId:guid}/universidades/{universidadId:guid}/configuracion-academica")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaCondicionesParaCiclos)]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class ConfiguracionAcademicaController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ConfiguracionAcademicaDto>> Obtener(Guid programaId, Guid universidadId, CancellationToken ct)
    {
        var resultado = await sender.Send(new ConsultarConfiguracionAcademicaQuery(programaId, universidadId), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }
}
