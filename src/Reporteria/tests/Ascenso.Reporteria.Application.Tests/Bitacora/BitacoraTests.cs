using System.Text.Json;
using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Application.Bitacora;
using Ascenso.Reporteria.Application.Comportamientos;
using Ascenso.Reporteria.Domain.Bitacora;
using Ascenso.Reporteria.Domain.Comun;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Reporteria.Application.Tests.Bitacora;

public class LectorDeRegistroRecibidoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Registrar_ContratoCompleto_LoLee()
    {
        var id = Guid.NewGuid();
        var usuario = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var json = Json(new
        {
            registroId = id,
            accion = "BecaRevocada",
            ocurridoEn = Ahora,
            actor = new { tipo = "Usuario", usuarioId = usuario, rol = "Coordinador", nombre = "Ana" },
            entidad = new { tipo = "Beca", id = "b-1" },
            programaId = programa,
            estadoAnterior = "Activa",
            estadoNuevo = "Revocada",
            justificacion = "Información falsa",
            datos = new { causa = "InformacionFalsa" }
        });

        var r = LectorDeRegistroRecibido.Leer(json, "Ascenso.Becas", null, Ahora).Valor;

        r.ClaveDeIdempotencia.Should().Be(id);
        (r.ActorTipo, r.ActorUsuarioId, r.ActorRol, r.ActorNombre).Should().Be(("Usuario", usuario, "Coordinador", "Ana"));
        (r.Accion, r.EntidadTipo, r.EntidadId).Should().Be(("BecaRevocada", "Beca", "b-1"));
        r.ProgramaId.Should().Be(programa);
        (r.EstadoAnterior, r.EstadoNuevo, r.Justificacion).Should().Be(("Activa", "Revocada", "Información falsa"));
        r.Origen.Should().Be("Ascenso.Becas");
    }

    [Fact]
    public void LeeLaFilaDeBitacoraLocalDeLosServicios_ConLosDatosComoTexto()
    {
        var evento = Guid.NewGuid();
        var oferta = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var postulante = Guid.NewGuid();
        var datos = JsonSerializer.Serialize(new
        {
            ofertaId = new { valor = oferta },
            programaId = programa,
            postulanteId = postulante,
            motivo = "Fuera de plazo"
        });
        var json = Json(new { eventoId = evento, evento = "OfertaExpirada", agregado = "Oferta", actorId = Guid.NewGuid(), actorRol = "Sistema", datos });

        var r = LectorDeRegistroRecibido.Leer(json, "Ascenso.Programas", Ahora, Ahora).Valor;

        r.ClaveDeIdempotencia.Should().Be(evento);
        (r.Accion, r.EntidadTipo, r.EntidadId).Should().Be(("OfertaExpirada", "Oferta", oferta.ToString()));
        r.ProgramaId.Should().Be(programa);
        r.PersonaAfectadaId.Should().Be(postulante);
        r.Justificacion.Should().Be("Fuera de plazo");
        r.OcurridoEn.Should().Be(Ahora);
    }

    [Fact]
    public void SinRegistroId_EsInvalido() =>
        LectorDeRegistroRecibido.Leer(Json(new { accion = "X" }), "o", null, Ahora).Error.Codigo.Should().StartWith("Validacion.");

    internal static JsonElement Json(object valor) => JsonSerializer.SerializeToElement(valor, new JsonSerializerOptions(JsonSerializerDefaults.Web));
}

public class ConsolidarRegistroDeBitacoraTests
{
    private readonly CadenaEnMemoria _cadena = new();
    private readonly ConsolidarRegistroDeBitacoraHandler _handler;

    public ConsolidarRegistroDeBitacoraTests()
    {
        var correlacion = Substitute.For<ICorrelacion>();
        correlacion.Id.Returns("c-1");
        _handler = new ConsolidarRegistroDeBitacoraHandler(_cadena, correlacion, NullLogger<ConsolidarRegistroDeBitacoraHandler>.Instance);
    }

