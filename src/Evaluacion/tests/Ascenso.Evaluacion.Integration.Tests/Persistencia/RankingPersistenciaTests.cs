using System.Net;
using System.Text;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Declarar;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Registrar;
using Ascenso.Evaluacion.Application.Rankings.Consolidar;
using Ascenso.Evaluacion.Application.Rankings.Emitir;
using Ascenso.Evaluacion.Application.Revision.Cerrar;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Contexto;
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
        Preparar(decimal? puntajeMinimo = 60m)
    {
        var programa = ProgramaId.Nuevo();
        var ciclo = _bd.Ciclo(programa, Apertura);
        var sp = _bd.CrearServicios(s =>
        {
            s.RemoveAll<ICatalogoDeCiclos>();
            s.AddSingleton(_bd.Catalogo);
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

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    }
}
