using Ascenso.Programas.Application.Aperturas;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Programas.Infrastructure;

/// <summary>Trabajo recurrente de Hangfire que emite las aperturas académicas idempotentes (§2.2).</summary>
public sealed class TrabajoEmitirAperturasAcademicas
{
    public const string Id = "programas-emitir-aperturas-academicas";

    private readonly EmisionDeAperturasAcademicas _emision;
    private readonly IConfiguration? _configuracion;

    public TrabajoEmitirAperturasAcademicas(EmisionDeAperturasAcademicas emision, IConfiguration? configuracion = null)
    {
        _emision = emision;
        _configuracion = configuracion;
    }

    public Task Ejecutar() => _configuracion is not null && DependencyInjection.EscrituraDeOtorgamientoPausada(_configuracion)
        ? Task.CompletedTask
        : _emision.EmitirAsync(CancellationToken.None);

    public Task EjecutarAsync(CancellationToken ct = default) => _emision.EmitirAsync(ct);
}
