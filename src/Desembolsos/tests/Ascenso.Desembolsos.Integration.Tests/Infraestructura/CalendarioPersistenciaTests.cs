using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

[Collection(PostgresCollection.Nombre)]
public class CalendarioPersistenciaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 2, 20, 15, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly PostgresFixture _pg;

    public CalendarioPersistenciaTests(PostgresFixture pg) => _pg = pg;

    private (DesembolsosDbContext Db, CalendarioDesembolsosRepository Repo) Crear()
    {
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);
        var db = _pg.CrearContexto();
        return (db, new CalendarioDesembolsosRepository(db, new RegistroDeAgregados(), reloj));
    }

    private static PeriodoAcademico Codigo(string c) => PeriodoAcademico.Crear(c).Valor;

    private static PeriodoDelCalendario Periodo(string codigo = "2026-1") =>
        PeriodoDelCalendario.Crear(Codigo(codigo), new DateOnly(2026, 3, 1), new DateOnly(2026, 6, 30)).Valor;

    private static CondicionesParaProgramar Condiciones(BecaId beca, BecarioId becario) =>
        new(beca, becario, EstadoDeBecaParaCalendario.Activa, false, false, true);

    private static CalendarioDeDesembolsos Programado(BecaId beca, BecarioId becario, string periodo = "2026-1")
    {
        var destinatario = Destinatario.ParaBecario(becario);
        var propuestas = Enumerable.Range(0, 3).Select(i => new DesembolsoPropuesto(
            Dinero.Crear(300m, "USD").Valor, new DateOnly(2026, 3 + i, 1), destinatario)).ToList();
        return CalendarioDeDesembolsos.Programar(
            Condiciones(beca, becario),
            MontoAprobado.Crear(Dinero.Crear(1200m, "USD").Valor, Codigo(periodo)).Valor,
            Periodo(periodo), ModalidadDePago.Mensual, propuestas, Ahora).Valor;
    }

    private async Task Guardar(CalendarioDeDesembolsos calendario)
    {
        var (db, repo) = Crear();
        await using var _ = db;
        await repo.AgregarAsync(calendario, Ct);
        await db.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task El_calendario_se_guarda_y_se_recupera_completo()
    {
        var beca = BecaId.Nuevo();
        var becario = BecarioId.Nuevo();
        var original = Programado(beca, becario);
        await Guardar(original);

        var (db, repo) = Crear();
        await using var _ = db;
        var leido = await repo.ObtenerPorBecaYPeriodoAsync(beca, Codigo("2026-1"), Ct);

        leido.Should().NotBeNull();
        leido!.Id.Should().Be(original.Id);
        leido.BecarioId.Should().Be(becario);
        leido.Modalidad.Should().Be(ModalidadDePago.Mensual);
        leido.MontoAprobadoDelPeriodo.Should().Be(Dinero.Crear(1200m, "USD").Valor);
        leido.Desembolsos.Should().HaveCount(3);
        leido.Desembolsos.Should().OnlyContain(d => d.Estado == EstadoDesembolso.Programado);
        leido.Desembolsos.Select(d => d.Id).Should().BeEquivalentTo(original.Desembolsos.Select(d => d.Id));
        leido.Desembolsos.Select(d => d.FechaProgramada).Should().BeEquivalentTo(
            original.Desembolsos.Select(d => d.FechaProgramada));
        leido.Desembolsos.Should().OnlyContain(d => d.Destinatario == Destinatario.ParaBecario(becario));
        leido.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public async Task Un_destinatario_universidad_se_recupera_como_universidad()
    {
        var beca = BecaId.Nuevo();
        var becario = BecarioId.Nuevo();
        var universidad = UniversidadId.Nuevo();
        var calendario = CalendarioDeDesembolsos.Programar(
            Condiciones(beca, becario),
            MontoAprobado.Crear(Dinero.Crear(1200m, "USD").Valor, Codigo("2026-1")).Valor,
            Periodo(), ModalidadDePago.PagoDirectoALaUniversidad,
            new[] { new DesembolsoPropuesto(Dinero.Crear(1200m, "USD").Valor, new DateOnly(2026, 3, 1),
                Destinatario.ParaUniversidad(universidad)) }, Ahora).Valor;
        await Guardar(calendario);

        var (db, repo) = Crear();
        await using var _ = db;
        var leido = await repo.ObtenerPorBecaYPeriodoAsync(beca, Codigo("2026-1"), Ct);

        leido!.Desembolsos.Single().Destinatario.Should().Be(Destinatario.ParaUniversidad(universidad));
    }

    [Fact]
    public async Task La_busqueda_es_por_periodo_normalizado_2026_I_encuentra_2026_1()
    {
        var beca = BecaId.Nuevo();
        await Guardar(Programado(beca, BecarioId.Nuevo(), "2026-1"));

        var (db, repo) = Crear();
        await using var _ = db;

        (await repo.ExisteAsync(beca, Codigo("2026-I"), Ct)).Should().BeTrue();
        (await repo.ObtenerPorBecaYPeriodoAsync(beca, Codigo("2026-I"), Ct)).Should().NotBeNull();
        (await repo.ExisteAsync(beca, Codigo("2026-2"), Ct)).Should().BeFalse();
        (await repo.ExisteAsync(BecaId.Nuevo(), Codigo("2026-1"), Ct)).Should().BeFalse();
        (await repo.ObtenerParaActualizarAsync(BecaId.Nuevo(), Codigo("2026-1"), Ct)).Should().BeNull();
    }

    [Fact]
    public async Task Actualizar_inserta_solo_el_desembolso_nuevo()
    {
        var beca = BecaId.Nuevo();
        var becario = BecarioId.Nuevo();
        await Guardar(Programado(beca, becario));

        var (db, repo) = Crear();
        await using (db)
        {
            var calendario = (await repo.ObtenerParaActualizarAsync(beca, Codigo("2026-1"), Ct))!;
            calendario.AgregarDesembolso(Condiciones(beca, becario), Periodo(), Dinero.Crear(300m, "USD").Valor,
                new DateOnly(2026, 6, 1), Destinatario.ParaBecario(becario), Ahora).EsExito.Should().BeTrue();
            await repo.ActualizarAsync(calendario, Ct);
            await db.SaveChangesAsync(Ct);
        }

        var (db2, repo2) = Crear();
        await using var _ = db2;
        var leido = await repo2.ObtenerPorBecaYPeriodoAsync(beca, Codigo("2026-1"), Ct);
        leido!.Desembolsos.Should().HaveCount(4);
        leido.Desembolsos.Should().OnlyContain(d => d.Estado == EstadoDesembolso.Programado);
    }

    [Fact]
    public async Task Dos_agregados_simultaneos_no_pueden_superar_el_tope_el_segundo_falla_por_concurrencia()
    {
        var beca = BecaId.Nuevo();
        var becario = BecarioId.Nuevo();
        await Guardar(Programado(beca, becario)); // 900 de 1.200

        var (dbA, repoA) = Crear();
        var (dbB, repoB) = Crear();
        await using var _a = dbA;
        await using var _b = dbB;

        foreach (var (repo, db) in new[] { (repoA, dbA), (repoB, dbB) })
        {
            var calendario = (await repo.ObtenerParaActualizarAsync(beca, Codigo("2026-1"), Ct))!;
            // 900 + 200 = 1.100: válido por separado; los dos juntos serían 1.300.
            calendario.AgregarDesembolso(Condiciones(beca, becario), Periodo(), Dinero.Crear(200m, "USD").Valor,
                new DateOnly(2026, 6, 1), Destinatario.ParaBecario(becario), Ahora).EsExito.Should().BeTrue();
            await repo.ActualizarAsync(calendario, Ct);
        }

        await dbA.SaveChangesAsync(Ct);
        var segundo = () => dbB.SaveChangesAsync(Ct);

        await segundo.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    [Fact]
    public async Task Los_eventos_del_calendario_se_anotan_para_la_unidad_de_trabajo()
    {
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);
        await using var db = _pg.CrearContexto();
        var registro = new RegistroDeAgregados();
        var repo = new CalendarioDesembolsosRepository(db, registro, reloj);

        await repo.AgregarAsync(Programado(BecaId.Nuevo(), BecarioId.Nuevo()), Ct);

        registro.ExtraerEventos().OfType<CalendarioDeDesembolsosProgramado>().Should().ContainSingle();
    }

    // ── Consultas ────────────────────────────────────────────────────────────

    [Fact]
    public async Task TodosVanALaUniversidad_distingue_los_casos()
    {
        var becario = BecarioId.Nuevo();

        var soloUniversidad = BecaId.Nuevo();
        await Guardar(CalendarioDeDesembolsos.Programar(
            Condiciones(soloUniversidad, becario),
            MontoAprobado.Crear(Dinero.Crear(1200m, "USD").Valor, Codigo("2026-1")).Valor,
            Periodo(), ModalidadDePago.PagoDirectoALaUniversidad,
            new[] { new DesembolsoPropuesto(Dinero.Crear(1200m, "USD").Valor, new DateOnly(2026, 3, 1),
                Destinatario.ParaUniversidad(UniversidadId.Nuevo())) }, Ahora).Valor);

        var alBecario = BecaId.Nuevo();
        await Guardar(Programado(alBecario, becario));

        await using var db = _pg.CrearContexto();
        var queries = new CalendarioDeDesembolsosQueries(db);

        (await queries.TodosVanALaUniversidadAsync(soloUniversidad, Ct)).Should().BeTrue();
        (await queries.TodosVanALaUniversidadAsync(alBecario, Ct)).Should().BeFalse();
        (await queries.TodosVanALaUniversidadAsync(BecaId.Nuevo(), Ct)).Should().BeFalse(); // sin calendario
    }

    [Fact]
    public async Task TodosVanALaUniversidad_ignora_los_desembolsos_cancelados()
    {
        var beca = BecaId.Nuevo();
        var calendarioId = Guid.NewGuid();
        await using (var db = _pg.CrearContexto())
        {
            db.Calendarios.Add(new CalendarioFila
            {
                CalendarioId = calendarioId, BecaId = beca.Valor, BecarioId = Guid.NewGuid(), Periodo = "2026-1",
                PeriodoAnio = 2026, PeriodoNumero = 1, Modalidad = "Mensual", MontoAprobado = 1200m,
                Moneda = "USD", CreadoEn = Ahora, ActualizadoEn = Ahora
            });
            db.Desembolsos.AddRange(
                new DesembolsoFila
                {
                    DesembolsoId = Guid.NewGuid(), CalendarioId = calendarioId, Monto = 600m,
                    FechaProgramada = new DateOnly(2026, 3, 1), DestinatarioTipo = "UniversidadAliada",
                    DestinatarioId = Guid.NewGuid(), Estado = "Programado"
                },
                new DesembolsoFila
                {
                    DesembolsoId = Guid.NewGuid(), CalendarioId = calendarioId, Monto = 600m,
                    FechaProgramada = new DateOnly(2026, 4, 1), DestinatarioTipo = "Becario",
                    DestinatarioId = Guid.NewGuid(), Estado = "Cancelado"
                });
            await db.SaveChangesAsync(Ct);
        }

        await using var lectura = _pg.CrearContexto();

        (await new CalendarioDeDesembolsosQueries(lectura).TodosVanALaUniversidadAsync(beca, Ct)).Should().BeTrue();
    }

    [Fact]
    public async Task Bandeja_solo_muestra_becas_Activas_o_Renovadas_sin_calendario_del_periodo()
    {
        // Año exclusivo de esta prueba para no mezclarse con otras en la misma base.
        var becarioConDatos = Guid.NewGuid();
        BecaParaPagosFila Beca(string estado, string periodo, int numero, Guid? becario = null) => new()
        {
            BecaId = Guid.NewGuid(), BecarioId = becario ?? Guid.NewGuid(), ProgramaId = Guid.NewGuid(),
            Estado = estado, MontoAprobadoDelPeriodo = 1200m, Moneda = "USD", Periodo = periodo,
            PeriodoAnio = 2041, PeriodoNumero = numero, VersionDeEstado = 1, ActualizadaEn = Ahora
        };

        var activa = Beca("Activa", "2041-1", 1, becarioConDatos);
        var renovadaEnRomano = Beca("Renovada", "2041-I", 1);
        var conCalendario = Beca("Activa", "2041-1", 1);
        var suspendida = Beca("Suspendida", "2041-1", 1);
        var otroPeriodo = Beca("Activa", "2041-2", 2);

        await using (var db = _pg.CrearContexto())
        {
            db.BecasParaPagos.AddRange(activa, renovadaEnRomano, conCalendario, suspendida, otroPeriodo);
            db.Calendarios.Add(new CalendarioFila
            {
                CalendarioId = Guid.NewGuid(), BecaId = conCalendario.BecaId, BecarioId = conCalendario.BecarioId,
                Periodo = "2041-I", PeriodoAnio = 2041, PeriodoNumero = 1, Modalidad = "Mensual",
                MontoAprobado = 1200m, Moneda = "USD", CreadoEn = Ahora, ActualizadoEn = Ahora
            });
            db.DatosDePago.Add(new DatosDePagoFila
            {
                BecarioId = becarioConDatos, Banco = "Banco Uno", TipoDeCuenta = "Ahorro", NumeroCifrado = "x",
                UltimosCuatro = "1234", TitularNombre = "Ana", TitularIdentificacion = "V-1",
                RegistradoEn = Ahora, ActualizadoEn = Ahora
            });
            await db.SaveChangesAsync(Ct);
        }

        await using var lectura = _pg.CrearContexto();
        var bandeja = await new CalendarioDeDesembolsosQueries(lectura)
            .ObtenerBecasPorProgramarAsync(Codigo("2041-1"), Ct);

        bandeja.Select(b => b.BecaId).Should().BeEquivalentTo(new[] { activa.BecaId, renovadaEnRomano.BecaId });
        bandeja.Single(b => b.BecaId == activa.BecaId).TieneDatosDePago.Should().BeTrue();
        bandeja.Single(b => b.BecaId == renovadaEnRomano.BecaId).TieneDatosDePago.Should().BeFalse();
        bandeja.Should().OnlyContain(b => b.MontoAprobadoDelPeriodo == 1200m && b.Moneda == "USD");
    }

    // ── Réplica de becas ─────────────────────────────────────────────────────

    [Fact]
    public async Task La_replica_de_becas_se_guarda_se_lee_y_se_actualiza()
    {
        var beca = new BecaParaPagos(
            BecaId.Nuevo(), BecarioId.Nuevo(), Guid.NewGuid(), UniversidadId.Nuevo(), EstadoDeLaBeca.Otorgada,
            Dinero.Crear(1200m, "USD").Valor, Codigo("2026-I"), true, false, 1, Ahora);

        await using (var db = _pg.CrearContexto())
        {
            await new BecasParaPagosRepository(db).AgregarAsync(beca, Ct);
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = _pg.CrearContexto())
        {
            var leida = await new BecasParaPagosRepository(db).ObtenerAsync(beca.BecaId, Ct);
            leida.Should().NotBeNull();
            leida!.Estado.Should().Be(EstadoDeLaBeca.Otorgada);
            leida.Periodo.Codigo.Should().Be("2026-I"); // conserva el texto original
            leida.UniversidadId.Should().Be(beca.UniversidadId);
            leida.CompromisoExigido.Should().BeTrue();
            leida.MontoAprobadoDelPeriodo.Should().Be(beca.MontoAprobadoDelPeriodo);

            await new BecasParaPagosRepository(db).ActualizarAsync(
                leida with { Estado = EstadoDeLaBeca.Activa, CompromisoAprobado = true, VersionDeEstado = 2 }, Ct);
            await db.SaveChangesAsync(Ct);
        }

        await using var final = _pg.CrearContexto();
        var actualizada = await new BecasParaPagosRepository(final).ObtenerAsync(beca.BecaId, Ct);
        actualizada!.Estado.Should().Be(EstadoDeLaBeca.Activa);
        actualizada.CompromisoAprobado.Should().BeTrue();
        actualizada.VersionDeEstado.Should().Be(2);
    }

    [Fact]
    public async Task Actualizar_una_beca_inexistente_en_la_replica_lanza()
    {
        await using var db = _pg.CrearContexto();
        var beca = new BecaParaPagos(
            BecaId.Nuevo(), BecarioId.Nuevo(), Guid.NewGuid(), null, EstadoDeLaBeca.Activa,
            Dinero.Crear(1m, "USD").Valor, Codigo("2026-1"), false, false, 1, Ahora);

        var accion = () => new BecasParaPagosRepository(db).ActualizarAsync(beca, Ct);

        await accion.Should().ThrowAsync<InvalidOperationException>();
    }
}
