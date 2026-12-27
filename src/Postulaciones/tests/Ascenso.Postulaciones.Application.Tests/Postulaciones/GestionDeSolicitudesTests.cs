using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Application.DobleBeneficio;
using Ascenso.Postulaciones.Application.Documentos;
using Ascenso.Postulaciones.Application.Postulaciones;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulaciones;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.Postulaciones;

public sealed class GestionDeSolicitudesTests
{
    private readonly IContextoDeUsuario _usuario = Substitute.For<IContextoDeUsuario>();
    private readonly IRepositorioDePostulantes _perfiles = Substitute.For<IRepositorioDePostulantes>();
    private readonly IRepositorioDeCiclos _ciclos = Substitute.For<IRepositorioDeCiclos>();
    private readonly IPostulacionesPersistencia _persistencia = Substitute.For<IPostulacionesPersistencia>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();

    private GestionDePostulaciones Handler() => new(_usuario, _perfiles, _ciclos, _persistencia,
        new VerificadorDeDobleBeneficio(_perfiles, Substitute.For<ICiclosLectura>(),
            Substitute.For<IHistorialDeBecas>(), Substitute.For<IProgramas>(), Substitute.For<IRegistroDeBitacora>(), _reloj),
        _reloj, Substitute.For<ISeguimientoDePostulaciones>(), new(5), new(null));

    [Fact]
    public async Task Enviar_PostulacionFueraDeAlcance_NoAsignaNumeroNiRegistraRecepcion()
    {
        var id = Guid.NewGuid();
        _usuario.CuentaId.Returns("cuenta-demo");
        _persistencia.ConBloqueoAsync<PostulacionDto>(id, "cuenta-demo",
            Arg.Any<Func<Postulacion?, Task<Result<PostulacionDto>>>>(), Arg.Any<CancellationToken>())
            .Returns(x => x.Arg<Func<Postulacion?, Task<Result<PostulacionDto>>>>()(null));

        var resultado = await Handler().Handle(new EnviarPostulacionCommand(id), default);

        resultado.Error.Codigo.Should().Be("Postulacion.NoEncontrada");
        await _persistencia.DidNotReceiveWithAnyArgs().SiguienteNumeroAsync(default, default);
        await _persistencia.DidNotReceiveWithAnyArgs().RegistrarRecepcionAsync(default!, default!, default);
    }

    [Fact]
    public async Task Retirar_PostulacionFueraDeAlcance_NoExponeEstadoNiRegistraRetiro()
    {
        var id = Guid.NewGuid();
        _usuario.CuentaId.Returns("cuenta-demo");
        _persistencia.ConBloqueoAsync<RetiroConfirmado>(id, "cuenta-demo",
            Arg.Any<Func<Postulacion?, Task<Result<RetiroConfirmado>>>>(), Arg.Any<CancellationToken>())
            .Returns(x => x.Arg<Func<Postulacion?, Task<Result<RetiroConfirmado>>>>()(null));

        var resultado = await Handler().Handle(new RetirarPostulacionCommand(id, "invalido", null), default);

        resultado.Error.Codigo.Should().Be("Postulacion.NoEncontrada");
        await _persistencia.DidNotReceiveWithAnyArgs().RegistrarRetiroAsync(default!, default!, default);
    }

    [Fact]
    public async Task Subsanar_PlazoVencido_NoReservaNiGuardaDocumento()
    {
        var id = Guid.NewGuid();
        var ahora = new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);
        _reloj.AhoraUtc.Returns(ahora);
        var repositorio = Substitute.For<IRepositorioDeDocumentos>();
        var almacen = Substitute.For<IAlmacenDeArchivos>();
        var expediente = new ExpedienteDocumental(id, Guid.NewGuid(), Guid.NewGuid(), "cuenta-demo",
            EstadoPostulacion.EnVerificacion, false, [new(Guid.NewGuid(), "Identidad", true, [])], ahora, ahora);
        repositorio.ConsultarAsync(id, "cuenta-demo", default).Returns(expediente);
        var handler = new GestionDeDocumentos(repositorio, almacen, Substitute.For<IProgramasParaCiclos>(),
            _reloj, new(5), Substitute.For<IConflictosDeInteres>());
        using var flujo = new MemoryStream("%PDF-"u8.ToArray());

        var resultado = await handler.Handle(new CargarDocumentoCommand(id, "Identidad", "cuenta-demo", flujo,
            "archivo.pdf", "application/pdf", true), default);

        resultado.Error.Codigo.Should().Be("Subsanacion.PlazoVencido");
        await repositorio.DidNotReceiveWithAnyArgs().ReservarCargaAsync(default!, default, default);
        await almacen.DidNotReceiveWithAnyArgs().GuardarAsync(default!, default!, default!, default);
    }
}
