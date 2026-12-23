using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Reporteria.Application.Bitacora;
using Ascenso.Reporteria.Domain.Bitacora;
using Ascenso.Reporteria.Infrastructure.Bitacora;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Ascenso.Reporteria.Integration.Tests.Apoyo;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Ascenso.Reporteria.Integration.Tests.Bitacora;

/// <summary>HU-70: consolidación, inmutabilidad y cadena sellada sobre PostgreSQL real.</summary>
public sealed class BitacoraDeAuditoriaTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public BitacoraDeAuditoriaTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task CA_70_1_UnaRevocacionPublicadaPorOtroServicioQuedaConsolidadaUnaSolaVez()
    {
        var registroId = Guid.NewGuid();
        var coordinador = Guid.NewGuid();
        var sobre = Sobre(registroId, new
        {
            registroId,
            accion = "BecaRevocada",
            ocurridoEn = DateTimeOffset.UtcNow,
            actor = new { tipo = "Usuario", usuarioId = coordinador, rol = "Coordinador" },
            entidad = new { tipo = "Beca", id = "beca-1" },
            estadoAnterior = "Activa",
            estadoNuevo = "Revocada",
            justificacion = "Información falsa",
            datos = new { numeroDeCuenta = "01020000111234564821", ingresoFamiliar = 500 }
        });

        var cliente = _api.ClienteDeServicio();
        await cliente.PostAsJsonAsync("internos/eventos", sobre);
        await cliente.PostAsJsonAsync("internos/eventos", sobre with { eventoId = Guid.NewGuid() }); // reenvío con otro sobre
        await Procesar();

        var registros = await Registros(r => r.ClaveDeIdempotencia == registroId);
        var registro = registros.Should().ContainSingle().Subject;
        registro.Origen.Should().Be("Ascenso.Becas");
        (registro.ActorUsuarioId, registro.ActorRol).Should().Be((coordinador, "Coordinador"));
        (registro.EstadoAnterior, registro.EstadoNuevo, registro.Justificacion).Should().Be(("Activa", "Revocada", "Información falsa"));
        registro.Datos.Should().Be("{\"numeroDeCuenta\":\"****4821\"}");
    }

    [Fact]
    public async Task CA_70_2_LaFilaLocalDeUnProcesoProgramadoQuedaConActorSistema()
    {
        var eventoId = Guid.NewGuid();
        var datos = JsonSerializer.Serialize(new { ofertaId = Guid.NewGuid(), proceso = "ExpiracionDeOfertas" });
        await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", Sobre(eventoId, new
        {
            eventoId, evento = "OfertaExpirada", agregado = "Oferta",
            actorId = Guid.Parse("00000000-0000-0000-0000-00000000a5c0"), actorRol = "Sistema", datos
        }, origen: "Ascenso.Programas"));
        await Procesar();

        var registro = (await Registros(r => r.ClaveDeIdempotencia == eventoId)).Single();
        registro.ActorTipo.Should().Be(TipoDeActor.Sistema);
        registro.ActorNombre.Should().Be("ExpiracionDeOfertas");
    }

    [Theory]
    [InlineData("DELETE")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    public async Task CA_70_3_YFA_2_EditarOBorrarSeRechazaYQuedaRegistrado(string metodo)
    {
        var direccion = Guid.NewGuid();
        var objetivo = Guid.NewGuid();

        var respuesta = await _api.ClienteDe("Direccion", direccion)
            .SendAsync(new HttpRequestMessage(new HttpMethod(metodo), $"api/reporteria/bitacora/{objetivo}")
            {
                Content = JsonContent.Create(new { justificacion = "corregir" })
            });

        respuesta.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
        (await respuesta.Content.ReadAsStringAsync()).Should().Contain("Bitacora.Inmutable");
        var intento = (await Registros(r => r.ActorUsuarioId == direccion)).Should().ContainSingle().Subject;
        intento.Accion.Should().Be(CatalogoDeAcciones.IntentoDeAlteracion);
        intento.ActorRol.Should().Be("Direccion");
        intento.EntidadId.Should().Be(objetivo.ToString());
    }

    [Fact]
    public async Task SinSesion_NoSeAtiende() =>
        (await _api.CreateClient().DeleteAsync("api/reporteria/bitacora")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

    [Theory]
    [InlineData("UPDATE reporteria.registro_de_bitacora SET justificacion = 'otra'")]
    [InlineData("DELETE FROM reporteria.registro_de_bitacora")]
    [InlineData("TRUNCATE reporteria.registro_de_bitacora")]
    public async Task Bitacora_AlteracionEnLaBaseDeDatos_SeRechaza(string sql)
    {
        await Intento(); // al menos un registro

        await using var conexion = new NpgsqlConnection(_api.CadenaDeConexion);
        await conexion.OpenAsync();
        var accion = () => new NpgsqlCommand(sql, conexion).ExecuteNonQueryAsync();

        (await accion.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Fact]
    public async Task RegistrosAlMismoTiempo_FormanUnaCadenaSinHuecos()
    {
        await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Intento()));

        await using var alcance = _api.Services.CreateAsyncScope();
        var resultado = await alcance.ServiceProvider.GetRequiredService<ISender>().Send(new VerificarIntegridadDeLaBitacora());
        resultado.Valor.Integra.Should().BeTrue();
        resultado.Valor.Verificados.Should().BeGreaterThanOrEqualTo(12);
    }

    private async Task Intento()
    {
        var respuesta = await _api.ClienteDe("Coordinador", Guid.NewGuid()).DeleteAsync("api/reporteria/bitacora");
        respuesta.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
    }

    private async Task Procesar()
    {
        while (await _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes() > 0) { }
    }

    private async Task<List<RegistroDeBitacora>> Registros(System.Linq.Expressions.Expression<Func<RegistroDeBitacora, bool>> filtro)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>().RegistrosDeBitacora
            .AsNoTracking().Where(filtro).ToListAsync();
    }

    internal static SobreDePrueba Sobre(Guid eventoId, object contenido, string origen = "Ascenso.Becas") =>
        new(eventoId, LectorDeRegistroRecibido.TipoDelContrato, origen, DateTimeOffset.UtcNow, "prueba", contenido);
}

