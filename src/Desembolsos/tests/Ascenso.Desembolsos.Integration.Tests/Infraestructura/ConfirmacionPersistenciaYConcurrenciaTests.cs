using System.Net;
using Ascenso.Desembolsos.Application;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Infrastructure.Programas;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Ascenso.Desembolsos.Integration.Tests.Apoyo;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using NSubstitute;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

[Collection(PostgresCollection.Nombre)]
public partial class ConfirmacionPersistenciaYConcurrenciaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 2, 20, 15, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly FechaPago = new(2026, 2, 19);
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly PostgresFixture _pg;

    public ConfirmacionPersistenciaYConcurrenciaTests(PostgresFixture pg) => _pg = pg;

    private (DesembolsosDbContext Db, CalendarioDesembolsosRepository Repo) CrearRepositorio()
    {
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);
        var db = _pg.CrearContexto();
        return (db, new CalendarioDesembolsosRepository(db, new RegistroDeAgregados(), reloj));
    }

    private async Task<(BecaId Beca, BecarioId Becario, Guid ProgramaId, CalendarioDeDesembolsos Calendario, DesembolsoId Desembolso)>
        SembrarCalendarioProgramadoAsync(decimal monto = 300m, DateOnly? fechaProgramada = null, Guid? programaId = null)
    {
        var beca = BecaId.Nuevo();
        var becario = BecarioId.Nuevo();
        var programa = programaId ?? Guid.NewGuid();
        var fecha = fechaProgramada ?? new DateOnly(2026, 3, 1);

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
            new[] { new DesembolsoPropuesto(Dinero.Crear(monto, "USD").Valor, fecha, Destinatario.ParaBecario(becario)) },
            Ahora).Valor;

        await using var db = _pg.CrearContexto();
        await new BecasParaPagosRepository(db).AgregarAsync(
            new BecaParaPagos(
                beca, becario, programa, UniversidadId.Nuevo(), EstadoDeLaBeca.Activa,
                Dinero.Crear(1200m, "USD").Valor, periodoCodigo, false, false, 1, Ahora),
            Ct);
        await new DatosDePagoRepository(db, ApoyoDePersistencia.Protector, new RegistroDeAgregados())
            .AgregarAsync(ApoyoDePersistencia.Registrado(becario, "4321"), Ct);

        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);
        await new CalendarioDesembolsosRepository(db, new RegistroDeAgregados(), reloj)
            .AgregarAsync(calendario, Ct);

        await db.SaveChangesAsync(Ct);
        return (beca, becario, programa, calendario, calendario.Desembolsos.Single().Id);
    }

    private ServiceProvider CrearProveedor(
        Func<UsuarioId> actorActual, IConsultaEstadoBeca? seguimiento = null, AlmacenDeOtpSimulado? almacenOtp = null,
        IConsultaDePeriodo? periodos = null)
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

        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AgregarAplicacion();
        servicios.AgregarInfraestructura(config, esDesarrollo: true);
        servicios.AddScoped(_ =>
        {
            var u = Substitute.For<IUsuarioActual>();
            u.UsuarioId.Returns(actorActual());
            u.Rol.Returns(RolesDeAscenso.AdministradorFinanciero);
            u.Tiene2FA.Returns(true);
            u.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(true);
            return u;
        });
        servicios.Replace(ServiceDescriptor.Singleton(reloj));
        if (periodos is not null) servicios.AddSingleton(periodos);
        servicios.Replace(ServiceDescriptor.Singleton(ApoyoDePersistencia.Protector));
        if (almacenOtp is not null)
            servicios.Replace(ServiceDescriptor.Singleton(almacenOtp));
        if (seguimiento is not null)
            servicios.Replace(ServiceDescriptor.Singleton(seguimiento));

        return servicios.BuildServiceProvider();
    }

    // ── Bloqueo de fila y concurrencia (CA-43.5) ──────────────────────────────

    [Fact]
    public async Task ObtenerPorDesembolsoConBloqueo_serializa_dos_transacciones_sobre_el_mismo_calendario()
    {
        var (beca, becario, _, _, desembolsoId) = await SembrarCalendarioProgramadoAsync(300m);

        var (db1, repo1) = CrearRepositorio();
        var (db2, repo2) = CrearRepositorio();
        await using var _1 = db1;
        await using var _2 = db2;
        ICalendarioPorDesembolsoRepository porDesembolso1 = repo1;
        ICalendarioPorDesembolsoRepository porDesembolso2 = repo2;

        await using var tx1 = await db1.Database.BeginTransactionAsync(Ct);
        await using var tx2 = await db2.Database.BeginTransactionAsync(Ct);

        var cal1 = (await porDesembolso1.ObtenerPorDesembolsoConBloqueoAsync(desembolsoId, Ct))!;

        var tareaBloqueada = Task.Run(() => porDesembolso2.ObtenerPorDesembolsoConBloqueoAsync(desembolsoId, Ct));
        await Task.Delay(150, Ct);
        tareaBloqueada.IsCompleted.Should().BeFalse("SELECT … FOR UPDATE debe retener a la segunda transacción");

        var pago = DatosDelPago.Crear(
            FechaPago, Dinero.Crear(300m, "USD").Valor, "Transferencia", "REF-LOCK-1",
            Destinatario.ParaBecario(becario)).Valor.ConCuentaDestino("**** 4321");
        var actor = UsuarioId.Nuevo();
        var huella = HuellaDeConfirmacionDePago.Calcular(desembolsoId, pago, false);
        var otp = new ComprobanteOtp(OperacionesSensibles.ConfirmarDesembolso, actor.Valor, huella, Ahora);

        cal1.ConfirmarPago(
                desembolsoId, pago, new EstadoBecaParaPagos(beca, EstadoDeBecaParaCalendario.Activa),
                otp, false, actor, Ahora)
            .EsExito.Should().BeTrue();
        await repo1.ActualizarAsync(cal1, Ct);
        await db1.SaveChangesAsync(Ct);
        await tx1.CommitAsync(Ct);

        var cal2 = (await tareaBloqueada)!;
        cal2.Desembolsos.Single().Estado.Should().Be(EstadoDesembolso.Pagado);
        await tx2.RollbackAsync(Ct);
    }

    [Fact]
    public async Task CA_43_5_dos_confirmaciones_simultaneas_del_mismo_desembolso_producen_un_solo_efecto()
    {
        var (beca, becario, _, _, desembolsoId) = await SembrarCalendarioProgramadoAsync(300m);
        var admin1 = UsuarioId.Nuevo();
        var admin2 = UsuarioId.Nuevo();
        var actorEnCurso = new AsyncLocal<UsuarioId>();
        var almacen = new AlmacenDeOtpSimulado();

        // Barrera en la consulta a Seguimiento: asegura que ambos administradores entren a la vez al bloqueo de fila.
        var llegadas = 0;
        var ambosListos = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var seguimiento = Substitute.For<IConsultaEstadoBeca>();
        seguimiento.EstadoParaPagosAsync(beca, Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                if (Interlocked.Increment(ref llegadas) == 2)
                    ambosListos.TrySetResult();
                await ambosListos.Task.WaitAsync(TimeSpan.FromSeconds(5));
                return Result.Exito(new EstadoBecaParaPagos(beca, EstadoDeBecaParaCalendario.Activa));
            });

        await using var sp = CrearProveedor(() => actorEnCurso.Value, seguimiento, almacen);

        async Task<string> SolicitarCodigoAsync(UsuarioId admin)
        {
            actorEnCurso.Value = admin;
            await using var alcance = sp.CreateAsyncScope();
            var sender = alcance.ServiceProvider.GetRequiredService<ISender>();
            var r = await sender.Send(new SolicitarConfirmacionDeDesembolso(
                desembolsoId.Valor, FechaPago, 300m, "USD", "Transferencia", "REF-SIM-1",
                "Becario", becario.Valor, false), Ct);
            r.EsExito.Should().BeTrue();

            var pago = DatosDelPago.Crear(
                FechaPago, Dinero.Crear(300m, "USD").Valor, "Transferencia", "REF-SIM-1",
                Destinatario.ParaBecario(becario)).Valor;
            var huella = HuellaDeConfirmacionDePago.Calcular(desembolsoId, pago, false);
            return almacen.CodigoPendiente(admin.Valor, OperacionesSensibles.ConfirmarDesembolso, huella)!;
        }

        var codigo1 = await SolicitarCodigoAsync(admin1);
        var codigo2 = await SolicitarCodigoAsync(admin2);

        async Task<Result<ConfirmacionDeDesembolsoDto>> ConfirmarAsync(UsuarioId admin, string codigo)
        {
            actorEnCurso.Value = admin;
            await using var alcance = sp.CreateAsyncScope();
            var sender = alcance.ServiceProvider.GetRequiredService<ISender>();
            return await sender.Send(new ConfirmarDesembolso(
                desembolsoId.Valor, FechaPago, 300m, "USD", "Transferencia", "REF-SIM-1",
                "Becario", becario.Valor, false, codigo), Ct);
        }

        var resultados = await Task.WhenAll(
            Task.Run(() => ConfirmarAsync(admin1, codigo1)),
            Task.Run(() => ConfirmarAsync(admin2, codigo2)));

        resultados.Count(r => r.EsExito).Should().Be(1);
        resultados.Single(r => r.EsFallo).Error.Codigo.Should().Be("Desembolso.YaProcesado");

        await using var lectura = _pg.CrearContexto();
        var filas = await lectura.Desembolsos.AsNoTracking()
            .Where(d => d.DesembolsoId == desembolsoId.Valor)
            .ToListAsync(Ct);
        filas.Should().ContainSingle().Which.Estado.Should().Be("Pagado");

        var bitacora = await lectura.Bitacora.AsNoTracking()
            .Where(b => b.BecarioId == becario.Valor && b.Evento == nameof(DesembolsoPagado))
            .ToListAsync(Ct);
        bitacora.Should().ContainSingle();

        var outbox = await lectura.Outbox.AsNoTracking()
            .Where(o => o.Id == bitacora[0].Id)
            .ToListAsync(Ct);
        outbox.Should().ContainSingle().Which.TipoEvento.Should().Be(nameof(DesembolsoPagado));
    }

    // ── Pago parcial y reconstitución de campos de pago (CA-43.6) ─────────────

    [Fact]
    public async Task CA_43_6_pago_parcial_persiste_datos_del_pago_y_crea_el_nuevo_Programado_con_origen()
    {
        var (_, becario, _, calendario, desembolsoId) = await SembrarCalendarioProgramadoAsync(300m);
        var admin = UsuarioId.Nuevo();
        var almacen = new AlmacenDeOtpSimulado();
        await using var sp = CrearProveedor(() => admin, almacenOtp: almacen);

        await using (var alcance1 = sp.CreateAsyncScope())
        {
            var r1 = await alcance1.ServiceProvider.GetRequiredService<ISender>().Send(
                new SolicitarConfirmacionDeDesembolso(
                    desembolsoId.Valor, FechaPago, 200m, "USD", "Transferencia", "REF-PARCIAL",
                    "Becario", becario.Valor, ConfirmaPagoParcial: true), Ct);
            r1.EsExito.Should().BeTrue();
        }

        var pagoHuella = DatosDelPago.Crear(
            FechaPago, Dinero.Crear(200m, "USD").Valor, "Transferencia", "REF-PARCIAL",
            Destinatario.ParaBecario(becario)).Valor;
        var huella = HuellaDeConfirmacionDePago.Calcular(desembolsoId, pagoHuella, true);
        var codigo = almacen.CodigoPendiente(admin.Valor, OperacionesSensibles.ConfirmarDesembolso, huella)!;

        await using (var alcance2 = sp.CreateAsyncScope())
        {
            var r2 = await alcance2.ServiceProvider.GetRequiredService<ISender>().Send(
                new ConfirmarDesembolso(
                    desembolsoId.Valor, FechaPago, 200m, "USD", "Transferencia", "REF-PARCIAL",
                    "Becario", becario.Valor, ConfirmaPagoParcial: true, codigo), Ct);
            r2.EsExito.Should().BeTrue();
        }

        var (db, repo) = CrearRepositorio();
        await using var _ = db;
        ICalendarioPorDesembolsoRepository porDesembolso = repo;
        var reconstituido = (await porDesembolso.ObtenerPorDesembolsoAsync(desembolsoId, Ct))!;

        reconstituido.Id.Should().Be(calendario.Id);
        reconstituido.Desembolsos.Should().HaveCount(2);

        var pagado = reconstituido.Desembolsos.Single(d => d.Id == desembolsoId);
        pagado.Estado.Should().Be(EstadoDesembolso.Pagado);
        pagado.Monto.Monto.Should().Be(200m);
        pagado.ConfirmadoEn.Should().Be(Ahora);
        pagado.Pago.Should().NotBeNull();
        pagado.Pago!.FechaDePago.Should().Be(FechaPago);
        pagado.Pago.Monto.Monto.Should().Be(200m);
        pagado.Pago.Metodo.Should().Be("Transferencia");
        pagado.Pago.Referencia.Should().Be("REF-PARCIAL");
        pagado.Pago.CuentaDestinoEnmascarada.Should().EndWith("4321");

        var diferencia = reconstituido.Desembolsos.Single(d => d.Id != desembolsoId);
        diferencia.Estado.Should().Be(EstadoDesembolso.Programado);
        diferencia.Monto.Monto.Should().Be(100m);
        diferencia.FechaProgramada.Should().Be(pagado.FechaProgramada);
        diferencia.DesembolsoOrigenId.Should().Be(desembolsoId);
    }

    // ── Conciliación de pagos posteriores a un cambio de estado ──────────────

    [Fact]
    public async Task Conciliacion_persiste_en_tabla_bitacora_y_outbox_con_unicidad_por_desembolso()
    {
        var (beca, becario, _, _, desembolsoId) = await SembrarCalendarioProgramadoAsync(300m);
        var admin = UsuarioId.Nuevo();
        var almacen = new AlmacenDeOtpSimulado();
        await using var sp = CrearProveedor(() => admin, almacenOtp: almacen);

        await using (var s1 = sp.CreateAsyncScope())
        {
            await s1.ServiceProvider.GetRequiredService<ISender>().Send(
                new SolicitarConfirmacionDeDesembolso(
                    desembolsoId.Valor, FechaPago, 300m, "USD", "Transferencia", "REF-CONC",
                    "Becario", becario.Valor, false), Ct);
        }
        var huella = HuellaDeConfirmacionDePago.Calcular(
            desembolsoId,
            DatosDelPago.Crear(FechaPago, Dinero.Crear(300m, "USD").Valor, "Transferencia", "REF-CONC",
                Destinatario.ParaBecario(becario)).Valor,
            false);
        var codigo = almacen.CodigoPendiente(admin.Valor, OperacionesSensibles.ConfirmarDesembolso, huella)!;

        await using (var s2 = sp.CreateAsyncScope())
        {
            (await s2.ServiceProvider.GetRequiredService<ISender>().Send(
                new ConfirmarDesembolso(
                    desembolsoId.Valor, FechaPago, 300m, "USD", "Transferencia", "REF-CONC",
                    "Becario", becario.Valor, false, codigo), Ct)).EsExito.Should().BeTrue();
        }

        var instanteRevocacion = Ahora.AddMinutes(-10);
        await using (var s3 = sp.CreateAsyncScope())
        {
            var uow = s3.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>();
            var conciliador = s3.ServiceProvider.GetRequiredService<IConciliadorDePagos>();
            await uow.IniciarTransaccionAsync(Ct);
            var r = await conciliador.ConciliarAsync(
                beca, EstadoDeBecaParaCalendario.Revocada, instanteRevocacion, Ct);
            r.Valor.Should().Be(1);
            await uow.ConfirmarAsync(Ct);
        }

        await using var lectura = _pg.CrearContexto();
        var fila = await lectura.ConciliacionesDePago.AsNoTracking()
            .SingleAsync(c => c.DesembolsoId == desembolsoId.Valor, Ct);
        fila.BecaId.Should().Be(beca.Valor);
        fila.BecarioId.Should().Be(becario.Valor);
        fila.Monto.Should().Be(300m);
        fila.EstadoDeLaBeca.Should().Be("Revocada");
        fila.Pendiente.Should().BeTrue();

        var bitacoraConc = await lectura.Bitacora.AsNoTracking()
            .Where(b => b.BecarioId == becario.Valor && b.Evento == nameof(PagoPosteriorAlCambioDeEstado))
            .ToListAsync(Ct);
        bitacoraConc.Should().ContainSingle();

        var outboxConc = await lectura.Outbox.AsNoTracking()
            .Where(o => o.Id == bitacoraConc[0].Id)
            .ToListAsync(Ct);
        outboxConc.Should().ContainSingle().Which.PayloadJson.Should().Contain(desembolsoId.Valor.ToString());

        // Unicidad en BD: no puede insertarse una segunda conciliación para el mismo desembolso.
        await using var duplicado = _pg.CrearContexto();
        duplicado.ConciliacionesDePago.Add(new ConciliacionDePagoFila
        {
            Id = Guid.NewGuid(), BecaId = beca.Valor, BecarioId = becario.Valor, DesembolsoId = desembolsoId.Valor,
            Monto = 300m, Moneda = "USD", EstadoDeLaBeca = "Revocada", InstanteDelCambio = instanteRevocacion,
            ConfirmadoEn = Ahora, DetectadaEn = Ahora, Pendiente = true
        });
        Func<Task> guardarDuplicado = () => duplicado.SaveChangesAsync(Ct);
        var ex = await guardarDuplicado.Should().ThrowAsync<DbUpdateException>();
        ex.Which.InnerException.Should().BeOfType<PostgresException>()
            .Which.ConstraintName.Should().Be("ux_conciliaciones_desembolso");
    }

    // ── Consulta ObtenerProgramadosAsync (fecha y programa) ──────────────────

    [Fact]
    public async Task ObtenerProgramadosAsync_filtra_por_fecha_y_programa_y_excluye_los_no_Programados()
    {
        var progA = Guid.NewGuid();
        var progB = Guid.NewGuid();
        var fecha1 = new DateOnly(2026, 4, 10);
        var fecha2 = new DateOnly(2026, 5, 10);

        var (_, _, _, _, dA1) = await SembrarCalendarioProgramadoAsync(300m, fecha1, progA);
        var (_, _, _, _, dA2) = await SembrarCalendarioProgramadoAsync(400m, fecha2, progA);
        var (_, _, _, _, dB1) = await SembrarCalendarioProgramadoAsync(500m, fecha1, progB);
        var (_, _, _, _, dPagado) = await SembrarCalendarioProgramadoAsync(300m, fecha1, progA);

        await using (var db = _pg.CrearContexto())
        {
            var pagado = await db.Desembolsos.SingleAsync(d => d.DesembolsoId == dPagado.Valor, Ct);
            pagado.Estado = "Pagado";
            await db.SaveChangesAsync(Ct);
        }

        await using var lectura = _pg.CrearContexto();
        IDesembolsosProgramadosQueries queries = new CalendarioDeDesembolsosQueries(lectura);

        var porAmbos = await queries.ObtenerProgramadosAsync(fecha1, progA, Ct);
        porAmbos.Select(x => x.DesembolsoId).Should().Equal(dA1.Valor);

        var porPrograma = await queries.ObtenerProgramadosAsync(null, progA, Ct);
        porPrograma.Select(x => x.DesembolsoId).Should().Equal(dA1.Valor, dA2.Valor);

        var porFecha = await queries.ObtenerProgramadosAsync(fecha1, null, Ct);
        porFecha.Select(x => x.DesembolsoId).Should().Contain(new[] { dA1.Valor, dB1.Valor })
            .And.NotContain(dPagado.Valor);
    }

    // ── Adaptador de datos de pago del convenio (Área 3) ─────────────────────

    [Fact]
    public async Task Convenio_adapter_resuelve_la_cuenta_enmascarada_y_falla_cerrado_ante_errores()
    {
        var universidadId = UniversidadId.Nuevo();
        var respuestaActual = ManejadorHttpFalso.Json(
            HttpStatusCode.OK,
            new { datosBancarios = new { banco = "Banco Mercantil", cuentaEnmascarada = "**** 7788" } });
        var http = new ManejadorHttpFalso(_ => respuestaActual);
        var adapter = new DatosDePagoDelConvenioAdapter(
            new HttpClient(http) { BaseAddress = new Uri("http://programas.test/") });

        var ok = await adapter.ObtenerAsync(universidadId, Ct);
        ok.EsExito.Should().BeTrue();
        ok.Valor.Should().Be(new DatosDePagoDelConvenio(universidadId, "Banco Mercantil", "**** 7788"));
        http.Rutas.Should().ContainSingle().Which.Should().Be(
            $"/api/programas/universidades/{universidadId.Valor}");

        respuestaActual = ManejadorHttpFalso.Vacia(HttpStatusCode.ServiceUnavailable);
        var caido = await adapter.ObtenerAsync(universidadId, Ct);
        caido.EsFallo.Should().BeTrue();

        respuestaActual = ManejadorHttpFalso.Vacia(HttpStatusCode.NotFound);
        var inexistente = await adapter.ObtenerAsync(universidadId, Ct);
        inexistente.EsFallo.Should().BeTrue();
    }
}
