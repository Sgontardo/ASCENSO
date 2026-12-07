using System.Text.Json;
using Ascenso.GestionDeBecas.Application;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Consultas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.GestionDeBecas.Application.Tests.Consultas;

public class ConsultasDeBecaParaPagosTests
{
    private static readonly JsonSerializerOptions JsonWeb = new(JsonSerializerDefaults.Web);

    private readonly IBecasQueries _consultas = Substitute.For<IBecasQueries>();
    private readonly IUnidadDeTrabajo _uow = Substitute.For<IUnidadDeTrabajo>();

    private ISender ConstruirSender()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(_consultas);
        services.AddSingleton(_uow);
        services.AddGestionDeBecasApplication();
        return services.BuildServiceProvider().GetRequiredService<ISender>();
    }

    private static Beca CrearBecaActiva()
    {
        var decision = ContextoDeDecision.Crear(
            Guid.NewGuid(), "Integracion", new DateTimeOffset(2026, 12, 7, 15, 0, 0, TimeSpan.Zero), "Oferta aceptada").Valor;

        return Beca.Otorgar(
            new DatosDeOtorgamiento(
                BecaId.Nuevo(),
                OfertaId.Nuevo(),
                BecarioId.Nuevo(),
                PersonaId.Nuevo(),
                ProgramaId.Nuevo(),
                UniversidadId.Nuevo(),
                PeriodoAcademico.Crear("2026-1").Valor,
                Guid.NewGuid(),
                Dinero.Crear(1750.25m, "USD").Valor,
                6,
                CompromisoExigido: false),
            decision).Valor;
    }

    [Fact]
    public async Task ObtenerEstadoDeBecaParaPagos_devuelve_becarioId_y_estado_en_texto_sin_abrir_transaccion()
    {
        var beca = CrearBecaActiva();
        var esperado = EstadoDeBecaParaPagosDto.Desde(beca);
        _consultas.ObtenerEstadoParaPagosAsync(beca.Id, Arg.Any<CancellationToken>()).Returns(esperado);

        var resultado = await ConstruirSender().Send(new ObtenerEstadoDeBecaParaPagos(beca.Id.Valor));

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.BecarioId.Should().Be(beca.BecarioId.Valor);
        resultado.Valor.Estado.Should().Be("Activa");
        await _uow.DidNotReceive().IniciarTransaccionAsync(Arg.Any<CancellationToken>());

        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(resultado.Valor, JsonWeb));
        doc.RootElement.GetProperty("estado").ValueKind.Should().Be(JsonValueKind.String);
        doc.RootElement.GetProperty("estado").GetString().Should().Be("Activa");
    }

    [Fact]
    public async Task ObtenerEstadoDeBecaParaPagos_devuelve_NoEncontrado_si_la_beca_no_existe()
    {
        var becaId = Guid.NewGuid();
        _consultas.ObtenerEstadoParaPagosAsync(new BecaId(becaId), Arg.Any<CancellationToken>())
            .Returns((EstadoDeBecaParaPagosDto?)null);

        var resultado = await ConstruirSender().Send(new ObtenerEstadoDeBecaParaPagos(becaId));

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("General.NoEncontrado");
    }

    [Fact]
    public async Task ObtenerDetalleDeBeca_devuelve_el_contrato_completo_con_estado_en_texto_sin_abrir_transaccion()
    {
        var beca = CrearBecaActiva();
        var esperado = DetalleDeBecaDto.Desde(beca);
        _consultas.ObtenerDetalleAsync(beca.Id, Arg.Any<CancellationToken>()).Returns(esperado);

        var resultado = await ConstruirSender().Send(new ObtenerDetalleDeBeca(beca.Id.Valor));

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.BecarioId.Should().Be(beca.BecarioId.Valor);
        resultado.Valor.ProgramaId.Should().Be(beca.ProgramaId.Valor);
        resultado.Valor.UniversidadId.Should().Be(beca.UniversidadId.Valor);
        resultado.Valor.Estado.Should().Be("Activa");
        resultado.Valor.Periodo.Should().Be("2026-1");
        resultado.Valor.MontoAprobadoDelPeriodo.Should().Be(1750.25m);
        resultado.Valor.CompromisoExigido.Should().BeFalse();
        resultado.Valor.CompromisoAprobado.Should().BeFalse();
        resultado.Valor.VersionDeEstado.Should().Be(2);
        await _uow.DidNotReceive().IniciarTransaccionAsync(Arg.Any<CancellationToken>());

        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(resultado.Valor, JsonWeb));
        doc.RootElement.GetProperty("estado").ValueKind.Should().Be(JsonValueKind.String);
        doc.RootElement.GetProperty("estado").GetString().Should().Be("Activa");
        doc.RootElement.GetProperty("versionDeEstado").GetInt64().Should().Be(2);
    }

    [Fact]
    public async Task ObtenerDetalleDeBeca_devuelve_NoEncontrado_si_la_beca_no_existe()
    {
        var becaId = Guid.NewGuid();
        _consultas.ObtenerDetalleAsync(new BecaId(becaId), Arg.Any<CancellationToken>())
            .Returns((DetalleDeBecaDto?)null);

        var resultado = await ConstruirSender().Send(new ObtenerDetalleDeBeca(becaId));

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("General.NoEncontrado");
    }

    [Fact]
    public async Task Consultas_con_becaId_vacio_fallan_con_validacion()
    {
        var sender = ConstruirSender();

        var r1 = await sender.Send(new ObtenerEstadoDeBecaParaPagos(Guid.Empty));
        var r2 = await sender.Send(new ObtenerDetalleDeBeca(Guid.Empty));

        r1.EsFallo.Should().BeTrue();
        r1.Error.Codigo.Should().Be("Validacion.Datos");
        r2.EsFallo.Should().BeTrue();
        r2.Error.Codigo.Should().Be("Validacion.Datos");
        await _consultas.DidNotReceive().ObtenerEstadoParaPagosAsync(Arg.Any<BecaId>(), Arg.Any<CancellationToken>());
        await _consultas.DidNotReceive().ObtenerDetalleAsync(Arg.Any<BecaId>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(EstadoBeca.Otorgada, "Otorgada")]
    [InlineData(EstadoBeca.Activa, "Activa")]
    [InlineData(EstadoBeca.Renovada, "Renovada")]
    [InlineData(EstadoBeca.Suspendida, "Suspendida")]
    [InlineData(EstadoBeca.Concluida, "Concluida")]
    [InlineData(EstadoBeca.Revocada, "Revocada")]
    public void Todos_los_estados_se_serializan_con_su_nombre_exacto_en_texto(EstadoBeca estado, string nombreEsperado)
    {
        var dto = new EstadoDeBecaParaPagosDto(Guid.NewGuid(), estado.ToString());
        var json = JsonSerializer.Serialize(dto, JsonWeb);

        using var doc = JsonDocument.Parse(json);
        var prop = doc.RootElement.GetProperty("estado");
        prop.ValueKind.Should().Be(JsonValueKind.String);
        prop.GetString().Should().Be(nombreEsperado);
        int.TryParse(prop.GetString(), out _).Should().BeFalse();
    }
}
