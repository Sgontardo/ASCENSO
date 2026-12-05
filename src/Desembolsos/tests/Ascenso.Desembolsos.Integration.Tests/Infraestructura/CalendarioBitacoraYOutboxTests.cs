using Ascenso.Desembolsos.Application;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using Ascenso.Desembolsos.Infrastructure;
using Ascenso.Desembolsos.Integration.Tests.Apoyo;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

[Collection(PostgresCollection.Nombre)]
public class CalendarioBitacoraYOutboxTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 2, 20, 15, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly PostgresFixture _pg;

    public CalendarioBitacoraYOutboxTests(PostgresFixture pg) => _pg = pg;

    private ServiceProvider CrearProveedor(UsuarioId actor)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Desembolsos"] = _pg.CadenaDeConexion,
                ["SEGUIMIENTO_SIMULADO"] = "true",
                ["AREA7_CALENDARIO_SIMULADO"] = "true",
                ["IDENTIDAD_SIMULADO"] = "true",
                ["Hangfire:Habilitado"] = "false"
            })
            .Build();

        var usuario = Substitute.For<IUsuarioActual>();
        usuario.UsuarioId.Returns(actor);
        usuario.Rol.Returns(RolesDeAscenso.AdministradorFinanciero);
        usuario.Tiene2FA.Returns(true);
        usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(true);

        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AgregarAplicacion();
        servicios.AgregarInfraestructura(config, esDesarrollo: true);
        servicios.AddScoped(_ => usuario);
        servicios.Replace(ServiceDescriptor.Singleton(reloj));
        return servicios.BuildServiceProvider();
    }

    private async Task<(BecaId Beca, BecarioId Becario)> SembrarBecaAsync(
        bool conDatosDePago = true, decimal montoAprobado = 1200m)
    {
        var beca = BecaId.Nuevo();
        var becario = BecarioId.Nuevo();

        await using var db = _pg.CrearContexto();
        await new Infrastructure.Persistencia.BecasParaPagosRepository(db).AgregarAsync(
            new BecaParaPagos(
                beca, becario, Guid.NewGuid(), UniversidadId.Nuevo(), EstadoDeLaBeca.Activa,
                Dinero.Crear(montoAprobado, "USD").Valor, PeriodoAcademico.Crear("2026-1").Valor,
                false, false, 1, Ahora),
            Ct);

        if (conDatosDePago)
        {
            await new Infrastructure.Persistencia.DatosDePagoRepository(
                    db, ApoyoDePersistencia.Protector, new Infrastructure.Persistencia.RegistroDeAgregados())
                .AgregarAsync(ApoyoDePersistencia.Registrado(becario), Ct);
        }

        await db.SaveChangesAsync(Ct);
        return (beca, becario);
    }

    [Fact]
    public async Task Programar_calendario_valido_deja_calendario_bitacora_y_outbox()
    {
        var actor = UsuarioId.Nuevo();
        var (beca, becario) = await SembrarBecaAsync();
        await using var sp = CrearProveedor(actor);
        await using var alcance = sp.CreateAsyncScope();
        var sender = alcance.ServiceProvider.GetRequiredService<ISender>();

        var resultado = await sender.Send(new ProgramarCalendario(
            beca.Valor,
            ModalidadDePago.Mensual,
            new[]
            {
                new DesembolsoSolicitado(600m, new DateOnly(2026, 3, 1), TipoDeDestinatario.Becario),
                new DesembolsoSolicitado(600m, new DateOnly(2026, 4, 1), TipoDeDestinatario.Becario)
            }), Ct);

        resultado.EsExito.Should().BeTrue();

        await using var lectura = _pg.CrearContexto();
        (await lectura.Calendarios.AnyAsync(c => c.BecaId == beca.Valor, Ct)).Should().BeTrue();

        var bitacora = await lectura.Bitacora.AsNoTracking()
            .Where(b => b.BecarioId == becario.Valor)
            .ToListAsync(Ct);
        bitacora.Should().HaveCount(3);
        bitacora.Count(b => b.Evento == nameof(CalendarioDeDesembolsosProgramado)).Should().Be(1);
        bitacora.Count(b => b.Evento == nameof(DesembolsoProgramado)).Should().Be(2);
        bitacora.Should().OnlyContain(b =>
            b.ActorId == actor.Valor
            && b.ActorRol == RolesDeAscenso.AdministradorFinanciero
            && b.OcurridoEn == Ahora
            && !string.IsNullOrEmpty(b.CorrelacionId)
            && b.DatosJson.Contains(beca.Valor.ToString()));

        var ids = bitacora.Select(b => b.Id).ToList();
        var outbox = await lectura.Outbox.AsNoTracking()
            .Where(o => ids.Contains(o.Id))
            .ToListAsync(Ct);
        outbox.Should().HaveCount(3);
        outbox.Count(o => o.TipoEvento == nameof(CalendarioDeDesembolsosProgramado)).Should().Be(1);
        outbox.Count(o => o.TipoEvento == nameof(DesembolsoProgramado)).Should().Be(2);
        outbox.Should().OnlyContain(o => o.ProcesadoEn == null && o.CreadoEn == Ahora);
    }

    [Fact]
    public async Task Programar_calendario_rechazado_por_tope_no_deja_calendario_bitacora_ni_outbox()
    {
        var (beca, becario) = await SembrarBecaAsync(montoAprobado: 1200m);
        await using var sp = CrearProveedor(UsuarioId.Nuevo());
        await using var alcance = sp.CreateAsyncScope();
        var sender = alcance.ServiceProvider.GetRequiredService<ISender>();

        var resultado = await sender.Send(new ProgramarCalendario(
            beca.Valor,
            ModalidadDePago.PorSemestre,
            new[] { new DesembolsoSolicitado(1300m, new DateOnly(2026, 3, 1), TipoDeDestinatario.Becario) }), Ct);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Calendario.TopeExcedido");

        await using var lectura = _pg.CrearContexto();
        (await lectura.Calendarios.AnyAsync(c => c.BecaId == beca.Valor, Ct)).Should().BeFalse();
        (await lectura.Bitacora.AnyAsync(b => b.BecarioId == becario.Valor, Ct)).Should().BeFalse();

        var outbox = await lectura.Outbox.AsNoTracking().ToListAsync(Ct);
        outbox.Should().NotContain(o =>
            o.PayloadJson.Contains(beca.Valor.ToString()) || o.PayloadJson.Contains(becario.Valor.ToString()));
    }

    [Fact]
    public async Task Programar_sin_datos_de_pago_revierte_bitacora_y_calendario_pero_deja_aviso_en_outbox()
    {
        var (beca, becario) = await SembrarBecaAsync(conDatosDePago: false);
        await using var sp = CrearProveedor(UsuarioId.Nuevo());
        await using var alcance = sp.CreateAsyncScope();
        var sender = alcance.ServiceProvider.GetRequiredService<ISender>();

        var resultado = await sender.Send(new ProgramarCalendario(
            beca.Valor,
            ModalidadDePago.PorSemestre,
            new[] { new DesembolsoSolicitado(1200m, new DateOnly(2026, 3, 1), TipoDeDestinatario.Becario) }), Ct);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Calendario.SinDatosDePago");

        await using var lectura = _pg.CrearContexto();
        (await lectura.Calendarios.AnyAsync(c => c.BecaId == beca.Valor, Ct)).Should().BeFalse();
        (await lectura.Bitacora.AnyAsync(b => b.BecarioId == becario.Valor, Ct)).Should().BeFalse();

        var avisos = await lectura.Outbox.AsNoTracking()
            .Where(o => o.TipoEvento == nameof(BecarioDebeRegistrarDatosDePago))
            .ToListAsync(Ct);
        avisos.Should().ContainSingle(o => o.PayloadJson.Contains(beca.Valor.ToString()));
    }

    [Fact]
    public async Task Agregar_desembolso_valido_deja_bitacora_y_outbox_y_rechazado_no_deja_rastro()
    {
        var (beca, becario) = await SembrarBecaAsync(montoAprobado: 1200m);
        await using var sp = CrearProveedor(UsuarioId.Nuevo());

        await using (var alcance1 = sp.CreateAsyncScope())
        {
            var r1 = await alcance1.ServiceProvider.GetRequiredService<ISender>().Send(new ProgramarCalendario(
                beca.Valor,
                ModalidadDePago.Mensual,
                new[] { new DesembolsoSolicitado(900m, new DateOnly(2026, 3, 1), TipoDeDestinatario.Becario) }), Ct);
            r1.EsExito.Should().BeTrue();
        }

        await using (var alcance2 = sp.CreateAsyncScope())
        {
            var rRechazado = await alcance2.ServiceProvider.GetRequiredService<ISender>().Send(
                new AgregarDesembolsoAlCalendario(
                    beca.Valor,
                    new DesembolsoSolicitado(400m, new DateOnly(2026, 4, 1), TipoDeDestinatario.Becario)), Ct);
            rRechazado.EsFallo.Should().BeTrue();
            rRechazado.Error.Codigo.Should().Be("Calendario.TopeExcedido");
        }

        await using (var alcance3 = sp.CreateAsyncScope())
        {
            var rValido = await alcance3.ServiceProvider.GetRequiredService<ISender>().Send(
                new AgregarDesembolsoAlCalendario(
                    beca.Valor,
                    new DesembolsoSolicitado(300m, new DateOnly(2026, 4, 1), TipoDeDestinatario.Becario)), Ct);
            rValido.EsExito.Should().BeTrue();
        }

        await using var lectura = _pg.CrearContexto();
        var calendario = await lectura.Calendarios.AsNoTracking().SingleAsync(c => c.BecaId == beca.Valor, Ct);
        (await lectura.Desembolsos.CountAsync(d => d.CalendarioId == calendario.CalendarioId, Ct)).Should().Be(2);

        var bitacora = await lectura.Bitacora.AsNoTracking()
            .Where(b => b.BecarioId == becario.Valor)
            .ToListAsync(Ct);
        bitacora.Count(b => b.Evento == nameof(CalendarioDeDesembolsosProgramado)).Should().Be(1);
        bitacora.Count(b => b.Evento == nameof(DesembolsoProgramado)).Should().Be(2);

        var ids = bitacora.Select(b => b.Id).ToList();
        (await lectura.Outbox.CountAsync(o => ids.Contains(o.Id), Ct)).Should().Be(3);
    }
}
