using System.Text.Json;
using Ascenso.Programas.Domain.Donantes;
using Ascenso.Programas.Domain.Donantes.Events;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Programas.Events;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades.Events;
using Ascenso.Programas.Infrastructure.Mensajeria;

namespace Ascenso.Programas.Integration.Tests.Mensajeria;

/// <summary>
/// Cambio técnico, tarea 7.1: cada evento publicado tiene un contenido explícito, en camelCase, con enums
/// como texto y sin datos personales del donante (identificación, correo, teléfono).
/// </summary>
public class TraductorDeEventosDeIntegracionTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Actor = Guid.NewGuid();
    private readonly TraductorDeEventosDeIntegracion _traductor = new();

    private static JsonElement Contenido(MensajeDeIntegracion mensaje) => JsonDocument.Parse(mensaje.Contenido).RootElement;

    private sealed record EventoSinTraduccion(DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

    [Fact]
    public void TodoEventoDelDominio_TieneTraduccionOSigueSiendoInterno()
    {
        var sinTraduccion = typeof(ProgramaDeBeca).Assembly.GetTypes()
            .Where(t => t is { IsAbstract: false } && typeof(DomainEvent).IsAssignableFrom(t))
            .Where(t => !_traductor.TiposTraducidos.Contains(t))
            .Select(t => t.Name)
            .ToList();

        sinTraduccion.Should().BeEquivalentTo(
            new[] { nameof(DesembolsoImputado), nameof(DesembolsoRevertido), nameof(SaldoDePeriodoLiberado) },
            "los movimientos de presupuesto son internos hasta que se defina su integración");
    }

    [Fact]
    public void EventoSinTraduccion_NoSePublica()
    {
        _traductor.Traducir(new EventoSinTraduccion(Ahora), Actor, "Direccion").Should().BeNull();
    }

    [Fact]
    public void ElTipoEsElNombreDelEvento_YElContenidoLlevaElActor()
    {
        var programaId = Guid.NewGuid();
        var mensaje = _traductor.Traducir(
            new ProgramaDeBecaAprobado(programaId, Actor, Guid.NewGuid(), 3, "Aprobado", Ahora), Actor, "Direccion")!;

        mensaje.Tipo.Should().Be("ProgramaDeBecaAprobado");
        mensaje.OcurridoEn.Should().Be(Ahora);
        var contenido = Contenido(mensaje);
        contenido.GetProperty("programaId").GetGuid().Should().Be(programaId);
        contenido.GetProperty("versionRevisada").GetInt32().Should().Be(3);
        contenido.GetProperty("actorId").GetGuid().Should().Be(Actor);
        contenido.GetProperty("actorRol").GetString().Should().Be("Direccion");
    }

    [Fact]
    public void AporteRegistrado_ConMontosYPeriodo()
    {
        var periodo = Guid.NewGuid();
        var contenido = Contenido(_traductor.Traducir(
            new AporteRegistrado(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), periodo, 10_000m, 60_000m, Ahora),
            Actor, "AdministradorFinanciero")!);

        contenido.GetProperty("monto").GetDecimal().Should().Be(10_000m);
        contenido.GetProperty("presupuestoTotal").GetDecimal().Should().Be(60_000m);
        contenido.GetProperty("periodoAcademicoId").GetGuid().Should().Be(periodo);
    }

    [Fact]
    public void DonanteRegistrado_ElTipoVaComoTexto()
    {
        var contenido = Contenido(_traductor.Traducir(
            new DonanteRegistrado(Guid.NewGuid(), TipoDeDonante.Empresa, Ahora), Actor, "AdministradorFinanciero")!);

        contenido.GetProperty("tipo").GetString().Should().Be("Empresa");
    }

    [Fact]
    public void DonanteActualizado_SoloLosCamposQueCambiaron_SinDatosPersonales()
    {
        var anterior = ContactoDelDonante.Crear("Ana Pérez", "ana@empresa.com", "0212-5551234").Valor;
        var nuevo = ContactoDelDonante.Crear("Ana Pérez", "compras@empresa.com", "0212-5551234").Valor;

        var mensaje = _traductor.Traducir(new DonanteActualizado(Guid.NewGuid(), anterior, nuevo, Ahora), Actor, "AdministradorFinanciero")!;

        Contenido(mensaje).GetProperty("camposModificados").EnumerateArray().Select(c => c.GetString())
            .Should().Equal("Correo");
        mensaje.Contenido.Should().NotContain("@").And.NotContain("0212").And.NotContain("Ana Pérez");
    }

    [Fact]
    public void HU30_UniversidadAliadaRegistrada_ConVigenciaYCarreras_SinContactoNiCuenta()
    {
        var carrera = Guid.NewGuid();
        var mensaje = _traductor.Traducir(new UniversidadAliadaRegistrada(Guid.NewGuid(), "UCAB", Guid.NewGuid(),
            new DateOnly(2026, 1, 1), new DateOnly(2028, 12, 31), [new CarreraRegistrada(carrera, "Derecho")], Ahora), Actor, "Direccion")!;

        var contenido = Contenido(mensaje);
        contenido.GetProperty("fin").GetString().Should().Be("2028-12-31");
        contenido.GetProperty("carreras")[0].GetProperty("carreraId").GetGuid().Should().Be(carrera);
        mensaje.Contenido.Should().NotContain("@").And.NotContain("numeroDeCuenta");
    }

    [Fact]
    public void HU30_DatosBancariosCambiados_SoloLaCuentaEnmascarada()
    {
        var mensaje = _traductor.Traducir(new DatosBancariosDeLaUniversidadCambiados(Guid.NewGuid(), "Banesco", "****9876", Ahora), Actor, "Direccion")!;

        Contenido(mensaje).GetProperty("cuentaEnmascarada").GetString().Should().Be("****9876");
    }

    [Fact]
    public void HU68_BecarioHabilitado_IncluyeNombreSinDatosSensibles()
    {
        var becarioId = Guid.NewGuid();
        var mensaje = _traductor.Traducir(
            new Ascenso.Programas.Domain.Becarios.BecarioHabilitado(becarioId, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Ahora,
                "María Fernanda Rojas"), Actor, "Postulante")!;

        var contenido = Contenido(mensaje);
        contenido.GetProperty("becarioId").GetGuid().Should().Be(becarioId);
        contenido.GetProperty("nombre").GetString().Should().Be("María Fernanda Rojas");
        mensaje.Contenido.Should().NotContain("identificacion").And.NotContain("@").And.NotContain("V-12345678");
        mensaje.Contenido.Should().NotContain("ingreso").And.NotContain("composicion");
    }

    [Fact]
    public void HU68_BecarioHabilitado_SinNombreOmiteElCampo()
    {
        var mensaje = _traductor.Traducir(
            new Ascenso.Programas.Domain.Becarios.BecarioHabilitado(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Ahora),
            Actor, "Postulante")!;

        Contenido(mensaje).TryGetProperty("nombre", out _).Should().BeFalse();
    }
}
