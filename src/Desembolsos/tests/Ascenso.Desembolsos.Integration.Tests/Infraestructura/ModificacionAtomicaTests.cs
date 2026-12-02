using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using static Ascenso.Desembolsos.Integration.Tests.Apoyo.ApoyoDePersistencia;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

[Collection(PostgresCollection.Nombre)]
public class ModificacionAtomicaTests
{
    private const string Rol = "AdministradorFinanciero";
    private readonly PostgresFixture _pg;

    public ModificacionAtomicaTests(PostgresFixture pg) => _pg = pg;

    private sealed class UsuarioFijo : IUsuarioActual
    {
        public UsuarioFijo(UsuarioId id, string rol) { UsuarioId = id; Rol = rol; }
        public UsuarioId UsuarioId { get; }
        public string Rol { get; }
        public BecarioId? BecarioId => null;
        public string Identificacion => string.Empty;
        public bool Tiene2FA => true;
        public bool TieneRol(string rol) => rol == Rol;
    }

    private async Task<BecarioId> SembrarAsync()
    {
        var becario = BecarioId.Nuevo();
        await using var db = _pg.CrearContexto();
        await new DatosDePagoRepository(db, Protector, new RegistroDeAgregados())
            .AgregarAsync(Registrado(becario), default);
        await db.SaveChangesAsync();
        return becario;
    }

    private async Task ModificarEnTransaccionAsync(BecarioId becario, UsuarioId actor, bool confirmar)
    {
        var nuevos = Bancarios("9876");
        await using var db = _pg.CrearContexto();
        var registro = new RegistroDeAgregados();
        var repo = new DatosDePagoRepository(db, Protector, registro);
        var uow = new UnidadDeTrabajo(db, registro, new UsuarioFijo(actor, Rol), new RelojManual(Ahora));

        await uow.IniciarTransaccionAsync(default);
        var a = (await repo.ObtenerParaActualizarAsync(becario, default))!;
        a.Modificar(nuevos, false, IdBecario, Comprobante(actor, becario, nuevos), actor, Rol, Ahora)
            .EsExito.Should().BeTrue();
        await repo.ActualizarAsync(a, default);

        if (confirmar)
            await uow.ConfirmarAsync(default);
        else
            await uow.RevertirAsync(default);
    }

    [Fact]
    public async Task Al_confirmar_el_cambio_llega_a_bitacora_y_outbox_sin_numero_completo()
    {
        var becario = await SembrarAsync();
        var actor = UsuarioId.Nuevo();

        await ModificarEnTransaccionAsync(becario, actor, confirmar: true);

        await using var db = _pg.CrearContexto();
        var bit = await db.Bitacora.AsNoTracking()
            .SingleAsync(b => b.BecarioId == becario.Valor && b.Evento == "DatosDePagoModificados");
        bit.ActorId.Should().Be(actor.Valor);
        bit.ActorRol.Should().Be(Rol);
        bit.DatosJson.Should().Contain("1234").And.Contain("9876").And.Contain(Rol)
            .And.NotContain(Cuenta("9876")).And.NotContain(Cuenta("1234"));

        var outbox = await db.Outbox.AsNoTracking().SingleAsync(o => o.Id == bit.Id);
        outbox.TipoEvento.Should().Be("DatosDePagoModificados");
        outbox.ProcesadoEn.Should().BeNull();
        outbox.PayloadJson.Should().Contain(Rol).And.NotContain(Cuenta("9876"));

        (await db.DatosDePagoHistorial.CountAsync(h => h.BecarioId == becario.Valor)).Should().Be(1);
    }

    [Fact]
    public async Task Si_se_revierte_no_quedan_cambio_historial_bitacora_ni_outbox()
    {
        var becario = await SembrarAsync();

        await ModificarEnTransaccionAsync(becario, UsuarioId.Nuevo(), confirmar: false);

        await using var db = _pg.CrearContexto();
        (await db.DatosDePago.AsNoTracking().SingleAsync(x => x.BecarioId == becario.Valor))
            .UltimosCuatro.Should().Be("1234");
        (await db.DatosDePagoHistorial.CountAsync(h => h.BecarioId == becario.Valor)).Should().Be(0);
        (await db.Bitacora.CountAsync(b => b.BecarioId == becario.Valor)).Should().Be(0);
    }
}
