using System.Text.Json;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Infrastructure.Tiempo;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

[Collection(PostgresCollection.Nombre)]
public sealed class MisDesembolsosQueriesTests
{
    private const string CuentaSecreta = "01020000001234567891";
    private const string CuentaEnmascarada = "•••• 7891";
    private static readonly DateTimeOffset Ahora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly PostgresFixture _pg;

    public MisDesembolsosQueriesTests(PostgresFixture pg) => _pg = pg;

    [Fact]
    public void El_lado_de_lectura_no_tiene_acceso_al_protector_de_datos()
    {
        var parametros = typeof(MisDesembolsosQueries).GetConstructors().Single()
            .GetParameters().Select(p => p.ParameterType);

        parametros.Should().NotContain(typeof(IProtectorDeDatos));
    }

    [Fact]
    public async Task CA_49_1_Calcula_totales_destinatarios_referencias_y_nunca_expone_cuentas()
    {
        var becarioId = BecarioId.Nuevo();
        var becaId = Guid.NewGuid();
        var calId = Guid.NewGuid();
        var universidadId = Guid.NewGuid();

        await using (var db = _pg.CrearContexto())
        {
            db.BecasParaPagos.Add(new BecaParaPagosFila
            {
                BecaId = becaId,
                BecarioId = becarioId.Valor,
                ProgramaId = Guid.NewGuid(),
                UniversidadId = universidadId,
                Estado = EstadoDeLaBeca.Activa.ToString(),
                MontoAprobadoDelPeriodo = 1200m,
                Moneda = "USD",
                Periodo = "2026-1",
                PeriodoAnio = 2026,
                PeriodoNumero = 1,
                CompromisoExigido = true,
                CompromisoAprobado = true,
                VersionDeEstado = 2,
                ActualizadaEn = Ahora
            });
            db.Calendarios.Add(new CalendarioFila
            {
                CalendarioId = calId,
                BecaId = becaId,
                BecarioId = becarioId.Valor,
                Periodo = "2026-1",
                PeriodoAnio = 2026,
                PeriodoNumero = 1,
                Modalidad = ModalidadDePago.Mensual.ToString(),
                MontoAprobado = 1200m,
                Moneda = "USD",
                CreadoEn = Ahora,
                ActualizadoEn = Ahora
            });
            db.Desembolsos.AddRange(
                new DesembolsoFila
                {
                    DesembolsoId = Guid.NewGuid(),
                    CalendarioId = calId,
                    Monto = 300m,
                    FechaProgramada = new DateOnly(2026, 2, 15),
                    DestinatarioTipo = TipoDeDestinatario.Becario.ToString(),
                    DestinatarioId = becarioId.Valor,
                    Estado = EstadoDesembolso.Pagado.ToString(),
                    PagoFecha = new DateOnly(2026, 2, 16),
                    PagoMonto = 300m,
                    PagoMoneda = "USD",
                    PagoReferencia = "REF-2026-01",
                    PagoCuentaDestinoEnmascarada = CuentaEnmascarada
                },
                new DesembolsoFila
                {
                    DesembolsoId = Guid.NewGuid(),
                    CalendarioId = calId,
                    Monto = 300m,
                    FechaProgramada = new DateOnly(2026, 3, 15),
                    DestinatarioTipo = TipoDeDestinatario.Becario.ToString(),
                    DestinatarioId = becarioId.Valor,
                    Estado = EstadoDesembolso.Programado.ToString()
                },
                new DesembolsoFila
                {
                    DesembolsoId = Guid.NewGuid(),
                    CalendarioId = calId,
                    Monto = 300m,
                    FechaProgramada = new DateOnly(2026, 4, 15),
                    DestinatarioTipo = TipoDeDestinatario.UniversidadAliada.ToString(),
                    DestinatarioId = universidadId,
                    Estado = EstadoDesembolso.Programado.ToString()
                },
                new DesembolsoFila
                {
                    DesembolsoId = Guid.NewGuid(),
                    CalendarioId = calId,
                    Monto = 300m,
                    FechaProgramada = new DateOnly(2026, 5, 15),
                    DestinatarioTipo = TipoDeDestinatario.Becario.ToString(),
                    DestinatarioId = becarioId.Valor,
                    Estado = EstadoDesembolso.Programado.ToString()
                });
            await db.SaveChangesAsync();
        }

        await using var lectura = _pg.CrearContexto();
        var dto = await new MisDesembolsosQueries(lectura)
            .ObtenerMisDesembolsosAsync(becarioId, null, CancellationToken.None);

        dto.Should().NotBeNull();
        dto!.Periodo.Should().Be("2026-1");
        dto.MontoAprobado.Should().Be(1200m);
        dto.TotalPagado.Should().Be(300m);
        dto.Pendiente.Should().Be(900m);
        dto.TieneCalendario.Should().BeTrue();
        dto.Desembolsos.Should().HaveCount(4);
        dto.Desembolsos[0].Destinatario.Should().Be("yo");
        dto.Desembolsos[0].FechaDePago.Should().Be(new DateOnly(2026, 2, 16));
        dto.Desembolsos[0].ReferenciaDePago.Should().Be("REF-2026-01");
        dto.Desembolsos[2].Destinatario.Should().Be("mi universidad");

        var json = JsonSerializer.Serialize(dto);
        json.Should().NotContain(CuentaSecreta);
        json.Should().NotContain(CuentaEnmascarada);
        json.Should().NotContain("7891");
    }

