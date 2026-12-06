using System.Text.Json;
using Ascenso.Desembolsos.Application;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure;
using Ascenso.Desembolsos.Infrastructure.Mensajeria;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Ascenso.Desembolsos.Integration.Tests.Apoyo;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

[Collection(PostgresCollection.Nombre)]
public class ConfirmacionBitacoraYOutboxTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 2, 20, 15, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly FechaPago = new(2026, 2, 19);
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly PostgresFixture _pg;

    public ConfirmacionBitacoraYOutboxTests(PostgresFixture pg) => _pg = pg;

    private ServiceProvider CrearProveedor(
        UsuarioId actor, AlmacenDeOtpSimulado almacenOtp, IConsultaEstadoBeca? seguimiento = null)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Desembolsos"] = _pg.CadenaDeConexion,
                ["SEGUIMIENTO_SIMULADO"] = "true",
                ["AREA7_CALENDARIO_SIMULADO"] = "true",
                ["AREA3_PROGRAMAS_SIMULADO"] = "true",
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
        servicios.Replace(ServiceDescriptor.Singleton(ApoyoDePersistencia.Protector));
        servicios.Replace(ServiceDescriptor.Singleton(almacenOtp));
        if (seguimiento is not null)
            servicios.Replace(ServiceDescriptor.Singleton(seguimiento));

        return servicios.BuildServiceProvider();
    }

    private async Task<(BecaId Beca, BecarioId Becario, DesembolsoId Desembolso)> SembrarProgramadoAsync(
        EstadoDeLaBeca estadoEnReplica = EstadoDeLaBeca.Activa, string ultimosCuatro = "8899")
    {
        var beca = BecaId.Nuevo();
        var becario = BecarioId.Nuevo();
        var periodoCodigo = PeriodoAcademico.Crear("2026-1").Valor;
        var periodo = PeriodoDelCalendario.Crear(
            periodoCodigo, new DateOnly(2026, 3, 1), new DateOnly(2026, 6, 30)).Valor;
        var condiciones = new CondicionesParaProgramar(
            beca, becario, EstadoDeBecaParaCalendario.Activa, false, false, true);
        var calendario = CalendarioDeDesembolsos.Programar(
            condiciones,
            MontoAprobado.Crear(Dinero.Crear(1200m, "USD").Valor, periodoCodigo).Valor,
            periodo,
            ModalidadDePago.Mensual,
            new[] { new DesembolsoPropuesto(Dinero.Crear(300m, "USD").Valor, new DateOnly(2026, 3, 1), Destinatario.ParaBecario(becario)) },
            Ahora).Valor;

        await using var db = _pg.CrearContexto();
        await new BecasParaPagosRepository(db).AgregarAsync(
            new BecaParaPagos(
                beca, becario, Guid.NewGuid(), UniversidadId.Nuevo(), estadoEnReplica,
                Dinero.Crear(1200m, "USD").Valor, periodoCodigo, false, false, 1, Ahora),
            Ct);
        await new DatosDePagoRepository(db, ApoyoDePersistencia.Protector, new RegistroDeAgregados())
            .AgregarAsync(ApoyoDePersistencia.Registrado(becario, ultimosCuatro), Ct);

        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);
        await new CalendarioDesembolsosRepository(db, new RegistroDeAgregados(), reloj)
            .AgregarAsync(calendario, Ct);

        await db.SaveChangesAsync(Ct);
        return (beca, becario, calendario.Desembolsos.Single().Id);
    }

    private static string CodigoEmitido(
        AlmacenDeOtpSimulado almacen, UsuarioId actor, DesembolsoId desembolsoId, BecarioId becario,
        decimal monto = 300m, string referencia = "REF-4307")
    {
        var pago = DatosDelPago.Crear(
            FechaPago, Dinero.Crear(monto, "USD").Valor, "Transferencia", referencia,
            Destinatario.ParaBecario(becario)).Valor;
        var huella = HuellaDeConfirmacionDePago.Calcular(desembolsoId, pago, false);
        return almacen.CodigoPendiente(actor.Valor, OperacionesSensibles.ConfirmarDesembolso, huella)!;
    }

    [Fact]
    public async Task Confirmar_desembolso_valido_deja_bitacora_completa_y_DesembolsoPagado_en_outbox_sin_cuenta_completa()
    {
        var actor = UsuarioId.Nuevo();
        var almacen = new AlmacenDeOtpSimulado();
        var (beca, becario, desembolsoId) = await SembrarProgramadoAsync(ultimosCuatro: "8899");
        var cuentaCompleta = ApoyoDePersistencia.Cuenta("8899");

        await using var sp = CrearProveedor(actor, almacen);

        await using (var s1 = sp.CreateAsyncScope())
        {
            var r1 = await s1.ServiceProvider.GetRequiredService<ISender>().Send(
                new SolicitarConfirmacionDeDesembolso(
                    desembolsoId.Valor, FechaPago, 300m, "USD", "Transferencia", "REF-4307",
                    "Becario", becario.Valor, false), Ct);
            r1.EsExito.Should().BeTrue();
        }

        var codigo = CodigoEmitido(almacen, actor, desembolsoId, becario);

        await using (var s2 = sp.CreateAsyncScope())
        {
            var r2 = await s2.ServiceProvider.GetRequiredService<ISender>().Send(
                new ConfirmarDesembolso(
                    desembolsoId.Valor, FechaPago, 300m, "USD", "Transferencia", "REF-4307",
                    "Becario", becario.Valor, false, codigo), Ct);
            r2.EsExito.Should().BeTrue();
        }

        await using var lectura = _pg.CrearContexto();
        var bitacora = await lectura.Bitacora.AsNoTracking()
            .SingleAsync(b => b.BecarioId == becario.Valor && b.Evento == nameof(DesembolsoPagado), Ct);

        bitacora.ActorId.Should().Be(actor.Valor);
        bitacora.ActorRol.Should().Be(RolesDeAscenso.AdministradorFinanciero);
        bitacora.OcurridoEn.Should().Be(Ahora);
        bitacora.CorrelacionId.Should().NotBeNullOrWhiteSpace();
        bitacora.DatosJson.Should().NotContain(cuentaCompleta);

        using var doc = JsonDocument.Parse(bitacora.DatosJson);
        var raiz = doc.RootElement;
        raiz.GetProperty("monto").GetDecimal().Should().Be(300m);
        raiz.GetProperty("moneda").GetString().Should().Be("USD");
        raiz.GetProperty("referencia").GetString().Should().Be("REF-4307");
        raiz.GetProperty("destinatarioTipo").GetString().Should().Be("Becario");
        raiz.GetProperty("destinatarioId").GetGuid().Should().Be(becario.Valor);
        raiz.GetProperty("cuentaDestinoEnmascarada").GetString().Should().EndWith("8899");

        var outbox = await lectura.Outbox.AsNoTracking().SingleAsync(o => o.Id == bitacora.Id, Ct);
        outbox.TipoEvento.Should().Be(nameof(DesembolsoPagado));
        outbox.CreadoEn.Should().Be(Ahora);
        outbox.ProcesadoEn.Should().BeNull();
        outbox.PayloadJson.Should().Contain(beca.Valor.ToString())
            .And.Contain("REF-4307")
            .And.Contain("8899")
            .And.NotContain(cuentaCompleta);
    }

    [Theory]
    [InlineData("BecaRevocada")]
    [InlineData("SeguimientoCaido")]
    [InlineData("OtpIncorrecto")]
    [InlineData("MontoExcedido")]
    public async Task Confirmacion_rechazada_no_deja_DesembolsoPagado_en_bitacora_ni_en_outbox(string caso)
    {
        var actor = UsuarioId.Nuevo();
        var almacen = new AlmacenDeOtpSimulado();
        var estadoReplica = caso == "BecaRevocada" ? EstadoDeLaBeca.Revocada : EstadoDeLaBeca.Activa;
        var (beca, becario, desembolsoId) = await SembrarProgramadoAsync(estadoEnReplica: estadoReplica);

        IConsultaEstadoBeca? seguimiento = null;
        if (caso == "SeguimientoCaido")
        {
            seguimiento = Substitute.For<IConsultaEstadoBeca>();
            seguimiento.EstadoParaPagosAsync(beca, Arg.Any<CancellationToken>())
                .Returns(Result.Fallo<EstadoBecaParaPagos>(CalendarioErrors.EstadoDeBecaNoVerificable));
        }

        await using var sp = CrearProveedor(actor, almacen, seguimiento);

        await using (var s1 = sp.CreateAsyncScope())
        {
            (await s1.ServiceProvider.GetRequiredService<ISender>().Send(
                new SolicitarConfirmacionDeDesembolso(
                    desembolsoId.Valor, FechaPago, 300m, "USD", "Transferencia", "REF-RECHAZO",
                    "Becario", becario.Valor, false), Ct)).EsExito.Should().BeTrue();
        }

        var codigo = CodigoEmitido(almacen, actor, desembolsoId, becario, referencia: "REF-RECHAZO");
        if (caso == "OtpIncorrecto")
            codigo = codigo == "000000" ? "999999" : "000000";

        var montoConfirmacion = caso == "MontoExcedido" ? 350m : 300m;
        if (caso == "MontoExcedido")
        {
            // Emitir un comprobante válido directo sobre 350 para ejercitar el rechazo del dominio dentro de la transacción.
            var huella350 = HuellaDeConfirmacionDePago.Calcular(
                desembolsoId,
                DatosDelPago.Crear(FechaPago, Dinero.Crear(350m, "USD").Valor, "Transferencia", "REF-RECHAZO",
                    Destinatario.ParaBecario(becario)).Valor,
                false);
            var otpSim = new ServicioOtpSimulado(almacen, new RelojManual(Ahora),
                Microsoft.Extensions.Logging.Abstractions.NullLogger<ServicioOtpSimulado>.Instance);
            await otpSim.EmitirAsync(actor.Valor, OperacionesSensibles.ConfirmarDesembolso, huella350, Ct);
            codigo = almacen.CodigoPendiente(actor.Valor, OperacionesSensibles.ConfirmarDesembolso, huella350)!;
        }

        await using (var s2 = sp.CreateAsyncScope())
        {
            var r2 = await s2.ServiceProvider.GetRequiredService<ISender>().Send(
                new ConfirmarDesembolso(
                    desembolsoId.Valor, FechaPago, montoConfirmacion, "USD", "Transferencia", "REF-RECHAZO",
                    "Becario", becario.Valor, false, codigo), Ct);
            r2.EsFallo.Should().BeTrue();
        }

        await using var lectura = _pg.CrearContexto();
        var fila = await lectura.Desembolsos.AsNoTracking()
            .SingleAsync(d => d.DesembolsoId == desembolsoId.Valor, Ct);
        fila.Estado.Should().Be("Programado");
        fila.ConfirmadoEn.Should().BeNull();
        fila.PagoReferencia.Should().BeNull();

        (await lectura.Bitacora.AnyAsync(
            b => b.BecarioId == becario.Valor && b.Evento == nameof(DesembolsoPagado), Ct)).Should().BeFalse();

        var eventosOutbox = await lectura.Outbox.AsNoTracking()
            .Where(o => o.TipoEvento == nameof(DesembolsoPagado))
            .ToListAsync(Ct);
        eventosOutbox.Should().NotContain(o => o.PayloadJson.Contains(desembolsoId.Valor.ToString()));

        if (caso == "OtpIncorrecto")
        {
            (await lectura.Bitacora.AnyAsync(
                b => b.BecarioId == becario.Valor && b.Evento == "VerificacionFallida", Ct)).Should().BeTrue();
        }
    }

    [Theory]
    [InlineData("UPDATE desembolsos.bitacora SET datos_json = '{{}}'::jsonb WHERE id = {0}")]
    [InlineData("DELETE FROM desembolsos.bitacora WHERE id = {0}")]
    public async Task CA_43_7_la_confirmacion_registrada_en_bitacora_no_se_puede_editar_ni_eliminar(string sql)
    {
        var actor = UsuarioId.Nuevo();
        var almacen = new AlmacenDeOtpSimulado();
        var (_, becario, desembolsoId) = await SembrarProgramadoAsync();

        await using var sp = CrearProveedor(actor, almacen);
        await using (var s1 = sp.CreateAsyncScope())
        {
            await s1.ServiceProvider.GetRequiredService<ISender>().Send(
                new SolicitarConfirmacionDeDesembolso(
                    desembolsoId.Valor, FechaPago, 300m, "USD", "Transferencia", "REF-INMUTABLE",
                    "Becario", becario.Valor, false), Ct);
        }

        var codigo = CodigoEmitido(almacen, actor, desembolsoId, becario, referencia: "REF-INMUTABLE");
        await using (var s2 = sp.CreateAsyncScope())
        {
            (await s2.ServiceProvider.GetRequiredService<ISender>().Send(
                new ConfirmarDesembolso(
                    desembolsoId.Valor, FechaPago, 300m, "USD", "Transferencia", "REF-INMUTABLE",
                    "Becario", becario.Valor, false, codigo), Ct)).EsExito.Should().BeTrue();
        }

        await using var db = _pg.CrearContexto();
        var original = await db.Bitacora.AsNoTracking()
            .SingleAsync(b => b.BecarioId == becario.Valor && b.Evento == nameof(DesembolsoPagado), Ct);

        Func<Task> intento = () => db.Database.ExecuteSqlRawAsync(sql, original.Id);

        await intento.Should().ThrowAsync<Exception>().WithMessage("*solo inserción*");

        var intacto = await db.Bitacora.AsNoTracking().SingleAsync(b => b.Id == original.Id, Ct);
        intacto.DatosJson.Should().Be(original.DatosJson);
        intacto.ActorId.Should().Be(actor.Valor);
    }

    [Fact]
    public async Task Notificacion_de_DesembolsoPagado_por_outbox_y_falla_al_notificar_no_revierte_el_pago()
    {
        var actor = UsuarioId.Nuevo();
        var almacen = new AlmacenDeOtpSimulado();
        var (_, becario, desembolsoId) = await SembrarProgramadoAsync();

        var publicador = Substitute.For<IPublicadorDeIntegracion>();
        publicador.Publicar(Arg.Any<OutboxFila>(), Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new HttpRequestException("Comunicaciones no disponible"));

        await using var sp = CrearProveedor(actor, almacen);
        await using (var s1 = sp.CreateAsyncScope())
        {
            await s1.ServiceProvider.GetRequiredService<ISender>().Send(
                new SolicitarConfirmacionDeDesembolso(
                    desembolsoId.Valor, FechaPago, 300m, "USD", "Transferencia", "REF-OUTBOX-FAIL",
                    "Becario", becario.Valor, false), Ct);
        }

        var codigo = CodigoEmitido(almacen, actor, desembolsoId, becario, referencia: "REF-OUTBOX-FAIL");
        await using (var s2 = sp.CreateAsyncScope())
        {
            (await s2.ServiceProvider.GetRequiredService<ISender>().Send(
                new ConfirmarDesembolso(
                    desembolsoId.Valor, FechaPago, 300m, "USD", "Transferencia", "REF-OUTBOX-FAIL",
                    "Becario", becario.Valor, false, codigo), Ct)).EsExito.Should().BeTrue();
        }

        await using var db = _pg.CrearContexto();
        var bitacora = await db.Bitacora.AsNoTracking()
            .SingleAsync(b => b.BecarioId == becario.Valor && b.Evento == nameof(DesembolsoPagado), Ct);

        // Simulamos un despachador con Comunicaciones caído: registra el fallo sin revertir el pago.
        var serviciosFallo = new ServiceCollection();
        serviciosFallo.AddLogging();
        serviciosFallo.AddDbContext<DesembolsosDbContext>(o => o.ConfigurarDesembolsos(_pg.CadenaDeConexion));
        serviciosFallo.AddSingleton<IReloj>(new RelojManual(Ahora));
        serviciosFallo.AddSingleton(publicador);
        serviciosFallo.AddScoped<DespachadorDeOutbox>();
        await using var spFallo = serviciosFallo.BuildServiceProvider();

        using (var alcanceDespacho = spFallo.CreateScope())
        {
            var despachado = await alcanceDespacho.ServiceProvider.GetRequiredService<DespachadorDeOutbox>()
                .ProcesarAsync(bitacora.Id, Ct);
            despachado.Should().BeFalse();
        }

        await using var verificacion = _pg.CrearContexto();
        (await verificacion.Desembolsos.AsNoTracking().SingleAsync(d => d.DesembolsoId == desembolsoId.Valor, Ct))
            .Estado.Should().Be("Pagado");
        var outboxPendiente = await verificacion.Outbox.AsNoTracking().SingleAsync(o => o.Id == bitacora.Id, Ct);
        outboxPendiente.ProcesadoEn.Should().BeNull();
        outboxPendiente.Intentos.Should().Be(1);
    }
}