    [Fact]
    public async Task Registrar_MismaDecision_UnSoloRegistro()
    {
        var recibido = Recibido(actorRol: "Coordinador", actorId: Guid.NewGuid());

        (await _handler.Handle(new ConsolidarRegistroDeBitacora(recibido), default)).Valor.Should().BeTrue();
        (await _handler.Handle(new ConsolidarRegistroDeBitacora(recibido), default)).Valor.Should().BeFalse();

        _cadena.Registros.Should().ContainSingle();
    }

    [Fact]
    public async Task CA_70_2_UnProcesoDelSistemaQuedaConSuNombre()
    {
        await _handler.Handle(new ConsolidarRegistroDeBitacora(Recibido(actorTipo: "Sistema", actorNombre: "ExpiracionDeOfertas")), default);
        await _handler.Handle(new ConsolidarRegistroDeBitacora(Recibido(actorRol: "Sistema")), default);

        _cadena.Registros[0].Actor.Should().Be(Actor.DelSistema("ExpiracionDeOfertas").Valor);
        _cadena.Registros[1].ActorTipo.Should().Be(TipoDeActor.Sistema);
        _cadena.Registros[1].ActorNombre.Should().Be("Ascenso.Programas (proceso no informado)");
    }

    [Fact]
    public async Task Registrar_DatosSensibles_SeGuardanEnmascarados()
    {
        var datos = LectorDeRegistroRecibidoTests.Json(new { cuentaNueva = "01020000111234564821", contrasena = "x" });

        await _handler.Handle(new ConsolidarRegistroDeBitacora(Recibido(actorRol: "Becario", actorId: Guid.NewGuid()) with { Datos = datos }), default);

        _cadena.Registros[0].Datos.Should().Be("{\"cuentaNueva\":\"****4821\"}");
    }

    [Fact]
    public async Task Registrar_DecisionTomadaSinJustificacion_SeGuardaIgual()
    {
        var resultado = await _handler.Handle(new ConsolidarRegistroDeBitacora(
            Recibido(actorRol: "Coordinador", actorId: Guid.NewGuid()) with { Accion = "BecaSuspendida" }), default);

        resultado.Valor.Should().BeTrue();
        _cadena.Registros.Should().ContainSingle();
    }

    [Fact]
    public async Task Registrar_UsuarioSinId_NoSeAtribuye()
    {
        var resultado = await _handler.Handle(new ConsolidarRegistroDeBitacora(Recibido(actorRol: "Coordinador")), default);

        resultado.Error.Should().Be(BitacoraErrors.ActorSinIdentificar);
        _cadena.Registros.Should().BeEmpty();
    }

    private static RegistroRecibido Recibido(string? actorTipo = null, Guid? actorId = null, string? actorNombre = null, string? actorRol = null) =>
        new(Guid.NewGuid(), "Ascenso.Programas", DateTimeOffset.UtcNow, actorTipo, actorId, actorNombre, actorRol, "OfertaExpirada",
            "Oferta", Guid.NewGuid().ToString(), null, null, "Emitida", "Expirada", null, null);
}

public class VerificarIntegridadTests
{
    private readonly CadenaEnMemoria _cadena = new();
    private readonly IAvisosDeIntegracion _avisos = Substitute.For<IAvisosDeIntegracion>();

    private VerificarIntegridadDeLaBitacoraHandler Handler()
    {
        var correlacion = Substitute.For<ICorrelacion>();
        correlacion.Id.Returns("c");
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(DateTimeOffset.UtcNow);
        return new VerificarIntegridadDeLaBitacoraHandler(_cadena, _cadena, _avisos, correlacion, reloj,
            NullLogger<VerificarIntegridadDeLaBitacoraHandler>.Instance);
    }

    [Fact]
    public async Task CadenaIntegra_SinAlerta()
    {
        await _cadena.Llenar(3);

        var resultado = (await Handler().Handle(new VerificarIntegridadDeLaBitacora(), default)).Valor;

        resultado.Should().Be(new ResultadoDeVerificacion(3, true, null, null));
        _avisos.DidNotReceiveWithAnyArgs().Encolar(default!, default!);
    }