    [Fact]
    public async Task CA_49_2_Descuenta_devolucion_parcial_y_solo_resalta_no_reprogramados()
    {
        var becarioId = BecarioId.Nuevo();
        var becaId = Guid.NewGuid();
        var calId = Guid.NewGuid();
        var devueltoSinReprogramar = Guid.NewGuid();
        var fallidoYaReprogramado = Guid.NewGuid();

        await using (var db = _pg.CrearContexto())
        {
            db.BecasParaPagos.Add(new BecaParaPagosFila
            {
                BecaId = becaId,
                BecarioId = becarioId.Valor,
                ProgramaId = Guid.NewGuid(),
                Estado = EstadoDeLaBeca.Activa.ToString(),
                MontoAprobadoDelPeriodo = 1000m,
                Moneda = "USD",
                Periodo = "2026-1",
                PeriodoAnio = 2026,
                PeriodoNumero = 1,
                VersionDeEstado = 2,
                ActualizadaEn = Ahora
            });
            db.Calendarios.Add(new CalendarioFila
            {
                CalendarioId = calId,
                BecaId = becaId,
                BecarioId = becarioId.Valor,
                Periodo = "2026-1",
                PeriodoAnio = 2026,
                PeriodoNumero = 1,
                Modalidad = ModalidadDePago.Mensual.ToString(),
                MontoAprobado = 1000m,
                Moneda = "USD",
                CreadoEn = Ahora,
                ActualizadoEn = Ahora
            });
            db.Desembolsos.AddRange(
                new DesembolsoFila
                {
                    DesembolsoId = devueltoSinReprogramar,
                    CalendarioId = calId,
                    Monto = 400m,
                    FechaProgramada = new DateOnly(2026, 2, 10),
                    DestinatarioTipo = TipoDeDestinatario.Becario.ToString(),
                    DestinatarioId = becarioId.Valor,
                    Estado = EstadoDesembolso.Devuelto.ToString(),
                    PagoMonto = 400m,
                    DevolucionMonto = 150m,
                    DevolucionMotivo = "Cuenta inexistente"
                },
                new DesembolsoFila
                {
                    DesembolsoId = fallidoYaReprogramado,
                    CalendarioId = calId,
                    Monto = 300m,
                    FechaProgramada = new DateOnly(2026, 3, 10),
                    DestinatarioTipo = TipoDeDestinatario.Becario.ToString(),
                    DestinatarioId = becarioId.Valor,
                    Estado = EstadoDesembolso.Fallido.ToString(),
                    FallaMotivo = "Error temporal del banco"
                },
                new DesembolsoFila
                {
                    DesembolsoId = Guid.NewGuid(),
                    CalendarioId = calId,
                    Monto = 300m,
                    FechaProgramada = new DateOnly(2026, 3, 20),
                    DestinatarioTipo = TipoDeDestinatario.Becario.ToString(),
                    DestinatarioId = becarioId.Valor,
                    Estado = EstadoDesembolso.Programado.ToString(),
                    DesembolsoOrigenId = fallidoYaReprogramado
                });
            await db.SaveChangesAsync();
        }

        await using var lectura = _pg.CrearContexto();
        var dto = await new MisDesembolsosQueries(lectura)
            .ObtenerMisDesembolsosAsync(becarioId, null, CancellationToken.None);

        dto.Should().NotBeNull();
        dto!.TotalPagado.Should().Be(250m); // 400 - 150 devolución parcial
        dto.Pendiente.Should().Be(300m);

        var devuelto = dto.Desembolsos.Single(d => d.DesembolsoId == devueltoSinReprogramar);
        devuelto.RequiereAtencion.Should().BeTrue();
        devuelto.Motivo.Should().Be("Cuenta inexistente");
        devuelto.AccionEsperada.Should().Contain("datos de pago");

        var fallido = dto.Desembolsos.Single(d => d.DesembolsoId == fallidoYaReprogramado);
        fallido.RequiereAtencion.Should().BeFalse();
        fallido.Motivo.Should().Be("Error temporal del banco");
        fallido.AccionEsperada.Should().BeNull();
    }

