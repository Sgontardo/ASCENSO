using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Programas.Revisar;
using MediatR;
using static Ascenso.Programas.Application.Tests.Programas.Configurar.ConfigurarDePrueba;
using static Ascenso.Programas.Application.Tests.Programas.Revisar.RevisarDePrueba;

namespace Ascenso.Programas.Application.Tests.Programas.Revisar;

/// <summary>
/// HU-28 tarea 3.3: solo la Dirección con 2FA aprueba, devuelve y consulta bandeja y resumen (CA-28.5, RN-12).
/// </summary>
public class AutorizacionDeRevisionTests
{
    private static RequestHandlerDelegate<TResponse> Next<TResponse>(TResponse respuesta)
    {
        var next = Substitute.For<RequestHandlerDelegate<TResponse>>();
        next.Invoke().Returns(respuesta);
        return next;
    }

    public static TheoryData<object> RequestsDeLaDireccion => new()
    {
        new AprobarProgramaCommand(Guid.NewGuid(), 1, null),
        new DevolverProgramaCommand(Guid.NewGuid(), 1, "Falta Derecho"),
        new ObtenerProgramasPendientesDeAprobacionQuery(),
        new ObtenerResumenDeRevisionQuery(Guid.NewGuid())
    };

    private static async Task<Result> Autorizar(object request, IUsuarioActual usuario)
    {
        // Ejecuta AutorizacionBehavior con el tipo concreto del request.
        var metodo = typeof(AutorizacionDeRevisionTests).GetMethod(nameof(AutorizarTipado),
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var tipoRespuesta = request.GetType().GetInterfaces()
            .Single(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>)).GetGenericArguments()[0];
        var tarea = (Task<Result>)metodo.MakeGenericMethod(request.GetType(), tipoRespuesta).Invoke(null, [request, usuario])!;
        return await tarea;
    }

    private static async Task<Result> AutorizarTipado<TRequest, TResponse>(TRequest request, IUsuarioActual usuario)
        where TRequest : notnull
    {
        var exito = typeof(TResponse) == typeof(Result)
            ? (TResponse)(object)Result.Success()
            : (TResponse)typeof(Result).GetMethods().First(m => m.Name == nameof(Result.Success) && m.IsGenericMethod)
                .MakeGenericMethod(typeof(TResponse).GetGenericArguments()[0]).Invoke(null, [null])!;
        var respuesta = await new AutorizacionBehavior<TRequest, TResponse>(usuario).Handle(request, Next(exito), CancellationToken.None);
        return (Result)(object)respuesta!;
    }

    [Theory]
    [MemberData(nameof(RequestsDeLaDireccion))]
    public async Task CA285_CoordinadorResponsable_AccesoDenegado(object request)
    {
        var r = await Autorizar(request, Usuario(TiposDeUsuario.Coordinador, id: CoordinadorId));

        r.Error.Should().Be(ProgramaErrors.AccesoDenegado);
    }

    [Theory]
    [MemberData(nameof(RequestsDeLaDireccion))]
    public async Task RN12_DireccionSin2FA_AccesoDenegado(object request)
    {
        var r = await Autorizar(request, Usuario(TiposDeUsuario.Direccion, con2FA: false));

        r.Error.Should().Be(ProgramaErrors.AccesoDenegado);
    }

    [Theory]
    [MemberData(nameof(RequestsDeLaDireccion))]
    public async Task DireccionCon2FA_Pasa(object request)
    {
        (await Autorizar(request, Direccion())).EsExito.Should().BeTrue();
    }

    [Theory]
    [InlineData(TiposDeUsuario.Coordinador, true)]
    [InlineData(TiposDeUsuario.Direccion, true)]
    [InlineData(TiposDeUsuario.AdministradorFinanciero, false)]
    public async Task PuedePublicarCiclos_CoordinadorYDireccionPuedenConsultar(string tipo, bool permitido)
    {
        var r = await Autorizar(new ConsultarSiPuedePublicarCiclosQuery(Guid.NewGuid()), Usuario(tipo));

        r.EsExito.Should().Be(permitido);
    }

    [Fact]
    public async Task CA285_AlcanceNoLeDaAccesoAlCoordinadorResponsable_ElBloqueoEsPorTipoDeUsuario()
    {
        // Aunque el alcance del programa lo dejaría pasar (es el responsable), la autorización lo frena antes.
        var programa = await ProgramaPendienteAsync();
        var coordinador = Usuario(TiposDeUsuario.Coordinador, id: CoordinadorId);
        var alcance = new AlcanceDelProgramaBehavior<AprobarProgramaCommand, Result>(coordinador, RepositorioCon(programa));
        var autorizacion = new AutorizacionBehavior<AprobarProgramaCommand, Result>(coordinador);
        var cmd = new AprobarProgramaCommand(programa.Id, programa.VersionDeRevision, null);

        (await alcance.Handle(cmd, Next(Result.Success()), CancellationToken.None)).EsExito.Should().BeTrue();
        (await autorizacion.Handle(cmd, Next(Result.Success()), CancellationToken.None)).Error.Should().Be(ProgramaErrors.AccesoDenegado);
        programa.Estado.Should().Be(EstadoPrograma.PendienteDeAprobacion);
    }
}