public sealed record SobreDePrueba(Guid eventoId, string tipo, string origen, DateTimeOffset ocurridoEn, string correlacion, object contenido);

/// <summary>CA-70.5 con su propia base: la cadena íntegra no alerta; alterada en la base, sí.</summary>
public sealed class VerificacionDeIntegridadTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public VerificacionDeIntegridadTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task CA_70_5_UnRegistroModificadoEnLaBaseAlertaALaDireccion()
    {
        for (var i = 0; i < 3; i++)
            (await _api.ClienteDe("Direccion", Guid.NewGuid()).DeleteAsync("api/reporteria/bitacora")).StatusCode
                .Should().Be(HttpStatusCode.MethodNotAllowed);
        var trabajo = _api.Services.GetRequiredService<TrabajoVerificarIntegridadDeLaBitacora>();

        var integra = await trabajo.Ejecutar();
        integra.Integra.Should().BeTrue();
        (await Alertas()).Should().Be(0);

        await using (var conexion = new NpgsqlConnection(_api.CadenaDeConexion))
        {
            await conexion.OpenAsync();
            await new NpgsqlCommand("""
                ALTER TABLE reporteria.registro_de_bitacora DISABLE TRIGGER registro_de_bitacora_inmutable;
                UPDATE reporteria.registro_de_bitacora SET actor_rol = 'Becario' WHERE secuencia = 2;
                ALTER TABLE reporteria.registro_de_bitacora ENABLE TRIGGER registro_de_bitacora_inmutable;
                """, conexion).ExecuteNonQueryAsync();
        }

        var alterada = await trabajo.Ejecutar();

        alterada.Integra.Should().BeFalse();
        alterada.SecuenciaAfectada.Should().Be(2);
        (await Alertas()).Should().Be(1);
        await using var alcance = _api.Services.CreateAsyncScope();
        var ultimo = await alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>().RegistrosDeBitacora
            .OrderByDescending(r => r.Secuencia).FirstAsync();
        ultimo.Accion.Should().Be(CatalogoDeAcciones.IntegridadComprometida);
        ultimo.ActorNombre.Should().Be(Auditoria.ProcesoDeVerificacion);
    }

    private async Task<int> Alertas()
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>().Outbox
            .CountAsync(m => m.Tipo == VerificarIntegridadDeLaBitacora.EventoDeAlerta);
    }
}