    [Fact]
    public async Task Periodo_anterior_resuelve_beca_por_becaId_y_deduplica_periodos_equivalentes()
    {
        var becarioId = BecarioId.Nuevo();
        var becaId = Guid.NewGuid();
        var calAnterior = Guid.NewGuid();
        var calActual = Guid.NewGuid();

        await using (var db = _pg.CrearContexto())
        {
            db.BecasParaPagos.Add(new BecaParaPagosFila
            {
                BecaId = becaId,
                BecarioId = becarioId.Valor,
                ProgramaId = Guid.NewGuid(),
                Estado = EstadoDeLaBeca.Suspendida.ToString(),
                MontoAprobadoDelPeriodo = 1200m,
                Moneda = "USD",
                Periodo = "2026-I",
                PeriodoAnio = 2026,
                PeriodoNumero = 1,
                VersionDeEstado = 4,
                ActualizadaEn = Ahora,
                Suspension = JsonSerializer.Serialize(new SuspensionParaPagos(
                    Guid.NewGuid(), "Academica", "Promedio insuficiente", "Entregar constancia",
                    new DateOnly(2026, 7, 1), false))
            });
            db.Calendarios.AddRange(
                new CalendarioFila
                {
                    CalendarioId = calAnterior,
                    BecaId = becaId,
                    BecarioId = becarioId.Valor,
                    Periodo = "2025-2",
                    PeriodoAnio = 2025,
                    PeriodoNumero = 2,
                    Modalidad = ModalidadDePago.Mensual.ToString(),
                    MontoAprobado = 800m,
                    Moneda = "USD",
                    CreadoEn = Ahora.AddMonths(-6),
                    ActualizadoEn = Ahora.AddMonths(-6)
                },
                new CalendarioFila
                {
                    CalendarioId = calActual,
                    BecaId = becaId,
                    BecarioId = becarioId.Valor,
                    Periodo = "2026-1",
                    PeriodoAnio = 2026,
                    PeriodoNumero = 1,
                    Modalidad = ModalidadDePago.Mensual.ToString(),
                    MontoAprobado = 1200m,
                    Moneda = "USD",
                    CreadoEn = Ahora,
                    ActualizadoEn = Ahora
                });
            db.Desembolsos.Add(new DesembolsoFila
            {
                DesembolsoId = Guid.NewGuid(),
                CalendarioId = calAnterior,
                Monto = 800m,
                FechaProgramada = new DateOnly(2025, 10, 15),
                DestinatarioTipo = TipoDeDestinatario.Becario.ToString(),
                DestinatarioId = becarioId.Valor,
                Estado = EstadoDesembolso.Pagado.ToString(),
                PagoFecha = new DateOnly(2025, 10, 15),
                PagoMonto = 800m,
                PagoReferencia = "REF-2025"
            });
            await db.SaveChangesAsync();
        }

        await using var lectura = _pg.CrearContexto();
        var dto = await new MisDesembolsosQueries(lectura)
            .ObtenerMisDesembolsosAsync(becarioId, PeriodoAcademico.Crear("2025-2").Valor, CancellationToken.None);

        dto.Should().NotBeNull();
        dto!.Periodo.Should().Be("2025-2");
        dto.MontoAprobado.Should().Be(800m);
        dto.TotalPagado.Should().Be(800m);
        dto.EstadoDeLaBeca.Should().Be("Suspendida");
        dto.Suspension.Should().NotBeNull();
        dto.Suspension!.Motivo.Should().Be("Promedio insuficiente");
        dto.PeriodosDisponibles.Should().Equal("2026-1", "2025-2");
    }

