using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Desembolsos;

/// <summary>HU-43 tarea 2.5: bandeja de desembolsos Programados con filtro por fecha y programa.</summary>
public class ObtenerDesembolsosProgramadosHandlerTests
{
    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly IDesembolsosProgramadosQueries _queries = Substitute.For<IDesembolsosProgramadosQueries>();

    public ObtenerDesembolsosProgramadosHandlerTests()
    {
        _usuario.UsuarioId.Returns(UsuarioId.Nuevo());
        _usuario.Rol.Returns(RolesDeAscenso.AdministradorFinanciero);
        _usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(true);
        _usuario.Tiene2FA.Returns(true);
    }

    private ObtenerDesembolsosProgramadosHandler Handler() => new(_usuario, _queries);

    private static DesembolsoProgramadoDto Fila(DateOnly? fecha = null, Guid? programaId = null) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), programaId ?? Guid.NewGuid(),
            300m, "USD", fecha ?? new DateOnly(2026, 3, 1), "Becario", Guid.NewGuid());

    [Fact]
    public async Task Sin_filtros_devuelve_los_desembolsos_programados()
    {
        var fila = Fila();
        _queries.ObtenerProgramadosAsync(null, null, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<DesembolsoProgramadoDto>>(new[] { fila }));

        var resultado = await Handler().Handle(new ObtenerDesembolsosProgramados(), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().ContainSingle().Which.Should().Be(fila);
        await _queries.Received(1).ObtenerProgramadosAsync(null, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Con_filtro_por_fecha_delega_la_fecha_al_puerto_de_lectura()
    {
        var fecha = new DateOnly(2026, 4, 15);
        var fila = Fila(fecha: fecha);
        _queries.ObtenerProgramadosAsync(fecha, null, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<DesembolsoProgramadoDto>>(new[] { fila }));

        var resultado = await Handler().Handle(new ObtenerDesembolsosProgramados(Fecha: fecha), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().ContainSingle().Which.Should().Be(fila);
        await _queries.Received(1).ObtenerProgramadosAsync(fecha, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Con_filtro_por_programa_delega_el_programa_al_puerto_de_lectura()
    {
        var programaId = Guid.NewGuid();
        var fila = Fila(programaId: programaId);
        _queries.ObtenerProgramadosAsync(null, programaId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<DesembolsoProgramadoDto>>(new[] { fila }));

        var resultado = await Handler().Handle(
            new ObtenerDesembolsosProgramados(ProgramaId: programaId), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().ContainSingle().Which.Should().Be(fila);
        await _queries.Received(1).ObtenerProgramadosAsync(null, programaId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Con_fecha_y_programa_combina_ambos_filtros()
    {
        var fecha = new DateOnly(2026, 5, 1);
        var programaId = Guid.NewGuid();
        var fila = Fila(fecha, programaId);
        _queries.ObtenerProgramadosAsync(fecha, programaId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<DesembolsoProgramadoDto>>(new[] { fila }));

        var resultado = await Handler().Handle(
            new ObtenerDesembolsosProgramados(fecha, programaId), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().ContainSingle().Which.Should().Be(fila);
        await _queries.Received(1).ObtenerProgramadosAsync(fecha, programaId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Programa_vacio_es_error_de_validacion_y_no_consulta()
    {
        var resultado = await Handler().Handle(
            new ObtenerDesembolsosProgramados(ProgramaId: Guid.Empty), CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Validacion.Datos");
        await _queries.DidNotReceiveWithAnyArgs().ObtenerProgramadosAsync(default, default, default);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task Solo_el_Administrador_financiero_con_2FA_puede_consultar_los_programados(
        bool tiene2Fa, bool esFinanzas)
    {
        _usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(esFinanzas);
        _usuario.Tiene2FA.Returns(tiene2Fa);

        var resultado = await Handler().Handle(new ObtenerDesembolsosProgramados(), CancellationToken.None);

        resultado.Error.Should().Be(Error.AccesoDenegado);
        await _queries.DidNotReceiveWithAnyArgs().ObtenerProgramadosAsync(default, default, default);
    }

    [Fact]
    public async Task Se_despacha_por_MediatR_como_consulta_sin_abrir_transaccion()
    {
        var fecha = new DateOnly(2026, 3, 1);
        var programaId = Guid.NewGuid();
        var uow = Substitute.For<IUnidadDeTrabajo>();
        _queries.ObtenerProgramadosAsync(fecha, programaId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<DesembolsoProgramadoDto>>(Array.Empty<DesembolsoProgramadoDto>()));

        using var proveedor = new ServiceCollection()
            .AgregarAplicacion()
            .AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance)
            .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))
            .AddSingleton(_usuario)
            .AddSingleton(_queries)
            .AddSingleton(uow)
            .BuildServiceProvider();
        using var alcance = proveedor.CreateScope();

        var sender = alcance.ServiceProvider.GetRequiredService<ISender>();
        var resultado = await sender.Send(new ObtenerDesembolsosProgramados(fecha, programaId));

        resultado.EsExito.Should().BeTrue();
        await uow.DidNotReceiveWithAnyArgs().IniciarTransaccionAsync(default);
    }
}