    [Fact]
    public async Task CA_70_5_UnSelloQueNoCoincide_AlertaALaDireccionYQuedaRegistrado()
    {
        await _cadena.Llenar(3);
        _cadena.Alterar(2);

        var resultado = (await Handler().Handle(new VerificarIntegridadDeLaBitacora(), default)).Valor;

        resultado.Integra.Should().BeFalse();
        resultado.SecuenciaAfectada.Should().Be(2);
        _cadena.Registros.Last().Accion.Should().Be(CatalogoDeAcciones.IntegridadComprometida);
        _cadena.Registros.Last().Actor.Should().Be(Actor.DelSistema(Auditoria.ProcesoDeVerificacion).Valor);
        _avisos.Received(1).Encolar(VerificarIntegridadDeLaBitacora.EventoDeAlerta, Arg.Any<object>());
    }
}

public class DecisionYRegistroJuntosTests
{
    [Fact]
    public async Task CA_70_4_SiNoSePuedeGuardarElRegistro_LaDecisionSeRevierte()
    {
        var unidad = Substitute.For<IUnidadDeTrabajo>();
        var transaccion = Substitute.For<ITransaccion>();
        unidad.IniciarTransaccionAsync(default).ReturnsForAnyArgs(transaccion);
        unidad.ConfirmarAsync(default).ThrowsAsyncForAnyArgs(new InvalidOperationException("la bitácora no respondió"));
        var behavior = new TransaccionBehavior<RegistrarIntentoDeAlteracion, Result>(unidad);

        var accion = () => behavior.Handle(new RegistrarIntentoDeAlteracion("DELETE", "/x"), () => Task.FromResult(Result.Exito()), default);

        await accion.Should().ThrowAsync<InvalidOperationException>();
        await transaccion.Received(1).RevertirAsync(Arg.Any<CancellationToken>());
        await transaccion.DidNotReceive().CompletarAsync(Arg.Any<CancellationToken>());
    }
}

/// <summary>Cadena en memoria con el mismo encadenamiento que la real.</summary>
internal sealed class CadenaEnMemoria : ICadenaDeBitacora, ILecturaDeLaCadena
{
    public List<RegistroDeBitacora> Registros { get; } = new();

    public Task<bool> ExisteAsync(Guid clave, CancellationToken ct = default) =>
        Task.FromResult(Registros.Any(r => r.ClaveDeIdempotencia == clave));

    public Task<RegistroDeBitacora> AgregarAsync(EntradaDeBitacora entrada, CancellationToken ct = default)
    {
        var registro = RegistroDeBitacora.Sellar(entrada, Registros.Count + 1,
            Registros.LastOrDefault()?.Hash ?? RegistroDeBitacora.HashDeOrigen, DateTimeOffset.UtcNow);
        Registros.Add(registro);
        return Task.FromResult(registro);
    }

    public Task<IReadOnlyList<RegistroDeBitacora>> TramoAsync(long despuesDe, int tamano, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<RegistroDeBitacora>>(Registros.Where(r => r.Secuencia > despuesDe).Take(tamano).ToList());

    public async Task Llenar(int cantidad)
    {
        for (var i = 0; i < cantidad; i++)
            await AgregarAsync(new EntradaDeBitacora(Guid.NewGuid(), "o", DateTimeOffset.UtcNow, Actor.DelSistema("p").Valor,
                "OfertaEmitida", new EntidadAfectada("Oferta", "1"), null, null, null, null, null, "{}", "c"));
    }

    public void Alterar(long secuencia) =>
        typeof(RegistroDeBitacora).GetProperty(nameof(RegistroDeBitacora.Datos))!
            .SetValue(Registros.Single(r => r.Secuencia == secuencia), "{\"alterado\":true}");
}