    [Fact]
    public async Task FA_1_Sin_calendario_devuelve_pendiente_cero_y_acciones_pendientes()
    {
        var becarioId = BecarioId.Nuevo();

        await using (var db = _pg.CrearContexto())
        {
            db.BecasParaPagos.Add(new BecaParaPagosFila
            {
                BecaId = Guid.NewGuid(),
                BecarioId = becarioId.Valor,
                ProgramaId = Guid.NewGuid(),
                Estado = EstadoDeLaBeca.Otorgada.ToString(),
                MontoAprobadoDelPeriodo = 1500m,
                Moneda = "USD",
                Periodo = "2026-1",
                PeriodoAnio = 2026,
                PeriodoNumero = 1,
                CompromisoExigido = true,
                CompromisoAprobado = false,
                VersionDeEstado = 1,
                ActualizadaEn = Ahora
            });
            await db.SaveChangesAsync();
        }

        await using var lectura = _pg.CrearContexto();
        var dto = await new MisDesembolsosQueries(lectura)
            .ObtenerMisDesembolsosAsync(becarioId, null, CancellationToken.None);

        dto.Should().NotBeNull();
        dto!.TieneCalendario.Should().BeFalse();
        dto.MontoAprobado.Should().Be(1500m);
        dto.TotalPagado.Should().Be(0m);
        dto.Pendiente.Should().Be(0m);
        dto.Desembolsos.Should().BeEmpty();
        dto.AccionesPendientes.Select(a => a.Codigo)
            .Should().Equal("RegistrarDatosDePago", "EsperarCompromisoAprobado");
    }

    [Fact]
    public async Task CA_49_4_Aisla_completamente_los_datos_entre_becarios()
    {
        var becarioA = BecarioId.Nuevo();
        var becarioB = BecarioId.Nuevo();

        await using (var db = _pg.CrearContexto())
        {
            db.BecasParaPagos.Add(new BecaParaPagosFila
            {
                BecaId = Guid.NewGuid(),
                BecarioId = becarioA.Valor,
                ProgramaId = Guid.NewGuid(),
                Estado = EstadoDeLaBeca.Activa.ToString(),
                MontoAprobadoDelPeriodo = 900m,
                Moneda = "USD",
                Periodo = "2026-1",
                PeriodoAnio = 2026,
                PeriodoNumero = 1,
                VersionDeEstado = 1,
                ActualizadaEn = Ahora
            });
            await db.SaveChangesAsync();
        }

        await using var lectura = _pg.CrearContexto();
        var resultadoB = await new MisDesembolsosQueries(lectura)
            .ObtenerMisDesembolsosAsync(becarioB, null, CancellationToken.None);

        resultadoB.Should().BeNull();
    }

    [Fact]
    public async Task FechaDeRevisionModificada_se_refleja_en_la_consulta_de_mis_desembolsos()
    {
        var becarioId = BecarioId.Nuevo();
        var becaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var suspensionId = Guid.NewGuid();
        var nuevaFecha = new DateOnly(2026, 9, 15);

        await using (var db = _pg.CrearContexto())
        {
            db.BecasParaPagos.Add(new BecaParaPagosFila
            {
                BecaId = becaId,
                BecarioId = becarioId.Valor,
                ProgramaId = programaId,
                Estado = EstadoDeLaBeca.Suspendida.ToString(),
                MontoAprobadoDelPeriodo = 1000m,
                Moneda = "USD",
                Periodo = "2026-1",
                PeriodoAnio = 2026,
                PeriodoNumero = 1,
                VersionDeEstado = 3,
                ActualizadaEn = Ahora,
                Suspension = JsonSerializer.Serialize(new SuspensionParaPagos(
                    suspensionId, "Academica", "Promedio insuficiente", "Entregar constancia",
                    null, true))
            });
            await db.SaveChangesAsync();
        }

        await using (var db = _pg.CrearContexto())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            var handler = new ProcesarRevisionDeSuspensionHandler(
                new RevisionesDeSuspensionRepository(db, new RegistroDeAgregados()),
                new EventosProcesadosRepository(db, new RelojDelSistema()),
                new BecasParaPagosRepository(db));
            var res = await handler.Handle(
                new AplicarFechaDeRevisionModificada(Guid.NewGuid(), becaId, suspensionId, programaId, nuevaFecha, 4),
                CancellationToken.None);
            res.EsExito.Should().BeTrue();
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }

        await using var lectura = _pg.CrearContexto();
        var dto = await new MisDesembolsosQueries(lectura)
            .ObtenerMisDesembolsosAsync(becarioId, null, CancellationToken.None);

        dto.Should().NotBeNull();
        dto!.Suspension.Should().NotBeNull();
        dto.Suspension!.FechaDeRevision.Should().Be(nuevaFecha);
        dto.Suspension.RevisionIndefinida.Should().BeFalse();
    }
}
