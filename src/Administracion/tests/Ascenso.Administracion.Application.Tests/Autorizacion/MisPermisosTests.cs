using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Application.Autorizacion;
using Ascenso.Administracion.Domain.Autorizacion;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Usuarios;
using NSubstitute;

namespace Ascenso.Administracion.Application.Tests.Autorizacion;

/// <summary>
/// HU-77 (nota de diseño): la interfaz oculta los botones de las operaciones que el usuario no puede hacer. Para que
/// coincida con lo que decide el servidor, los permisos salen de la misma fuente que usa el aspecto de autorización.
/// </summary>
public class MisPermisosTests
{
    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly IFuenteDeContextoDeAutorizacion _fuente = Substitute.For<IFuenteDeContextoDeAutorizacion>();
    private readonly UsuarioId _id = UsuarioId.Nuevo();

    public MisPermisosTests()
    {
        _usuario.Id.Returns(_id);
        _usuario.Rol.Returns(TipoDeUsuario.Coordinador);
    }

    private Task<Result<MisPermisosDto>> Consultar() =>
        new ConsultaDeMisPermisos(_usuario, _fuente).Handle(new ConsultarMisPermisos(), default);

    [Fact]
    public async Task MisPermisos_UsuarioActual_DevuelvePermisosYAlcanceConElRolDelToken()
    {
        var programa = Guid.NewGuid();
        _fuente.ObtenerAsync(_id, Arg.Is<IReadOnlyCollection<string>>(r => r.SequenceEqual(new[] { TipoDeUsuario.Coordinador })))
            .Returns(new ContextoDeAutorizacion(_id.Valor, ClaseDeSujeto.Interno, true, TipoDeUsuario.Coordinador,
                new HashSet<string> { Permisos.VerificarPostulaciones, Permisos.EmitirRanking }, TipoDeAlcance.Programas,
                new HashSet<Guid> { programa }, new HashSet<Guid> { Guid.NewGuid() }, new HashSet<Guid>()));

        var resultado = await Consultar();

        resultado.EsExito.Should().BeTrue();
        var mios = resultado.Valor;
        mios.UsuarioId.Should().Be(_id.Valor);
        mios.Tipo.Should().Be(TipoDeUsuario.Coordinador);
        mios.Activo.Should().BeTrue();
        mios.Permisos.Should().Equal(new[] { Permisos.EmitirRanking, Permisos.VerificarPostulaciones }.Order(StringComparer.Ordinal));
        mios.Alcance.Should().Be(TipoDeAlcance.Programas);
        mios.Programas.Should().Equal(programa);
    }

    [Fact]
    public async Task MisPermisos_UsuarioDesactivado_NoTienePermisos()
    {
        _fuente.ObtenerAsync(_id, Arg.Any<IReadOnlyCollection<string>>())
            .Returns(new ContextoDeAutorizacion(_id.Valor, ClaseDeSujeto.Interno, false, TipoDeUsuario.Coordinador,
                new HashSet<string>(), TipoDeAlcance.Todos, new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>()));

        var mios = (await Consultar()).Valor;

        mios.Activo.Should().BeFalse();
        mios.Permisos.Should().BeEmpty();
    }

    [Fact]
    public async Task MisPermisos_PersonalOPostulante_IndicaSiRequiereSegundoFactor()
    {
        _fuente.ObtenerAsync(_id, Arg.Any<IReadOnlyCollection<string>>())
            .Returns(new ContextoDeAutorizacion(_id.Valor, ClaseDeSujeto.Postulante, true, null, new HashSet<string>(),
                TipoDeAlcance.Programas, new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>()));

        var mios = (await Consultar()).Valor;

        mios.RequiereSegundoFactor.Should().BeFalse();
        mios.Permisos.Should().BeEmpty();
    }
}
