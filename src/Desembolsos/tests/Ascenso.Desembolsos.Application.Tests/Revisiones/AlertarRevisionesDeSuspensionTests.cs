using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.Revisiones;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Revisiones;

public sealed class AlertarRevisionesDeSuspensionTests
{
    [Fact]
    public async Task AlertarRevisiones_ConFalloYExcepcion_ConsultaDiaLocalYContinua()
    {
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(new DateTimeOffset(2027, 1, 16, 2, 0, 0, TimeSpan.Zero));
        var consultas = Substitute.For<IRevisionesDeSuspensionQueries>();
        var ejecucion = Substitute.For<IEjecutarAvisoDeRevision>();
        var ids = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        consultas.CandidatasParaAviso(new(2027, 1, 15), new(), default).Returns(ids);
        ejecucion.Ejecutar(ids[0], default).Returns(Result.Fallo(Error.Conflicto("Fallo del aviso")));
        ejecucion.Ejecutar(ids[1], default).Returns(Task.FromException<Result>(new InvalidOperationException("Fallo de persistencia")));
        ejecucion.Ejecutar(ids[2], default).Returns(Result.Exito());

        var servicio = new AlertarRevisionesDeSuspensionService(consultas, ejecucion, reloj, new PoliticaDeAvisos(),
            TimeZoneInfo.FindSystemTimeZoneById("America/Caracas"), NullLogger<AlertarRevisionesDeSuspensionService>.Instance);
        await servicio.Ejecutar(default);

        foreach (var id in ids)
            await ejecucion.Received(1).Ejecutar(id, default);
    }
}
