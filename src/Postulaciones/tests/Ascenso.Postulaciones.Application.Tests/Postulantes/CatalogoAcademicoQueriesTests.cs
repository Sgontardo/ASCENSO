using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Postulantes.Consultas;
using Ascenso.Postulaciones.Domain.Comun;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.Postulantes;

/// <summary>
/// Catálogos académicos de la HU-01: solo universidades con convenio Vigente (CA-01.3) y las carreras
/// elegibles que publica el Área 3 (RD-105).
/// </summary>
public sealed class CatalogoAcademicoQueriesTests
{
    private readonly IConvenios _convenios = Substitute.For<IConvenios>();

    [Fact]
    public async Task ListarUniversidades_excluye_las_que_tienen_convenio_vencido_CA013()
    {
        var vigente = Guid.NewGuid();
        var vencida = Guid.NewGuid();
        _convenios.UniversidadesConConvenioVigenteAsync(Arg.Any<CancellationToken>())
            .Returns(new[]
            {
                new UniversidadConvenioDto(vigente, "UCAB", "Vigente"),
                new UniversidadConvenioDto(vencida, "Universidad con convenio vencido", "Vencido")
            });

        var resultado = await new ListarUniversidadesQueryHandler(_convenios)
            .Handle(new ListarUniversidadesQuery(), CancellationToken.None);

        resultado.EsExitoso.Should().BeTrue();
        resultado.Valor.Should().ContainSingle()
            .Which.Id.Should().Be(vigente);
        resultado.Valor.Should().NotContain(u => u.Id == vencida);
    }

    [Fact]
    public async Task ListarCarreras_devuelve_solo_las_elegibles_del_convenio_CA013()
    {
        var universidad = Guid.NewGuid();
        var informatica = Guid.NewGuid();
        _convenios.CarrerasElegiblesAsync(universidad, Arg.Any<CancellationToken>())
            .Returns(new[] { new CarreraElegibleDto(informatica, "Ingeniería en Informática") });

        var resultado = await new ListarCarrerasQueryHandler(_convenios)
            .Handle(new ListarCarrerasQuery(universidad), CancellationToken.None);

        resultado.EsExitoso.Should().BeTrue();
        resultado.Valor.Should().ContainSingle()
            .Which.Id.Should().Be(informatica);
        resultado.Valor.Should().NotContain(c => c.Nombre == "Medicina");
    }

    [Fact]
    public async Task ListarCarreras_de_una_universidad_sin_convenio_retorna_404()
    {
        var universidad = Guid.NewGuid();
        _convenios.CarrerasElegiblesAsync(universidad, Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<CarreraElegibleDto>?)null);

        var resultado = await new ListarCarrerasQueryHandler(_convenios)
            .Handle(new ListarCarrerasQuery(universidad), CancellationToken.None);

        resultado.EsFallido.Should().BeTrue();
        resultado.Error.Tipo.Should().Be(TipoDeError.NoEncontrado);
    }
}
