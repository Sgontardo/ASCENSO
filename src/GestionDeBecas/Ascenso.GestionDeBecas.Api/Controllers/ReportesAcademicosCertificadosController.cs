using Ascenso.GestionDeBecas.Api.Seguridad;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Controllers;

[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("internos/becas/{becaId:guid}/periodos/{periodoId:guid}/reporte-certificado")]
[Authorize(Policy = PoliticasDeAutorizacion.Integracion)]
public sealed class ReportesAcademicosCertificadosController(ReportesAcademicosCertificados reportes,
    IConfiguration configuracion) : ControllerBase
{
    [HttpPut]
    public async Task<IActionResult> Registrar(Guid becaId, Guid periodoId, ReporteAcademicoCertificado reporte,
        CancellationToken ct)
    {
        var cliente = configuracion[$"GESTION_BECAS_REPORTES_CLIENTES:{reporte.UniversidadId:D}"];
        if (string.IsNullOrWhiteSpace(cliente) || !User.HasClaim("azp", cliente))
            return Forbid();

        return await reportes.RegistrarAsync(becaId, periodoId, reporte, ct) ? NoContent() : Conflict();
    }
}
