using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Comites.AgregarMiembros;
using Ascenso.Evaluacion.Application.Comites.Consultas;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Ascenso.Evaluacion.Application.Tests.Comportamientos;

/// <summary>
/// Arma la aplicación con <c>AgregarAplicacion()</c> y verifica que la cadena de behaviors funcione junta:
/// alcance antes que el handler, transacción solo para comandos (CQRS).
/// </summary>
public class CadenaDeBehaviorsTests
{
    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly IUnidadDeTrabajo _unidad = Substitute.For<IUnidadDeTrabajo>();
    private readonly IComiteEvaluadorRepository _comites = Substitute.For<IComiteEvaluadorRepository>();
    private readonly IDirectorioDeEvaluadores _directorio = Substitute.For<IDirectorioDeEvaluadores>();

    private ISender Sender(IUsuarioActual usuario)
    {
        _unidad.IniciarTransaccionAsync(Arg.Any<CancellationToken>()).Returns(Substitute.For<ITransaccion>());

        var services = new ServiceCollection();
        services.AddLogging();
        services.AgregarAplicacion();
        services.AddSingleton(usuario);
        services.AddSingleton<IReloj, RelojFijo>();
        services.AddSingleton<ICorrelacion, CorrelacionFija>();
        services.AddSingleton(_unidad);
        services.AddSingleton(_comites);
        services.AddSingleton(_directorio);
        services.AddSingleton(Substitute.For<ILecturaDelComite>());
        services.AddSingleton(Substitute.For<ILecturaDeEvaluaciones>());
        services.AddSingleton(Substitute.For<IEvaluacionRepository>());
        services.AddSingleton(Substitute.For<IRegistroDeEventosProcesados>());

        return services.BuildServiceProvider().GetRequiredService<ISender>();
    }

    [Fact]
    public async Task ComandoValido_SobreUnProgramaACargo_SeConfirmaEnUnaTransaccion()
    {
        var ana = new MiembroCandidato(UsuarioId.Nuevo(), "Ana Pérez", TipoDeMiembro.Interno);
        _directorio.Obtener(ana.UsuarioId, Arg.Any<CancellationToken>()).Returns(ana);

        var resultado = await Sender(UsuarioDePrueba.CoordinadorDe(_programa))
            .Send(new AgregarMiembrosAlComite(_programa.Valor, new[] { ana.UsuarioId.Valor }));

        resultado.EsExito.Should().BeTrue();
        await _unidad.Received(1).ConfirmarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CA_14_5_ComandoSobreUnProgramaAjeno_SeNiega_SinTocarElComiteNiAbrirTransaccion()
    {
        var resultado = await Sender(UsuarioDePrueba.CoordinadorDe(ProgramaId.Nuevo()))
            .Send(new AgregarMiembrosAlComite(_programa.Valor, new[] { Guid.NewGuid() }));

        resultado.Error.Should().Be(Error.AccesoDenegado);
        await _comites.DidNotReceiveWithAnyArgs().ObtenerDelPrograma(default);
        await _unidad.DidNotReceiveWithAnyArgs().IniciarTransaccionAsync();
    }

    [Fact]
    public async Task ComandoInvalido_DevuelveErrorDeValidacion_SinAbrirTransaccion()
    {
        var resultado = await Sender(UsuarioDePrueba.CoordinadorDe(_programa))
            .Send(new AgregarMiembrosAlComite(_programa.Valor, Array.Empty<Guid>()));

        resultado.Error.Codigo.Should().StartWith("Validacion.");
        await _unidad.DidNotReceiveWithAnyArgs().IniciarTransaccionAsync();
    }

    [Fact]
    public async Task Consulta_NoAbreTransaccion()
    {
        var resultado = await Sender(UsuarioDePrueba.CoordinadorDe(_programa))
            .Send(new ObtenerComiteDelPrograma(_programa.Valor));

        resultado.EsExito.Should().BeTrue();
        await _unidad.DidNotReceiveWithAnyArgs().IniciarTransaccionAsync();
    }
}
