using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Domain.Ciclos;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.Application.Tests.Ciclos;

public sealed class GestionDeCiclosTests
{
    [Theory]
    [InlineData(true, "Area3.NoDisponible")]
    [InlineData(false, "Area7.NoDisponible")]
    public async Task Publicar_no_guarda_si_falla_una_dependencia(bool fallaProgramas, string codigo)
    {
        var programaId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var ahora = new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
        var usuario = Substitute.For<IContextoDeUsuario>();
        usuario.CuentaId.Returns(coordinadorId.ToString());
        usuario.EsCoordinador.Returns(true);
        var ciclos = Substitute.For<IRepositorioDeCiclos>();
        var programas = Substitute.For<IProgramasParaCiclos>();
        var periodos = Substitute.For<IPeriodosParaCiclos>();
        var reloj = Substitute.For<IReloj>();
        reloj.AhoraUtc.Returns(ahora);
        if (fallaProgramas)
        {
            programas.ObtenerAsync(programaId, CancellationToken.None)
                .ThrowsAsync(new HttpRequestException());
        }
        else
        {
            var elegibilidad = new ElegibilidadHeredada([], [], "Parcial", "2 periodos");
            programas.ObtenerAsync(programaId, CancellationToken.None)
                .Returns(new ProgramaParaCiclo(programaId, coordinadorId, "Vigente", 5, 5, 0, 0, elegibilidad));
            periodos.ObtenerAsync(periodoId, CancellationToken.None)
                .ThrowsAsync(new HttpRequestException());
        }
        var datos = new DatosDeCiclo(periodoId, ahora.AddDays(1), ahora.AddDays(2), ahora.AddDays(3),
            2, null, null, [new("ConstanciaAcademica", true)]);
        var gestion = new GestionDeCiclos(usuario, ciclos, programas, periodos, reloj);

        var resultado = await gestion.Handle(new PublicarCicloCommand(programaId, datos), CancellationToken.None);

        Assert.Equal(codigo, resultado.Error.Codigo);
        await ciclos.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default!, default);
    }
}
