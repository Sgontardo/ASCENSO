using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Declarar;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Registrar;
using Ascenso.Evaluacion.Application.Rankings;
using Ascenso.Evaluacion.Application.Rankings.Consolidar;
using Ascenso.Evaluacion.Application.Rankings.Discrepancias;
using Ascenso.Evaluacion.Application.Rankings.Vencimiento;
using Ascenso.Evaluacion.Application.Revision.Cerrar;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Contexto;
using Ascenso.Evaluacion.Infrastructure.Mensajeria;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Evaluacion.Integration.Tests.Persistencia;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// HU-22 contra PostgreSQL real: migración aditiva, restricción de forma, índice de vencimiento, ida y vuelta de la
/// adicional, bitácora/outbox de los tres eventos, rollback y vencimiento idempotente (6.1, RD-91 a RD-95).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class DiscrepanciaPersistenciaTests
{
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);
    private readonly BaseDeDatosFixture _bd;
    private readonly RelojAjustable _reloj = new(DateTimeOffset.UtcNow);

    public DiscrepanciaPersistenciaTests(BaseDeDatosFixture bd) => _bd = bd;

    // ── Migración y restricciones ──

    [Fact]
    public async Task Migracion_AgregaLasColumnasAditivasYLasFilasAnterioresQuedanOrdinarias()
    {
        await using var servicios = Servicios();
        await using var alcance = servicios.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();

        var columnas = await Columnas(db);

        columnas.Should().ContainKey("es_adicional");
        columnas["es_adicional"].IsNullable.Should().Be("NO");
        columnas["es_adicional"].Default.Should().Be("false");
        columnas["fecha_limite_adicional"].IsNullable.Should().Be("YES");
        columnas["vencimiento_notificado_en"].IsNullable.Should().Be("YES");
    }

    [Fact]
    public async Task Indice_DeVencimiento_ExisteSobreLaFechaDeLaAdicionalPendiente()
    {
        await using var servicios = Servicios();
        await using var alcance = servicios.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();

        var indices = await db.Database.SqlQueryRaw<string>(
            "SELECT indexname AS \"Value\" FROM pg_indexes WHERE schemaname = 'evaluacion' AND tablename = 'evaluacion'")
            .ToListAsync();

        indices.Should().Contain(i => i.Contains("adicional"));
    }

    [Fact]
    public async Task RestriccionDeForma_OrdinariaSinFechaYAdicionalConFecha()
    {
        var (sp, programa, ciclo) = await PrepararBase();
        await using var _ = sp;

        var ordinaria = await AgregarEvaluacion(sp, programa, ciclo, EstadoEvaluacion.Asignada);
        var adicional = await AgregarAdicional(sp, programa, ciclo, EstadoEvaluacion.Asignada);

        await using (var alcance = sp.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            var aOrdinariaConFecha = () => db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE evaluacion.evaluacion SET fecha_limite_adicional = now() + interval '1 day' WHERE id = {ordinaria}
                """);
            (await aOrdinariaConFecha.Should().ThrowAsync<Npgsql.PostgresException>())
                .Which.MessageText.Should().Contain("ck_evaluacion_forma_adicional");
        }

        await using (var alcance = sp.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            var aAdicionalSinFecha = () => db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE evaluacion.evaluacion SET fecha_limite_adicional = NULL WHERE id = {adicional}
                """);
            (await aAdicionalSinFecha.Should().ThrowAsync<Npgsql.PostgresException>())
                .Which.MessageText.Should().Contain("ck_evaluacion_forma_adicional");
        }
    }

    [Fact]
    public async Task IdaYVuelta_DeUnaAdicionalConSuFechaYSuMarcaDeVencimiento()
    {
        var (sp, programa, ciclo) = await PrepararBase();
        await using var _ = sp;

        var id = await AgregarAdicional(sp, programa, ciclo, EstadoEvaluacion.Asignada);

        await using var alcance = sp.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var recargada = await db.Evaluaciones.AsNoTracking().SingleAsync(e => e.Id == new EvaluacionId(id));

        recargada.EsAdicional.Should().BeTrue();
        recargada.FechaLimiteAdicional.Should().NotBeNull();
        recargada.VencimientoNotificadoEn.Should().BeNull();
        recargada.Estado.Should().Be(EstadoEvaluacion.Asignada);
    }

    [Fact]
    public async Task UnicoPostulacionEvaluador_ImpideUnaSegundaAdicionalDelMismoEvaluador()
    {
        var (sp, programa, ciclo) = await PrepararBase();
        await using var _ = sp;

        var postulacion = _bd.Postulaciones.Registrar(ciclo, programa, nombre: "María Única");
        var evaluador = UsuarioId.Nuevo();

        await using var alcance = sp.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
            .EstablecerUsuario(UsuarioId.Nuevo(), "Coordinador", [programa], tiene2FA: true);
        var repo = alcance.ServiceProvider.GetRequiredService<IEvaluacionRepository>();
        var ahora = _reloj.Ahora;
        repo.Agregar(Evaluacion.AsignarAdicional(
            ciclo, programa, postulacion.PostulacionId, postulacion.PostulanteId, evaluador,
            FechaLimite.Crear(ahora.AddDays(3), ahora).Valor, ahora));
        await Confirmar(alcance.ServiceProvider);
        alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>().ChangeTracker.Clear();

        repo.Agregar(Evaluacion.AsignarAdicional(
            ciclo, programa, postulacion.PostulacionId, postulacion.PostulanteId, evaluador,
            FechaLimite.Crear(ahora.AddDays(5), ahora).Valor, ahora));
        var duplicar = () => Confirmar(alcance.ServiceProvider);

        await duplicar.Should().ThrowAsync<ConflictoDeConcurrenciaException>();
    }

    // ── Bitácora y outbox de los tres eventos ──

    [Fact]
    public async Task PedirConfirmarYVencer_DejanLosTresEventosEnBitacoraYOutbox()
    {
        var (sp, programa, ciclo, coord, postulacion) = await PrepararCasoEnDiscrepancia();
        await using var _ = sp;

        var pedida = await Pedir(sp, programa, ciclo, postulacion, _reloj.Ahora.AddDays(2));
        pedida.EsExito.Should().BeTrue();

        // El vencimiento no aplica aún; se fuerza el reloj más allá de la fecha propia y se ejecuta el proceso.
        _reloj.Ahora = _reloj.Ahora.AddDays(3);
        await using (var vencimiento = sp.CreateAsyncScope())
        {
            vencimiento.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().EstablecerSistema();
            (await vencimiento.ServiceProvider.GetRequiredService<ISender>().Send(new AlertarEvaluacionesAdicionalesVencidas()))
                .Valor.Should().BeGreaterThanOrEqualTo(1);
        }

        var confirmada = await Confirmar(sp, programa, ciclo, postulacion, "Acta del comité");
        confirmada.EsExito.Should().BeTrue();

        var eventos = await EventosDe(sp, programa);
        eventos.Select(e => e.Evento).Should().Contain(nameof(EvaluacionAdicionalSolicitada))
            .And.Contain(nameof(EvaluacionAdicionalVencida))
            .And.Contain(nameof(DiscrepanciaResuelta));

        var outbox = await OutboxDe(sp, eventos.Select(e => e.EventoId));
        outbox.Select(o => o.Tipo).Should().Contain(nameof(EvaluacionAdicionalSolicitada))
            .And.Contain(nameof(EvaluacionAdicionalVencida))
            .And.Contain(nameof(DiscrepanciaResuelta));
    }

    [Fact]
    public async Task SiFallaLaBitacora_NoSeConfirmaLaSolicitudDeLaAdicional()
    {
        var (sp, programa, ciclo, _, postulacion) = await PrepararCasoEnDiscrepancia();
        await using var _ = sp;
        var candidato = await AgregarCandidato(sp, programa);

        await using (var alcance = sp.CreateAsyncScope())
        {
            alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
                .EstablecerUsuario(UsuarioId.Nuevo(), rol: null!, [programa], tiene2FA: true);
            var accion = () => alcance.ServiceProvider.GetRequiredService<ISender>()
                .Send(new PedirEvaluacionAdicional(
                    programa.Valor, ciclo.Valor, postulacion.PostulacionId.Valor, candidato.UsuarioId.Valor,
                    _reloj.Ahora.AddDays(2)));

            await accion.Should().ThrowAsync<DbUpdateException>();
        }

        await using var consulta = sp.CreateAsyncScope();
        var db = consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        (await db.Evaluaciones.AsNoTracking().AnyAsync(e =>
            e.EsAdicional && e.EvaluadorId == candidato.UsuarioId)).Should().BeFalse();
        (await EventosDe(sp, programa)).Select(e => e.Evento)
            .Should().NotContain(nameof(EvaluacionAdicionalSolicitada));
    }

    [Fact]
    public async Task Vencimiento_EsIdempotenteYConservaEstadoYRanking()
    {
        var (sp, programa, ciclo, _, postulacion) = await PrepararCasoEnDiscrepancia();
        await using var _ = sp;
        (await Pedir(sp, programa, ciclo, postulacion, _reloj.Ahora.AddDays(1))).EsExito.Should().BeTrue();

        var rankingAntes = await RankingDtoDe(sp, programa, ciclo);
        _reloj.Ahora = _reloj.Ahora.AddDays(2);

        for (var i = 0; i < 2; i++)
        {
            await using var alcance = sp.CreateAsyncScope();
            alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().EstablecerSistema();
            var alertas = (await alcance.ServiceProvider.GetRequiredService<ISender>()
                .Send(new AlertarEvaluacionesAdicionalesVencidas())).Valor;
            if (i == 0)
                alertas.Should().BeGreaterThanOrEqualTo(1);
            else
                alertas.Should().Be(0, "solo la primera ejecución avisa");
        }

        await using var consulta = sp.CreateAsyncScope();
        var db = consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var adicional = await db.Evaluaciones.AsNoTracking().SingleAsync(e =>
            e.EsAdicional && e.PostulacionId == postulacion.PostulacionId);
        adicional.Estado.Should().Be(EstadoEvaluacion.Asignada, "no existe un estado Vencida");
        adicional.VencimientoNotificadoEn.Should().NotBeNull();
        (await EventosDe(sp, programa)).Count(e => e.Evento == nameof(EvaluacionAdicionalVencida)).Should().Be(1);

        var rankingDespues = await RankingDtoDe(sp, programa, ciclo);
        rankingDespues.Estado.Should().Be(rankingAntes.Estado);
        rankingDespues.Posiciones.Should().Contain(p => p.EnDiscrepancia, "la marca se conserva");
        rankingDespues.PuedeEmitirse.Should().BeFalse();

        var nueva = await Pedir(sp, programa, ciclo, postulacion, _reloj.Ahora.AddDays(2));
        nueva.EsExito.Should().BeTrue("una adicional vencida habilita pedir otra");
    }

    // ── Montaje ──

    private ServiceProvider Servicios(Action<IServiceCollection>? ajustes = null) => _bd.CrearServicios(s =>
    {
        s.RemoveAll<ICatalogoDeCiclos>();
        s.AddSingleton(_bd.Catalogo);
        s.RemoveAll<IReloj>();
        s.AddSingleton<IReloj>(_reloj);
        ajustes?.Invoke(s);
    });

    private async Task<(ServiceProvider Sp, ProgramaId Programa, CicloId Ciclo)> PrepararBase()
    {
        var programa = ProgramaId.Nuevo();
        var ciclo = _bd.Ciclo(programa, Apertura);
        var sp = Servicios();

        await using (var alcance = sp.ComoCoordinador(programa))
        {
            var ahora = _reloj.Ahora;
            var c = CicloDeEvaluacion.Abrir(ciclo, programa, Apertura);
            c.GuardarRubrica(new DefinicionDeRubrica(
                [new DefinicionDeCriterio("Mérito", "Desc", 100m, 0m, 10m)], 20m, null), ahora);
            c.RegistrarAsignacion(FechaLimite.Crear(ahora.AddDays(15), ahora).Valor, ahora);
            alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().Agregar(c);
            await Confirmar(alcance.ServiceProvider);
        }

        return (sp, programa, ciclo);
    }

    private async Task<Guid> AgregarAdicional(
        ServiceProvider sp, ProgramaId programa, CicloId ciclo, EstadoEvaluacion estado)
    {
        var postulacion = _bd.Postulaciones.Registrar(ciclo, programa, nombre: $"María {Guid.NewGuid():N}");
        await using var alcance = sp.ComoCoordinador(programa);
        var ahora = _reloj.Ahora;
        var adicional = Evaluacion.AsignarAdicional(
            ciclo, programa, postulacion.PostulacionId, postulacion.PostulanteId, UsuarioId.Nuevo(),
            FechaLimite.Crear(ahora.AddDays(3), ahora).Valor, ahora);
        alcance.ServiceProvider.GetRequiredService<IEvaluacionRepository>().Agregar(adicional);
        await Confirmar(alcance.ServiceProvider);
        return adicional.Id.Valor;
    }

    private async Task<Guid> AgregarEvaluacion(
        ServiceProvider sp, ProgramaId programa, CicloId ciclo, EstadoEvaluacion estado)
    {
        var postulacion = _bd.Postulaciones.Registrar(ciclo, programa, nombre: $"Luis {Guid.NewGuid():N}");
        await using var alcance = sp.ComoCoordinador(programa);
        var ahora = _reloj.Ahora;
        var ordinaria = Evaluacion.Asignar(
            ciclo, programa, postulacion.PostulacionId, postulacion.PostulanteId, UsuarioId.Nuevo(),
            FechaLimite.Crear(ahora.AddDays(10), ahora).Valor, ahora);
        alcance.ServiceProvider.GetRequiredService<IEvaluacionRepository>().Agregar(ordinaria);
        await Confirmar(alcance.ServiceProvider);
        return ordinaria.Id.Valor;
    }

    private async Task<(ServiceProvider Sp, ProgramaId Programa, CicloId Ciclo, UsuarioId Coord,
        PostulacionEnEvaluacion Postulacion)> PrepararCasoEnDiscrepancia()
    {
        var programa = ProgramaId.Nuevo();
        var ciclo = _bd.Ciclo(programa, Apertura);
        var sp = Servicios();
        var coord = UsuarioId.Nuevo();
        var ana = UsuarioId.Nuevo();
        var luis = UsuarioId.Nuevo();
        CriterioId merito;

        await using (var alcance = sp.CreateAsyncScope())
        {
            alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
                .EstablecerUsuario(coord, "Coordinador", [programa], tiene2FA: true);
            var ahora = _reloj.Ahora;
            var comite = ComiteEvaluador.Conformar(programa);
            comite.AgregarMiembro(new MiembroCandidato(ana, "Ana Pérez", TipoDeMiembro.Interno), ahora);
            comite.AgregarMiembro(new MiembroCandidato(luis, "Luis Gómez", TipoDeMiembro.Externo), ahora);
            alcance.ServiceProvider.GetRequiredService<IComiteEvaluadorRepository>().Agregar(comite);

            var c = CicloDeEvaluacion.Abrir(ciclo, programa, Apertura);
            c.GuardarRubrica(new DefinicionDeRubrica(
                [new DefinicionDeCriterio("Mérito", "Desc", 100m, 0m, 10m)], 20m, null), ahora);
            c.RegistrarAsignacion(FechaLimite.Crear(ahora.AddDays(15), ahora).Valor, ahora);
            merito = c.Rubrica.Criterios[0].Id;
            alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().Agregar(c);
            await Confirmar(alcance.ServiceProvider);
        }

        var postulacion = _bd.Postulaciones.Registrar(ciclo, programa, nombre: "María Rodríguez");
        var lim = FechaLimite.Crear(_reloj.Ahora.AddDays(15), _reloj.Ahora).Valor;
        var eAna = Evaluacion.Asignar(ciclo, programa, postulacion.PostulacionId, postulacion.PostulanteId, ana, lim, _reloj.Ahora);
        var eLuis = Evaluacion.Asignar(ciclo, programa, postulacion.PostulacionId, postulacion.PostulanteId, luis, lim, _reloj.Ahora);

        await using (var alcance = sp.ComoCoordinador(programa))
        {
            var repo = alcance.ServiceProvider.GetRequiredService<IEvaluacionRepository>();
            repo.Agregar(eAna);
            repo.Agregar(eLuis);
            await Confirmar(alcance.ServiceProvider);
        }

        foreach (var (evaluacionId, usuario, nota) in new[] { (eAna.Id, ana, 8.5m), (eLuis.Id, luis, 6.0m) })
        {
            await using var declarar = sp.ComoEvaluador(usuario);
            (await declarar.ServiceProvider.GetRequiredService<ISender>()
                .Send(new DeclararSinConflicto(evaluacionId.Valor))).EsExito.Should().BeTrue();
            await using var enviar = sp.ComoEvaluador(usuario);
            (await enviar.ServiceProvider.GetRequiredService<ISender>()
                .Send(new EnviarEvaluacion(evaluacionId.Valor,
                    [new NotaSolicitada(merito.Valor, nota, "Ok")]))).EsExito.Should().BeTrue();
        }

        await using (var cerrar = sp.ComoCoordinador(programa))
            (await cerrar.ServiceProvider.GetRequiredService<ISender>()
                .Send(new CerrarPeriodoDeRevision(programa.Valor, ciclo.Valor))).EsExito.Should().BeTrue();

        _bd.Condiciones.Registrar(ciclo, cupo: 2, presupuesto: 5000m, montoPorDefecto: 1000m);
        await using (var consolidar = sp.ComoCoordinador(programa))
            (await consolidar.ServiceProvider.GetRequiredService<ISender>()
                .Send(new ConsolidarEvaluaciones(programa.Valor, ciclo.Valor))).EsExito.Should().BeTrue();

        return (sp, programa, ciclo, coord, postulacion);
    }

    private async Task<MiembroCandidato> AgregarCandidato(ServiceProvider sp, ProgramaId programa)
    {
        var candidato = _bd.Candidato($"Marta {Guid.NewGuid():N}", TipoDeMiembro.Interno);
        await using var alta = sp.ComoCoordinador(programa);
        (await alta.ServiceProvider.GetRequiredService<ISender>().Send(
            new Ascenso.Evaluacion.Application.Comites.AgregarMiembros.AgregarMiembrosAlComite(
                programa.Valor, [candidato.UsuarioId.Valor]))).EsExito.Should().BeTrue();
        return candidato;
    }

    private async Task<Result<EvaluacionAdicionalSolicitadaDto>> Pedir(
        ServiceProvider sp, ProgramaId programa, CicloId ciclo, PostulacionEnEvaluacion postulacion,
        DateTimeOffset fechaLimite)
    {
        var candidato = await AgregarCandidato(sp, programa);
        await using var alcance = sp.ComoCoordinador(programa);
        return await alcance.ServiceProvider.GetRequiredService<ISender>().Send(
            new PedirEvaluacionAdicional(
                programa.Valor, ciclo.Valor, postulacion.PostulacionId.Valor, candidato.UsuarioId.Valor, fechaLimite));
    }

    private async Task<Result<DiscrepanciaResueltaDto>> Confirmar(
        ServiceProvider sp, ProgramaId programa, CicloId ciclo, PostulacionEnEvaluacion postulacion,
        string justificacion)
    {
        await using var alcance = sp.ComoCoordinador(programa);
        return await alcance.ServiceProvider.GetRequiredService<ISender>().Send(
            new ConfirmarPuntajeEnDiscrepancia(
                programa.Valor, ciclo.Valor, postulacion.PostulacionId.Valor, justificacion));
    }

    private async Task<RankingDto> RankingDtoDe(ServiceProvider sp, ProgramaId programa, CicloId ciclo)
    {
        await using var alcance = sp.ComoCoordinador(programa);
        var resultado = await alcance.ServiceProvider.GetRequiredService<ISender>()
            .Send(new Ascenso.Evaluacion.Application.Rankings.Consultas.ObtenerRanking(programa.Valor, ciclo.Valor));
        return resultado.Valor;
    }

    private static async Task Confirmar(IServiceProvider sp)
    {
        var unidad = sp.GetRequiredService<IUnidadDeTrabajo>();
        await using var transaccion = await unidad.IniciarTransaccionAsync();
        await unidad.ConfirmarAsync();
        await transaccion.CompletarAsync();
    }

    private static async Task<List<RegistroDeBitacora>> EventosDe(ServiceProvider sp, ProgramaId programa)
    {
        await using var alcance = sp.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>()
            .Bitacora.AsNoTracking().Where(b => b.ProgramaId == programa.Valor).ToListAsync();
    }

    private static async Task<List<MensajeDeOutbox>> OutboxDe(ServiceProvider sp, IEnumerable<Guid> eventos)
    {
        await using var alcance = sp.CreateAsyncScope();
        var ids = eventos.ToList();
        return await alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>()
            .Outbox.AsNoTracking().Where(o => ids.Contains(o.Id)).ToListAsync();
    }

    private sealed record Columna(string IsNullable, string? Default);

    private static async Task<Dictionary<string, Columna>> Columnas(EvaluacionDbContext db)
    {
        var resultado = new Dictionary<string, Columna>();
        var conexion = db.Database.GetDbConnection();
        await conexion.OpenAsync();
        await using var comando = conexion.CreateCommand();
        comando.CommandText = """
            SELECT column_name, is_nullable, column_default
            FROM information_schema.columns
            WHERE table_schema = 'evaluacion' AND table_name = 'evaluacion'
            """;
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
            resultado[lector.GetString(0)] = new Columna(lector.GetString(1), lector.IsDBNull(2) ? null : lector.GetString(2));
        await conexion.CloseAsync();
        return resultado;
    }

    private sealed class RelojAjustable(DateTimeOffset ahora) : IReloj
    {
        public DateTimeOffset Ahora { get; set; } = ahora;
    }
}
