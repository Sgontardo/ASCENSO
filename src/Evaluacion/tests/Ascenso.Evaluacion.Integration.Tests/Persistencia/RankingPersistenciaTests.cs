using System.Net;
using System.Text;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Declarar;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Registrar;
using Ascenso.Evaluacion.Application.Rankings;
using Ascenso.Evaluacion.Application.Rankings.Consolidar;
using Ascenso.Evaluacion.Application.Rankings.Emitir;
using Ascenso.Evaluacion.Application.Revision.Cerrar;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Contexto;
using Ascenso.Evaluacion.Infrastructure.Mensajeria;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Infrastructure.Programas;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Evaluacion.Integration.Tests.Persistencia;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// HU-20 contra PostgreSQL real: migración Hu20RankingYConsolidacion, persistencia de Ranking/posiciones/casos límite,
/// recálculo (FA-6), emisión con bitácora y outbox (RN-03), rechazo limpio y adaptador HTTP CondicionesDelProgramaHttp.
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class RankingPersistenciaTests
{
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);
    private readonly BaseDeDatosFixture _bd;

    public RankingPersistenciaTests(BaseDeDatosFixture bd) => _bd = bd;

    private async Task<(ServiceProvider Sp, ProgramaId Programa, CicloId Ciclo, UsuarioId Coord, UsuarioId Ana, UsuarioId Luis, CriterioId Merito)>
        Preparar(decimal? puntajeMinimo = 60m, Action<IServiceCollection>? ajustes = null)
    {
        var programa = ProgramaId.Nuevo();
        var ciclo = _bd.Ciclo(programa, Apertura);
        var sp = _bd.CrearServicios(s =>
        {
            s.RemoveAll<ICatalogoDeCiclos>();
            s.AddSingleton(_bd.Catalogo);
            ajustes?.Invoke(s);
        });
        var coord = UsuarioId.Nuevo();
        var ana = UsuarioId.Nuevo();
        var luis = UsuarioId.Nuevo();
        CriterioId merito;

        await using (var alcance = sp.CreateAsyncScope())
        {
            alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
                .EstablecerUsuario(coord, "Coordinador", [programa], tiene2FA: true);
            var ahora = DateTimeOffset.UtcNow;

            var comite = ComiteEvaluador.Conformar(programa);
            comite.AgregarMiembro(new MiembroCandidato(ana, "Ana Pérez", TipoDeMiembro.Interno), ahora);
            comite.AgregarMiembro(new MiembroCandidato(luis, "Luis Gómez", TipoDeMiembro.Externo), ahora);
            alcance.ServiceProvider.GetRequiredService<IComiteEvaluadorRepository>().Agregar(comite);

            var c = CicloDeEvaluacion.Abrir(ciclo, programa, Apertura);
            c.GuardarRubrica(new DefinicionDeRubrica(
                [new DefinicionDeCriterio("Mérito", "Desc", 100m, 0m, 10m)], 20m, puntajeMinimo), ahora);
            c.RegistrarAsignacion(FechaLimite.Crear(ahora.AddDays(15), ahora).Valor, ahora);
            merito = c.Rubrica.Criterios[0].Id;
            alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().Agregar(c);

            var uow = alcance.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>();
            await using var tx = await uow.IniciarTransaccionAsync();
            await uow.ConfirmarAsync();
            await tx.CompletarAsync();
        }

        return (sp, programa, ciclo, coord, ana, luis, merito);
    }

    private async Task RegistrarYEvaluar(
        ServiceProvider sp, ProgramaId programa, CicloId ciclo, UsuarioId coord, UsuarioId ana, UsuarioId luis,
        CriterioId merito, string nombre, decimal notaAna, decimal notaLuis)
    {
        var post = _bd.Postulaciones.Registrar(ciclo, programa, nombre: nombre);
        var ahora = DateTimeOffset.UtcNow;
        var lim = FechaLimite.Crear(ahora.AddDays(15), ahora).Valor;
        var eAna = Evaluacion.Asignar(ciclo, programa, post.PostulacionId, post.PostulanteId, ana, lim, ahora);
        var eLuis = Evaluacion.Asignar(ciclo, programa, post.PostulacionId, post.PostulanteId, luis, lim, ahora);

        await using (var a = sp.CreateAsyncScope())
        {
            a.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
                .EstablecerUsuario(coord, "Coordinador", [programa], tiene2FA: true);
            var repo = a.ServiceProvider.GetRequiredService<IEvaluacionRepository>();
            repo.Agregar(eAna);
            repo.Agregar(eLuis);
            var uow = a.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>();
            await using var tx = await uow.IniciarTransaccionAsync();
            await uow.ConfirmarAsync();
            await tx.CompletarAsync();
        }

        foreach (var (evId, usr, nota) in new[] { (eAna.Id, ana, notaAna), (eLuis.Id, luis, notaLuis) })
        {
            await using var a1 = sp.ComoEvaluador(usr);
            (await a1.ServiceProvider.GetRequiredService<ISender>().Send(new DeclararSinConflicto(evId.Valor))).EsExito.Should().BeTrue();
            await using var a2 = sp.ComoEvaluador(usr);
            (await a2.ServiceProvider.GetRequiredService<ISender>().Send(
                new EnviarEvaluacion(evId.Valor, [new NotaSolicitada(merito.Valor, nota, "Ok")]))).EsExito.Should().BeTrue();
        }
    }

    [Fact]
    public async Task ConsolidarRecalcularYEmitir_PersisteYRegistraBitacoraYOutbox()
    {
        var (sp, programa, ciclo, coord, ana, luis, merito) = await Preparar(puntajeMinimo: 60m);
        await using var _ = sp;

        await RegistrarYEvaluar(sp, programa, ciclo, coord, ana, luis, merito, "María", 8.5m, 8.5m); // 85
        await RegistrarYEvaluar(sp, programa, ciclo, coord, ana, luis, merito, "Pedro", 7.0m, 7.0m); // 70
        await RegistrarYEvaluar(sp, programa, ciclo, coord, ana, luis, merito, "Carla", 5.0m, 6.0m); // 55 (bajo mínimo)

        await using (var a = sp.CreateAsyncScope())
        {
            a.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().EstablecerUsuario(coord, "Coordinador", [programa], true);
            (await a.ServiceProvider.GetRequiredService<ISender>().Send(new CerrarPeriodoDeRevision(programa.Valor, ciclo.Valor)))
                .EsExito.Should().BeTrue();
        }

        // Consolidación inicial (cupo 1)
        _bd.Condiciones.Registrar(ciclo, cupo: 1, presupuesto: 5000m, montoPorDefecto: 1000m);
        await using (var a = sp.CreateAsyncScope())
        {
            a.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().EstablecerUsuario(coord, "Coordinador", [programa], true);
            var r1 = await a.ServiceProvider.GetRequiredService<ISender>().Send(new ConsolidarEvaluaciones(programa.Valor, ciclo.Valor));
            r1.EsExito.Should().BeTrue();
            r1.Valor.LineaDeCorte.UltimaPosicionDentro.Should().Be(1);
        }

        // FA-6: Recalcular (ahora cupo 2) reemplaza posiciones limpiamente en PostgreSQL
        _bd.Condiciones.Registrar(ciclo, cupo: 2, presupuesto: 5000m, montoPorDefecto: 1000m);
        await using (var a = sp.CreateAsyncScope())
        {
            a.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().EstablecerUsuario(coord, "Coordinador", [programa], true);
            var r2 = await a.ServiceProvider.GetRequiredService<ISender>().Send(new ConsolidarEvaluaciones(programa.Valor, ciclo.Valor));
            r2.EsExito.Should().BeTrue();
            r2.Valor.LineaDeCorte.UltimaPosicionDentro.Should().Be(2);
        }

        // Emitir
        var vigencia = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30));
        await using (var a = sp.CreateAsyncScope())
        {
            a.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().EstablecerUsuario(coord, "Coordinador", [programa], true);
            var em = await a.ServiceProvider.GetRequiredService<ISender>().Send(new EmitirRanking(programa.Valor, ciclo.Valor, vigencia));
            em.EsExito.Should().BeTrue();
            em.Valor.Seleccionadas.Should().Be(2);
            em.Valor.RechazadasPorMinimo.Should().Be(1);
        }

        await using var verif = sp.CreateAsyncScope();
        var db = verif.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var recargado = await db.Rankings.AsNoTracking().SingleAsync(r => r.CicloId == ciclo);
        recargado.Estado.Should().Be(EstadoRanking.Emitido);
        recargado.VigenciaListaDeEspera!.Hasta.Should().Be(vigencia);

        var eventos = await db.Bitacora.AsNoTracking()
            .Where(b => b.ProgramaId == programa.Valor)
            .Select(b => b.Evento)
            .ToListAsync();
        eventos.Should().Contain(nameof(RankingConsolidado))
            .And.Contain(nameof(RankingEmitido))
            .And.Contain(nameof(PostulacionRechazada));
    }

    [Fact]
    public async Task CondicionesDelProgramaHttp_TraduceRespuestaValidaYPropagarErrorHttp()
    {
        var p1 = PostulacionId.Nuevo();
        var json = $$"""{"cupoDelCiclo":3,"presupuestoDisponible":4500.00,"montosEstimados":[{"postulacionId":"{{p1.Valor}}","montoEstimado":1200.50}]}""";
        var okClient = new HttpClient(new StubHandler(HttpStatusCode.OK, json)) { BaseAddress = new Uri("http://area3.test/") };
        var ok = await new CondicionesDelProgramaHttp(okClient).ObtenerDelCiclo(ProgramaId.Nuevo(), CicloId.Nuevo(), [p1]);

        ok.EsExito.Should().BeTrue();
        ok.Valor.CupoDelCiclo.Should().Be(3);
        ok.Valor.PresupuestoDisponible.Valor.Should().Be(4500.00m);
        ok.Valor.MontosEstimados[p1].Valor.Should().Be(1200.50m);

        var errClient = new HttpClient(new StubHandler(HttpStatusCode.ServiceUnavailable, "")) { BaseAddress = new Uri("http://area3.test/") };
        var err = await new CondicionesDelProgramaHttp(errClient).ObtenerDelCiclo(ProgramaId.Nuevo(), CicloId.Nuevo(), [p1]);
        err.Error.Codigo.Should().Be(RankingErrors.CodigoCondicionesNoDisponibles);
    }

    [Fact]
    public async Task CA_21_1_A_CA_21_4_Consolidar_PersisteMarcasBitacoraYUnSoloResumenEnOutbox()
    {
        var (sp, programa, ciclo, coord, ana, luis, merito) = await Preparar();
        await using var _ = sp;

        await RegistrarYEvaluar(sp, programa, ciclo, coord, ana, luis, merito, "María", 8.5m, 6.0m); // 85 y 60 → 25
        await RegistrarYEvaluar(sp, programa, ciclo, coord, ana, luis, merito, "Pedro", 9.5m, 7.0m); // 95 y 70 → 25
        await RegistrarYEvaluar(sp, programa, ciclo, coord, ana, luis, merito, "Carla", 8.0m, 6.0m); // igual al umbral
        await CerrarRevision(sp, programa, ciclo, coord);
        _bd.Condiciones.Registrar(ciclo, cupo: 3, presupuesto: 5000m, montoPorDefecto: 1000m);

        var ranking = await Consolidar(sp, programa, ciclo, coord);

        var maria = ranking.Posiciones.Single(p => p.NombreDelPostulante == "María");
        maria.Discrepancia.Should().Be(25.00m);
        maria.DiscrepanciaResuelta.Should().BeFalse();
        maria.EnDiscrepancia.Should().BeTrue();
        var pedro = ranking.Posiciones.Single(p => p.NombreDelPostulante == "Pedro");
        pedro.Discrepancia.Should().Be(25.00m);
        pedro.EnDiscrepancia.Should().BeTrue();
        var carla = ranking.Posiciones.Single(p => p.NombreDelPostulante == "Carla");
        carla.Discrepancia.Should().BeNull();
        carla.EnDiscrepancia.Should().BeFalse();
        ranking.PuedeEmitirse.Should().BeFalse();

        // La marca y la diferencia quedan persistidas en la posición del ranking.
        await using (var alcance = sp.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            var guardado = await db.Rankings.AsNoTracking().SingleAsync(r => r.CicloId == ciclo);
            var mariaGuardada = guardado.Posiciones.Single(p => p.NombreDelPostulante == "María");
            mariaGuardada.Discrepancia!.Diferencia.Should().Be(25.00m);
            mariaGuardada.Discrepancia.Resuelta.Should().BeFalse();
            mariaGuardada.TieneDiscrepanciaSinResolver.Should().BeTrue();
            guardado.Posiciones.Single(p => p.NombreDelPostulante == "Carla").Discrepancia.Should().BeNull();
        }

        // Bitácora: un DiscrepanciaDetectada por postulación marcada, con puntajes, diferencia y umbral.
        var detectadas = await DiscrepanciasDetectadas(sp, programa);
        detectadas.Should().HaveCount(2);
        var deMaria = detectadas.Single(d => d.PostulacionId.Valor == maria.PostulacionId);
        deMaria.Puntajes.Should().BeEquivalentTo(new[] { 85.00m, 60.00m });
        deMaria.Diferencia.Should().Be(25.00m);
        deMaria.Umbral.Should().Be(20.00m);
        detectadas.Single(d => d.PostulacionId.Valor == pedro.PostulacionId).Diferencia.Should().Be(25.00m);

        // Outbox: un único RankingConsolidado con el resumen coherente de ambas postulaciones (CA-21.4).
        var consolidados = await ResumenesConsolidados(sp, programa);
        var consolidado = consolidados.Should().ContainSingle().Subject;
        consolidado.CantidadDeDiscrepancias.Should().Be(2);
        consolidado.Discrepancias.Should().HaveCount(2);
        consolidado.Discrepancias.Select(d => d.PostulacionId)
            .Should().BeEquivalentTo(detectadas.Select(d => d.PostulacionId));
        consolidado.Discrepancias.Should().OnlyContain(d => d.Diferencia == 25.00m && d.Umbral == 20.00m);
        consolidado.Discrepancias.Select(d => d.NombreDelPostulante).Should().BeEquivalentTo("María", "Pedro");
    }

    [Fact]
    public async Task CA_21_2_IgualAlUmbral_NoDejaBitacoraNiResumenConDiscrepancias()
    {
        var (sp, programa, ciclo, coord, ana, luis, merito) = await Preparar();
        await using var _ = sp;

        await RegistrarYEvaluar(sp, programa, ciclo, coord, ana, luis, merito, "Carla", 8.0m, 6.0m); // 80 y 60
        await CerrarRevision(sp, programa, ciclo, coord);
        _bd.Condiciones.Registrar(ciclo, cupo: 1, presupuesto: 5000m, montoPorDefecto: 1000m);

        var ranking = await Consolidar(sp, programa, ciclo, coord);

        ranking.Posiciones.Single().EnDiscrepancia.Should().BeFalse();
        ranking.PuedeEmitirse.Should().BeTrue();
        (await DiscrepanciasDetectadas(sp, programa)).Should().BeEmpty();
        var consolidado = (await ResumenesConsolidados(sp, programa)).Should().ContainSingle().Subject;
        consolidado.CantidadDeDiscrepancias.Should().Be(0);
        consolidado.Discrepancias.Should().BeEmpty();
    }

    [Fact]
    public async Task BitacoraDeLaDiscrepancia_Atomica_SiFallaNoQuedaRankingNiMarca()
    {
        var (sp, programa, ciclo, coord, ana, luis, merito) = await Preparar();
        await using var _ = sp;

        await RegistrarYEvaluar(sp, programa, ciclo, coord, ana, luis, merito, "María", 8.5m, 6.0m);
        await CerrarRevision(sp, programa, ciclo, coord);
        _bd.Condiciones.Registrar(ciclo, cupo: 1, presupuesto: 5000m, montoPorDefecto: 1000m);

        int mensajesAntes;
        await using (var previo = sp.CreateAsyncScope())
        {
            mensajesAntes = await previo.ServiceProvider.GetRequiredService<EvaluacionDbContext>().Outbox.AsNoTracking()
                .CountAsync(o => o.Tipo == nameof(RankingConsolidado) || o.Tipo == nameof(DiscrepanciaDetectada));
        }

        await using (var alcance = sp.CreateAsyncScope())
        {
            // Un actor sin rol viola NOT NULL de bitacora.actor_rol: la bitácora no puede confirmarse.
            alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
                .EstablecerUsuario(coord, rol: null!, [programa], tiene2FA: true);
            var accion = () => alcance.ServiceProvider.GetRequiredService<ISender>()
                .Send(new ConsolidarEvaluaciones(programa.Valor, ciclo.Valor));

            await accion.Should().ThrowAsync<DbUpdateException>();
        }

        await using var consulta = sp.CreateAsyncScope();
        var db = consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        (await db.Rankings.AsNoTracking().AnyAsync(r => r.CicloId == ciclo)).Should().BeFalse();
        (await db.Bitacora.AsNoTracking().AnyAsync(b => b.ProgramaId == programa.Valor
            && (b.Evento == nameof(RankingConsolidado) || b.Evento == nameof(DiscrepanciaDetectada)))).Should().BeFalse();
        (await db.Outbox.AsNoTracking()
            .CountAsync(o => o.Tipo == nameof(RankingConsolidado) || o.Tipo == nameof(DiscrepanciaDetectada)))
            .Should().Be(mensajesAntes, "la consolidación y sus mensajes no se confirman si falla la bitácora");
    }

    [Fact]
    public async Task FallaTemporalDelDespachador_ConservaConsolidacionYMarcas_YElMensajeQuedaParaReintento()
    {
        var publicador = new PublicadorQueFallaAlPrincipio();
        var (sp, programa, ciclo, coord, ana, luis, merito) = await Preparar(ajustes: s =>
        {
            s.RemoveAll<IPublicadorDeIntegracion>();
            s.AddSingleton<IPublicadorDeIntegracion>(publicador);
        });
        await using var _ = sp;

        await RegistrarYEvaluar(sp, programa, ciclo, coord, ana, luis, merito, "María", 8.5m, 6.0m);
        await CerrarRevision(sp, programa, ciclo, coord);
        _bd.Condiciones.Registrar(ciclo, cupo: 1, presupuesto: 5000m, montoPorDefecto: 1000m);

        var ranking = await Consolidar(sp, programa, ciclo, coord);
        ranking.Posiciones.Single().EnDiscrepancia.Should().BeTrue();
        var mensaje = await MensajeConsolidado(sp, programa);
        var despachador = sp.GetRequiredService<DespachadorDeOutbox>();

        (await despachador.ProcesarAsync(mensaje.Id)).Should().BeFalse();

        await using (var alcance = sp.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            var pendiente = await db.Outbox.AsNoTracking().SingleAsync(o => o.Id == mensaje.Id);
            pendiente.ProcesadoEn.Should().BeNull();
            pendiente.Intentos.Should().Be(1);
            pendiente.UltimoError.Should().Contain("Área 6 no responde");

            var guardado = await db.Rankings.AsNoTracking().SingleAsync(r => r.CicloId == ciclo);
            guardado.Posiciones.Single().TieneDiscrepanciaSinResolver.Should().BeTrue(
                "la consolidación y sus marcas no se revierten por la falla de entrega");
        }
        (await DiscrepanciasDetectadas(sp, programa)).Should().ContainSingle();

        publicador.Falla = false;
        (await despachador.ProcesarAsync(mensaje.Id)).Should().BeTrue();

        await using var verificacion = sp.CreateAsyncScope();
        var db2 = verificacion.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        (await db2.Outbox.AsNoTracking().SingleAsync(o => o.Id == mensaje.Id)).ProcesadoEn.Should().NotBeNull();
        (await db2.Outbox.AsNoTracking().CountAsync(o => o.Tipo == nameof(RankingConsolidado)
            && db2.Bitacora.Any(b => b.ProgramaId == programa.Valor && b.EventoId == o.Id))).Should().Be(1,
            "un solo evento de origen: el reintento no lo duplica");
    }

    [Fact]
    public async Task FA_3_RecalculoSembrado_ConservaLaDecisionJustificadaAunqueLaDiferenciaYaNoSupereElUmbral()
    {
        var (sp, programa, ciclo, coord, ana, luis, merito) = await Preparar();
        await using var _ = sp;

        await RegistrarYEvaluar(sp, programa, ciclo, coord, ana, luis, merito, "María", 8.0m, 6.0m); // igual al umbral
        await CerrarRevision(sp, programa, ciclo, coord);
        _bd.Condiciones.Registrar(ciclo, cupo: 1, presupuesto: 5000m, montoPorDefecto: 1000m);

        var primera = await Consolidar(sp, programa, ciclo, coord);
        var mariaId = primera.Posiciones.Single().PostulacionId;
        primera.Posiciones.Single().EnDiscrepancia.Should().BeFalse();

        // Se siembra una decisión justificada previa (diferencia 35) sobre la posición, aunque la vigente sea 20.
        await using (var alcance = sp.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE evaluacion.posicion_en_ranking
                SET discrepancia_diferencia = 35.00, discrepancia_resuelta = true,
                    discrepancia_forma = 'DecisionJustificada', discrepancia_justificacion = 'Acta 12'
                WHERE ciclo_id = {ciclo.Valor} AND postulacion_id = {mariaId}
                """);
        }

        var recalculado = await Consolidar(sp, programa, ciclo, coord);

        var maria = recalculado.Posiciones.Single();
        maria.Discrepancia.Should().Be(35.00m, "la decisión justificada se conserva sin reevaluar");
        maria.DiscrepanciaResuelta.Should().BeTrue();
        maria.EnDiscrepancia.Should().BeFalse();
        (await DiscrepanciasDetectadas(sp, programa)).Should().BeEmpty();
        (await ResumenesConsolidados(sp, programa)).Should().OnlyContain(r => r.Discrepancias.Count == 0);
    }

    [Fact]
    public async Task FA_3_RecalculoSembrado_ConservaDecisionJustificadaYReevaluaEvaluacionAdicional()
    {
        var (sp, programa, ciclo, coord, ana, luis, merito) = await Preparar();
        await using var _ = sp;

        await RegistrarYEvaluar(sp, programa, ciclo, coord, ana, luis, merito, "María", 8.5m, 6.0m); // 25
        await RegistrarYEvaluar(sp, programa, ciclo, coord, ana, luis, merito, "Pedro", 9.5m, 7.0m); // 25
        await CerrarRevision(sp, programa, ciclo, coord);
        _bd.Condiciones.Registrar(ciclo, cupo: 2, presupuesto: 5000m, montoPorDefecto: 1000m);

        var primera = await Consolidar(sp, programa, ciclo, coord);
        var mariaId = primera.Posiciones.Single(p => p.NombreDelPostulante == "María").PostulacionId;
        var pedroId = primera.Posiciones.Single(p => p.NombreDelPostulante == "Pedro").PostulacionId;

        await using (var alcance = sp.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE evaluacion.posicion_en_ranking
                SET discrepancia_resuelta = true, discrepancia_forma = 'DecisionJustificada',
                    discrepancia_justificacion = 'Acta 12'
                WHERE ciclo_id = {ciclo.Valor} AND postulacion_id = {mariaId}
                """);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE evaluacion.posicion_en_ranking
                SET discrepancia_resuelta = true, discrepancia_forma = 'EvaluacionAdicional'
                WHERE ciclo_id = {ciclo.Valor} AND postulacion_id = {pedroId}
                """);
        }

        var recalculado = await Consolidar(sp, programa, ciclo, coord);

        var maria = recalculado.Posiciones.Single(p => p.NombreDelPostulante == "María");
        maria.DiscrepanciaResuelta.Should().BeTrue();
        maria.EnDiscrepancia.Should().BeFalse();
        var pedro = recalculado.Posiciones.Single(p => p.NombreDelPostulante == "Pedro");
        pedro.Discrepancia.Should().Be(25.00m);
        pedro.DiscrepanciaResuelta.Should().BeFalse();
        pedro.EnDiscrepancia.Should().BeTrue();

        var detectadas = await DiscrepanciasDetectadas(sp, programa);
        detectadas.Count(d => d.PostulacionId.Valor == mariaId).Should().Be(1,
            "una decisión justificada no genera un nuevo DiscrepanciaDetectada");
        detectadas.Count(d => d.PostulacionId.Valor == pedroId).Should().Be(2,
            "una evaluación adicional se reevalúa con los puntajes vigentes");

        var resumenes = await ResumenesConsolidados(sp, programa);
        resumenes.Should().ContainSingle(r => r.Discrepancias.Count == 2);
        var ultimo = resumenes.Should().ContainSingle(r => r.Discrepancias.Count == 1).Subject;
        ultimo.Discrepancias.Single().PostulacionId.Valor.Should().Be(pedroId);
        ultimo.Discrepancias.Single().Diferencia.Should().Be(25.00m);
    }

    private static async Task CerrarRevision(ServiceProvider sp, ProgramaId programa, CicloId ciclo, UsuarioId coord)
    {
        await using var alcance = sp.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
            .EstablecerUsuario(coord, "Coordinador", [programa], tiene2FA: true);
        (await alcance.ServiceProvider.GetRequiredService<ISender>()
            .Send(new CerrarPeriodoDeRevision(programa.Valor, ciclo.Valor))).EsExito.Should().BeTrue();
    }

    private static async Task<RankingDto> Consolidar(ServiceProvider sp, ProgramaId programa, CicloId ciclo, UsuarioId coord)
    {
        await using var alcance = sp.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
            .EstablecerUsuario(coord, "Coordinador", [programa], tiene2FA: true);
        var resultado = await alcance.ServiceProvider.GetRequiredService<ISender>()
            .Send(new ConsolidarEvaluaciones(programa.Valor, ciclo.Valor));
        resultado.EsExito.Should().BeTrue();
        return resultado.Valor;
    }

    private static async Task<List<DiscrepanciaDetectada>> DiscrepanciasDetectadas(ServiceProvider sp, ProgramaId programa)
    {
        await using var alcance = sp.CreateAsyncScope();
        var registros = await alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>().Bitacora.AsNoTracking()
            .Where(b => b.ProgramaId == programa.Valor && b.Evento == nameof(DiscrepanciaDetectada))
            .OrderBy(b => b.Id)
            .ToListAsync();
        var serializador = new SerializadorDeEventos();
        return registros.Select(b => (DiscrepanciaDetectada)serializador.Deserializar(b.Evento, b.Datos)).ToList();
    }

    private static async Task<List<RankingConsolidado>> ResumenesConsolidados(ServiceProvider sp, ProgramaId programa)
    {
        await using var alcance = sp.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var mensajes = await db.Outbox.AsNoTracking()
            .Where(o => o.Tipo == nameof(RankingConsolidado)
                && db.Bitacora.Any(b => b.ProgramaId == programa.Valor && b.EventoId == o.Id))
            .ToListAsync();
        var serializador = new SerializadorDeEventos();
        return mensajes.Select(m => (RankingConsolidado)serializador.Deserializar(m.Tipo, m.Contenido)).ToList();
    }

    private static async Task<MensajeDeOutbox> MensajeConsolidado(ServiceProvider sp, ProgramaId programa)
    {
        await using var alcance = sp.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        return await db.Outbox.AsNoTracking()
            .Where(o => o.Tipo == nameof(RankingConsolidado)
                && db.Bitacora.Any(b => b.ProgramaId == programa.Valor && b.EventoId == o.Id))
            .SingleAsync();
    }

    private sealed class PublicadorQueFallaAlPrincipio : IPublicadorDeIntegracion
    {
        public bool Falla { get; set; } = true;

        public Task Publicar(MensajeDeOutbox mensaje, CancellationToken ct = default) =>
            Falla ? Task.FromException(new HttpRequestException("Área 6 no responde")) : Task.CompletedTask;
    }

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    }
}
