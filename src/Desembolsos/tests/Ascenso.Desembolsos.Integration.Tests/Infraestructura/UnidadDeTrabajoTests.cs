using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

[Collection(PostgresCollection.Nombre)]
public class UnidadDeTrabajoTests
{
    private const string Cuenta = "01020000001234567891";
    private static readonly DateTimeOffset Ahora = new(2026, 11, 27, 15, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly PostgresFixture _pg;

    public UnidadDeTrabajoTests(PostgresFixture pg) => _pg = pg;

    private static DatosDePagoDelBecario Agregado(BecarioId id)
    {
        var titular = TitularDeLaCuenta.Crear("Ana Pérez", "V-12345678").Valor;
        var datos = DatosBancarios.Crear("Banco Uno", TipoDeCuenta.Ahorro, Cuenta, titular, new ReglaDeCuenta(20, null)).Valor;
        return DatosDePagoDelBecario.Registrar(id, "V-12345678", datos, false, Ahora).Valor;
    }

    private (DesembolsosDbContext Db, DatosDePagoRepository Repo, UnidadDeTrabajo Uow) Crear(UsuarioId? actor = null)
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.UsuarioId.Returns(actor ?? UsuarioId.Nuevo());
        usuario.Rol.Returns("Becario");
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);

        var db = _pg.CrearContexto();
        var registro = new RegistroDeAgregados();
        var repo = new DatosDePagoRepository(db, new ProtectorDeDatos(new EphemeralDataProtectionProvider()), registro);
        return (db, repo, new UnidadDeTrabajo(db, registro, usuario, reloj));
    }

    [Fact]
    public async Task Registro_exitoso_deja_datos_bitacora_y_outbox_sin_el_numero_completo()
    {
        var becarioId = BecarioId.Nuevo();
        var actor = UsuarioId.Nuevo();
        var (db, repo, uow) = Crear(actor);
        await using var ctx = db;

        await uow.IniciarTransaccionAsync(Ct);
        await repo.AgregarAsync(Agregado(becarioId), Ct);
        await uow.ConfirmarAsync(Ct);

        await using var lectura = _pg.CrearContexto();
        (await lectura.DatosDePago.AnyAsync(x => x.BecarioId == becarioId.Valor, Ct)).Should().BeTrue();

        var bitacora = await lectura.Bitacora.AsNoTracking().SingleAsync(x => x.BecarioId == becarioId.Valor, Ct);
        bitacora.Evento.Should().Be(nameof(DatosDePagoRegistrados));
        bitacora.ActorId.Should().Be(actor.Valor);
        bitacora.ActorRol.Should().Be("Becario");
        bitacora.OcurridoEn.Should().Be(Ahora);
        bitacora.CorrelacionId.Should().NotBeNullOrEmpty();
        bitacora.DatosJson.Should().Contain("7891").And.NotContain(Cuenta);

        var outbox = await lectura.Outbox.AsNoTracking().SingleAsync(x => x.Id == bitacora.Id, Ct);
        outbox.TipoEvento.Should().Be(nameof(DatosDePagoRegistrados));
        outbox.ProcesadoEn.Should().BeNull();
        outbox.PayloadJson.Should().Contain("7891").And.NotContain(Cuenta);
    }

    [Fact]
    public async Task Cambio_revertido_no_deja_datos_ni_bitacora_ni_outbox()
    {
        var becarioId = BecarioId.Nuevo();
        var agregado = Agregado(becarioId);
        var eventoId = agregado.EventosPendientes.Single().EventoId;
        var (db, repo, uow) = Crear();
        await using var ctx = db;

        await uow.IniciarTransaccionAsync(Ct);
        await repo.AgregarAsync(agregado, Ct);
        await uow.RevertirAsync(Ct);

        await using var lectura = _pg.CrearContexto();
        (await lectura.DatosDePago.AnyAsync(x => x.BecarioId == becarioId.Valor, Ct)).Should().BeFalse();
        (await lectura.Bitacora.AnyAsync(x => x.BecarioId == becarioId.Valor, Ct)).Should().BeFalse();
        (await lectura.Outbox.AnyAsync(x => x.Id == eventoId, Ct)).Should().BeFalse();
    }

    [Fact]
    public async Task Si_falla_la_bitacora_el_registro_no_se_confirma()
    {
        var becarioId = BecarioId.Nuevo();
        var agregado = Agregado(becarioId);
        var eventoId = agregado.EventosPendientes.Single().EventoId;

        // Fila previa con el mismo id: el INSERT de la bitácora chocará con su clave primaria.
        await using (var previo = _pg.CrearContexto())
        {
            previo.Bitacora.Add(new BitacoraFila
            {
                Id = eventoId, Evento = "previo", ActorId = Guid.NewGuid(), ActorRol = "x",
                OcurridoEn = Ahora, CorrelacionId = "c"
            });
            await previo.SaveChangesAsync(Ct);
        }

        var (db, repo, uow) = Crear();
        await using var ctx = db;
        await uow.IniciarTransaccionAsync(Ct);
        await repo.AgregarAsync(agregado, Ct);

        var confirmar = () => uow.ConfirmarAsync(Ct);
        await confirmar.Should().ThrowAsync<Exception>();
        await uow.RevertirAsync(Ct); // lo que hace TransaccionBehavior

        await using var lectura = _pg.CrearContexto();
        (await lectura.DatosDePago.AnyAsync(x => x.BecarioId == becarioId.Valor, Ct)).Should().BeFalse();
    }

    [Fact]
    public async Task CA_40_3_Segundo_registro_del_mismo_becario_lanza_ErrorDeNegocio_YaRegistrados()
    {
        var becarioId = BecarioId.Nuevo();

        var (db1, repo1, uow1) = Crear();
        await using (db1)
        {
            await uow1.IniciarTransaccionAsync(Ct);
            await repo1.AgregarAsync(Agregado(becarioId), Ct);
            await uow1.ConfirmarAsync(Ct);
        }

        var (db2, repo2, uow2) = Crear();
        await using var ctx2 = db2;
        await uow2.IniciarTransaccionAsync(Ct);
        await repo2.AgregarAsync(Agregado(becarioId), Ct);

        var confirmar = () => uow2.ConfirmarAsync(Ct);
        (await confirmar.Should().ThrowAsync<ErrorDeNegocioException>())
            .Where(e => e.Error.Codigo == "DatosDePago.YaRegistrados");
        await uow2.RevertirAsync(Ct);

        await using var lectura = _pg.CrearContexto();
        (await lectura.Bitacora.CountAsync(x => x.BecarioId == becarioId.Valor, Ct)).Should().Be(1);
    }

    [Fact]
    public async Task No_se_puede_iniciar_una_transaccion_si_ya_hay_una_activa()
    {
        var (db, _, uow) = Crear();
        await using var ctx = db;
        await uow.IniciarTransaccionAsync(Ct);

        var segunda = () => uow.IniciarTransaccionAsync(Ct);
        await segunda.Should().ThrowAsync<InvalidOperationException>();

        await uow.RevertirAsync(Ct);
    }

    [Fact]
    public async Task Confirmar_sin_transaccion_iniciada_falla()
    {
        var (db, _, uow) = Crear();
        await using var ctx = db;

        var confirmar = () => uow.ConfirmarAsync(Ct);
        await confirmar.Should().ThrowAsync<InvalidOperationException>();
    }

    [Theory]
    [InlineData("UPDATE desembolsos.bitacora SET evento = 'otro' WHERE id = {0}")]
    [InlineData("DELETE FROM desembolsos.bitacora WHERE id = {0}")]
    public async Task Registro_no_editable_la_bitacora_rechaza_UPDATE_y_DELETE(string sql)
    {
        var id = Guid.NewGuid();
        await using var db = _pg.CrearContexto();
        db.Bitacora.Add(new BitacoraFila
        {
            Id = id, Evento = "prueba", ActorId = Guid.NewGuid(), ActorRol = "x",
            OcurridoEn = Ahora, CorrelacionId = "c"
        });
        await db.SaveChangesAsync(Ct);

        var accion = () => db.Database.ExecuteSqlRawAsync(sql, id);

        await accion.Should().ThrowAsync<Exception>().WithMessage("*solo inserción*");
        (await db.Bitacora.AsNoTracking().SingleAsync(x => x.Id == id, Ct)).Evento.Should().Be("prueba");
    }
}
