using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Declarar;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Registrar;
using Ascenso.Evaluacion.Application.Rankings;
using Ascenso.Evaluacion.Application.Rankings.CasosLimite;
using Ascenso.Evaluacion.Application.Rankings.Consolidar;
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
/// HU-23 contra PostgreSQL real: migración aditiva de <c>caso_limite</c>, ida y vuelta de la resolución, nuevo orden
/// persistido, bitácora inmutable sin notificaciones, rollback ante fallo y carrera Coordinador/Jefatura con
/// <c>FOR UPDATE</c> (CA-23.1 a CA-23.6, FA-1 a FA-5, RD-96 a RD-101).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class CasosLimitePersistenciaTests
{
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);
    private readonly BaseDeDatosFixture _bd;

    public CasosLimitePersistenciaTests(BaseDeDatosFixture bd) => _bd = bd;

    // ── Migración aditiva ──

    [Fact]
    public async Task Migracion_CasoLimite_TieneLasColumnasDeResolucionNullable()
    {
        await using var servicios = _bd.CrearServicios();
        await using var alcance = servicios.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();

        var columnas = await ColumnasDeCasoLimite(db);

        columnas.Should().ContainKeys(
            "decisor_id", "decisor_rol", "resolucion_seleccionadas", "resolucion_justificaciones",
            "resolucion_justificacion_general", "resuelto_en");
        columnas["decisor_id"].IsNullable.Should().Be("YES");
        columnas["decisor_rol"].IsNullable.Should().Be("YES");
        columnas["resolucion_seleccionadas"].IsNullable.Should().Be("YES");
        columnas["resolucion_justificaciones"].IsNullable.Should().Be("YES");
        columnas["resolucion_justificacion_general"].IsNullable.Should().Be("YES");
        columnas["resuelto_en"].IsNullable.Should().Be("YES");
        columnas["resolucion_seleccionadas"].Tipo.Should().Be("jsonb");
        columnas["resolucion_justificaciones"].Tipo.Should().Be("jsonb");
    }

    // ── Ida y vuelta, orden y bitácora ──

    [Fact]
    public async Task CA_23_1_Y_CA_23_6_IdaYVuelta_GuardaResolucionNuevoOrdenLineaDeCorteYBitacoraSinNotificaciones()
    {
        var escenario = await PrepararEmpate();
        await using var _ = escenario.Sp;

        var resultado = await Resolver(escenario, escenario.Coordinador, "Coordinador", [escenario.Programa]);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.CasosLimite.Single(c => c.CasoLimiteId == escenario.CasoId)
            .Resuelto.Should().BeTrue();

        await using var alcance = escenario.Sp.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();

        // Resolución persistida en caso_limite con jsonb.
        var caso = await db.Database.SqlQueryRaw<FilaCasoLimite>("""
            SELECT resolucion_seleccionadas::text AS "seleccionadas",
                   resolucion_justificaciones::text AS "justificaciones",
                   resolucion_justificacion_general AS "justificacion_general",
                   decisor_rol AS "decisor_rol",
                   resuelto_en IS NOT NULL AS "resuelto_en"
            FROM evaluacion.caso_limite
            WHERE ciclo_id = {0} AND caso_limite_id = {1}
            """, escenario.Ciclo.Valor, escenario.CasoId).SingleAsync();

        caso.Seleccionadas.Should().Contain(escenario.Seleccionada.Valor.ToString());
        caso.Justificaciones.Should().Contain("Acta 23");
        caso.DecisorRol.Should().Be("Coordinador");
        caso.ResueltoEn.Should().BeTrue();

        // Nuevo orden persistido en posicion_en_ranking.
        var posiciones = await db.Database.SqlQueryRaw<FilaPosicion>("""
            SELECT postulacion_id AS "postulacion_id", posicion AS "posicion", ubicacion AS "ubicacion"
            FROM evaluacion.posicion_en_ranking
            WHERE ciclo_id = {0}
            ORDER BY posicion
            """, escenario.Ciclo.Valor).ToListAsync();

        posiciones.Should().HaveCount(4);
        posiciones.Select(p => p.Posicion).Should().Equal(1, 2, 3, 4);
        posiciones.Single(p => p.PostulacionId == escenario.Seleccionada.Valor).Ubicacion.Should().Be("DentroDelCorte");
        posiciones.Single(p => p.PostulacionId == escenario.Seleccionada.Valor).Posicion.Should().Be(2);
        posiciones.Single(p => p.PostulacionId == escenario.EsperaPrimera.Valor).Posicion.Should().Be(3);

        var linea = await db.Database.SqlQueryRaw<FilaLineaDeCorte>("""
            SELECT ultima_posicion_dentro AS "ultima", cupo_usado AS "cupo_usado", presupuesto_usado AS "presupuesto"
            FROM evaluacion.ranking WHERE ciclo_id = {0}
            """, escenario.Ciclo.Valor).SingleAsync();
        linea.Ultima.Should().Be(2);
        linea.CupoUsado.Should().Be(2);
        linea.Presupuesto.Should().Be(2000m);

        // Bitácora inmutable con el evento completo y sin mensajes de notificación.
        var registros = await db.Bitacora.AsNoTracking()
            .Where(b => b.ProgramaId == escenario.Programa.Valor && b.Evento == nameof(CasoLimiteResuelto))
            .ToListAsync();
        var registro = registros.Should().ContainSingle().Subject;
        registro.Agregado.Should().Be(nameof(Ranking));

        var serializador = new SerializadorDeEventos();
        var evento = (CasoLimiteResuelto)serializador.Deserializar(registro.Evento, registro.Datos);
        evento.CasoLimiteId.Valor.Should().Be(escenario.CasoId);
        evento.Tipo.Should().Be(TipoDeCasoLimite.Empate);
        evento.DecisorId.Should().Be(escenario.Coordinador);
        evento.RolDecisor.Should().Be(RolDecisor.Coordinador);
        evento.PostulacionesInvolucradas.Should().HaveCount(3);
        evento.Seleccionadas.Should().Equal(escenario.Seleccionada);
        evento.Justificaciones.Should().ContainSingle().Which.Justificacion.Should().Be("Acta 23");
        evento.OrdenListaDeEspera.Should().NotBeEmpty();

        var mensajes = await db.Outbox.AsNoTracking()
            .Where(o => db.Bitacora.Any(b => b.ProgramaId == escenario.Programa.Valor && b.EventoId == o.Id))
            .Select(o => o.Tipo)
            .ToListAsync();
        mensajes.Should().ContainSingle(t => t == nameof(CasoLimiteResuelto));
        mensajes.Should().NotContain(t =>
            t.Contains("Notificacion", StringComparison.OrdinalIgnoreCase)
            || t.Contains("Correo", StringComparison.OrdinalIgnoreCase)
            || t.Contains("Recordatorio", StringComparison.OrdinalIgnoreCase));
    }

    // ── Rechazo sin rastro y rollback ──

    [Fact]
    public async Task RechazoPorJustificacionVacia_NoDejaBitacoraNiCambios()
    {
        var escenario = await PrepararEmpate();
        await using var _ = escenario.Sp;

        var resultado = await Resolver(escenario, escenario.Coordinador, "Coordinador", [escenario.Programa],
            justificacion: "   ");

        resultado.Error.Should().Be(RankingErrors.JustificacionDeDecisionFinalRequerida);

        await using var alcance = escenario.Sp.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        (await db.Bitacora.AsNoTracking().AnyAsync(b =>
            b.ProgramaId == escenario.Programa.Valor && b.Evento == nameof(CasoLimiteResuelto)))
            .Should().BeFalse();
        var resuelto = await db.Database.SqlQueryRaw<bool>(
            "SELECT resuelto AS \"Value\" FROM evaluacion.caso_limite WHERE ciclo_id = {0} AND caso_limite_id = {1}",
            escenario.Ciclo.Valor, escenario.CasoId).SingleAsync();
        resuelto.Should().BeFalse();
    }

    [Fact]
    public async Task RollbackCompleto_SiFallaLaBitacora_NoQuedaResolucionNiNuevoOrden()
    {
        var escenario = await PrepararEmpate();
        await using var _ = escenario.Sp;

        await using (var alcance = escenario.Sp.CreateAsyncScope())
        {
            alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
                .EstablecerUsuario(escenario.Coordinador, "Coordinador", [escenario.Programa],
                    tiene2FA: true, correlacion: new string('x', 101));
            var accion = () => alcance.ServiceProvider.GetRequiredService<ISender>()
                .Send(new ResolverCasoLimite(
                    escenario.Programa.Valor, escenario.Ciclo.Valor, escenario.CasoId,
                    [new SeleccionDelCasoLimiteSolicitada(escenario.Seleccionada.Valor, "Acta 23")],
                    [escenario.EsperaSegunda.Valor, escenario.EsperaPrimera.Valor], null));
            await accion.Should().ThrowAsync<DbUpdateException>();
        }

        await using var consulta = escenario.Sp.CreateAsyncScope();
        var db = consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var resuelto = await db.Database.SqlQueryRaw<bool>(
            "SELECT resuelto AS \"Value\" FROM evaluacion.caso_limite WHERE ciclo_id = {0} AND caso_limite_id = {1}",
            escenario.Ciclo.Valor, escenario.CasoId).SingleAsync();
        resuelto.Should().BeFalse();

        var posiciones = await db.Database.SqlQueryRaw<FilaPosicion>("""
            SELECT postulacion_id AS "postulacion_id", posicion AS "posicion", ubicacion AS "ubicacion"
            FROM evaluacion.posicion_en_ranking WHERE ciclo_id = {0} ORDER BY posicion
            """, escenario.Ciclo.Valor).ToListAsync();
        posiciones.Single(p => p.PostulacionId == escenario.Seleccionada.Valor).Posicion.Should().Be(3,
            "el rechazo revierte el reordenamiento");
        (await db.Bitacora.AsNoTracking().AnyAsync(b =>
            b.ProgramaId == escenario.Programa.Valor && b.Evento == nameof(CasoLimiteResuelto)))
            .Should().BeFalse();
    }

    // ── Concurrencia RD-101 ──

    [Fact]
    public async Task RD_101_CoordinadorYJefaturaResuelvenAlMismoTiempo_SoloUnaGana()
    {
        var escenario = await PrepararEmpate();
        await using var _ = escenario.Sp;

        var respuestas = await Task.WhenAll(
            Resolver(escenario, escenario.Coordinador, "Coordinador", [escenario.Programa]),
            Resolver(escenario, escenario.Jefatura, "MiembroDelComite", Array.Empty<ProgramaId>()));

        respuestas.Count(r => r.EsExito).Should().Be(1);
        respuestas.Count(r => r.EsFallo).Should().Be(1);
        respuestas.Single(r => r.EsFallo).Error.Codigo.Should().BeOneOf(
            RankingErrors.CasoLimiteYaResuelto.Codigo, Error.ConflictoDeConcurrencia.Codigo);

        await using var alcance = escenario.Sp.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        (await db.Bitacora.AsNoTracking().CountAsync(b =>
            b.ProgramaId == escenario.Programa.Valor && b.Evento == nameof(CasoLimiteResuelto)))
            .Should().Be(1, "solo la resolución que gana deja rastro en la bitácora");
        var resuelto = await db.Database.SqlQueryRaw<bool>(
            "SELECT resuelto AS \"Value\" FROM evaluacion.caso_limite WHERE ciclo_id = {0} AND caso_limite_id = {1}",
            escenario.Ciclo.Valor, escenario.CasoId).SingleAsync();
        resuelto.Should().BeTrue();
    }

    // ── Apoyo ──

    private sealed record Escenario(
        ServiceProvider Sp,
        ProgramaId Programa,
        CicloId Ciclo,
        UsuarioId Coordinador,
        UsuarioId Jefatura,
        Guid CasoId,
        PostulacionId Seleccionada,
        PostulacionId EsperaPrimera,
        PostulacionId EsperaSegunda);

    private async Task<Result<RankingDto>> Resolver(
        Escenario escenario,
        UsuarioId usuario,
        string rol,
        IReadOnlyCollection<ProgramaId> programas,
        string justificacion = "Acta 23")
    {
        await using var alcance = escenario.Sp.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
            .EstablecerUsuario(usuario, rol, programas, tiene2FA: true);
        return await alcance.ServiceProvider.GetRequiredService<ISender>().Send(new ResolverCasoLimite(
            escenario.Programa.Valor,
            escenario.Ciclo.Valor,
            escenario.CasoId,
            [new SeleccionDelCasoLimiteSolicitada(escenario.Seleccionada.Valor, justificacion)],
            [escenario.EsperaPrimera.Valor, escenario.EsperaSegunda.Valor],
            null));
    }

    private async Task<Escenario> PrepararEmpate()
    {
        var programa = ProgramaId.Nuevo();
        var ciclo = _bd.Ciclo(programa, Apertura);
        var sp = _bd.CrearServicios(s =>
        {
            s.RemoveAll<ICatalogoDeCiclos>();
            s.AddSingleton(_bd.Catalogo);
        });
        var coord = UsuarioId.Nuevo();
        var jefatura = UsuarioId.Nuevo();
        var luis = UsuarioId.Nuevo();
        CriterioId merito;

        await using (var alcance = sp.CreateAsyncScope())
        {
            alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
                .EstablecerUsuario(coord, "Coordinador", [programa], tiene2FA: true);
            var ahora = DateTimeOffset.UtcNow;
            var comite = ComiteEvaluador.Conformar(programa);
            comite.AgregarMiembro(new MiembroCandidato(jefatura, "Ana Jefatura", TipoDeMiembro.Interno), ahora);
            comite.AgregarMiembro(new MiembroCandidato(luis, "Luis Gómez", TipoDeMiembro.Externo), ahora);
            comite.DesignarJefatura(jefatura, ahora).EsExito.Should().BeTrue();
            alcance.ServiceProvider.GetRequiredService<IComiteEvaluadorRepository>().Agregar(comite);

            var c = CicloDeEvaluacion.Abrir(ciclo, programa, Apertura);
            c.GuardarRubrica(new DefinicionDeRubrica(
                [new DefinicionDeCriterio("Mérito", "Desc", 100m, 0m, 10m)], 20m, null), ahora);
            c.RegistrarAsignacion(FechaLimite.Crear(ahora.AddDays(15), ahora).Valor, ahora);
            merito = c.Rubrica.Criterios[0].Id;
            alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().Agregar(c);
            await Confirmar(alcance.ServiceProvider);
        }

        await RegistrarYEvaluar(sp, programa, ciclo, coord, jefatura, luis, merito, "Previo", 8.5m);
        await RegistrarYEvaluar(sp, programa, ciclo, coord, jefatura, luis, merito, "E1", 7.85m);
        await RegistrarYEvaluar(sp, programa, ciclo, coord, jefatura, luis, merito, "E2", 7.85m);
        await RegistrarYEvaluar(sp, programa, ciclo, coord, jefatura, luis, merito, "E3", 7.85m);

        await using (var alcance = sp.CreateAsyncScope())
        {
            alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
                .EstablecerUsuario(coord, "Coordinador", [programa], tiene2FA: true);
            (await alcance.ServiceProvider.GetRequiredService<ISender>()
                .Send(new CerrarPeriodoDeRevision(programa.Valor, ciclo.Valor))).EsExito.Should().BeTrue();
        }

        _bd.Condiciones.Registrar(ciclo, cupo: 2, presupuesto: 10000m, montoPorDefecto: 1000m);

        RankingDto ranking;
        await using (var alcance = sp.CreateAsyncScope())
        {
            alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
                .EstablecerUsuario(coord, "Coordinador", [programa], tiene2FA: true);
            var consolidado = await alcance.ServiceProvider.GetRequiredService<ISender>()
                .Send(new ConsolidarEvaluaciones(programa.Valor, ciclo.Valor));
            consolidado.EsExito.Should().BeTrue();
            ranking = consolidado.Valor;
        }

        var caso = ranking.CasosLimite.Single(c => c.Tipo == "Empate");
        var involucradas = caso.PostulacionesInvolucradas;
        involucradas.Should().HaveCount(3);
        var seleccionada = involucradas[1];
        var esperaPrimera = involucradas[0];
        var esperaSegunda = involucradas[2];

        // Posición previa de la seleccionada: dentro del corte tras resolver debe quedar en la 2.
        ranking.Posiciones.Single(p => p.PostulacionId == seleccionada).Posicion.Should().Be(3);

        return new Escenario(sp, programa, ciclo, coord, jefatura, caso.CasoLimiteId,
            new PostulacionId(seleccionada), new PostulacionId(esperaPrimera), new PostulacionId(esperaSegunda));
    }

    private async Task RegistrarYEvaluar(
        ServiceProvider sp, ProgramaId programa, CicloId ciclo, UsuarioId coord, UsuarioId jefatura,
        UsuarioId luis, CriterioId merito, string nombre, decimal nota)
    {
        var post = _bd.Postulaciones.Registrar(ciclo, programa, nombre: nombre);
        var ahora = DateTimeOffset.UtcNow;
        var lim = FechaLimite.Crear(ahora.AddDays(15), ahora).Valor;
        var eJefatura = Evaluacion.Asignar(
            ciclo, programa, post.PostulacionId, post.PostulanteId, jefatura, lim, ahora);
        var eLuis = Evaluacion.Asignar(
            ciclo, programa, post.PostulacionId, post.PostulanteId, luis, lim, ahora);

        await using (var alcance = sp.CreateAsyncScope())
        {
            alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
                .EstablecerUsuario(coord, "Coordinador", [programa], tiene2FA: true);
            var repo = alcance.ServiceProvider.GetRequiredService<IEvaluacionRepository>();
            repo.Agregar(eJefatura);
            repo.Agregar(eLuis);
            await Confirmar(alcance.ServiceProvider);
        }

        foreach (var (evaluacionId, usuario) in new[] { (eJefatura.Id, jefatura), (eLuis.Id, luis) })
        {
            await using var declarar = sp.ComoEvaluador(usuario);
            (await declarar.ServiceProvider.GetRequiredService<ISender>()
                .Send(new DeclararSinConflicto(evaluacionId.Valor))).EsExito.Should().BeTrue();
            await using var enviar = sp.ComoEvaluador(usuario);
            (await enviar.ServiceProvider.GetRequiredService<ISender>()
                .Send(new EnviarEvaluacion(evaluacionId.Valor,
                    [new NotaSolicitada(merito.Valor, nota, "Ok")]))).EsExito.Should().BeTrue();
        }
    }

    private static async Task Confirmar(IServiceProvider sp)
    {
        var unidad = sp.GetRequiredService<IUnidadDeTrabajo>();
        await using var transaccion = await unidad.IniciarTransaccionAsync();
        await unidad.ConfirmarAsync();
        await transaccion.CompletarAsync();
    }

    private sealed record Columna(string IsNullable, string Tipo);

    private static async Task<Dictionary<string, Columna>> ColumnasDeCasoLimite(EvaluacionDbContext db)
    {
        var resultado = new Dictionary<string, Columna>();
        var conexion = db.Database.GetDbConnection();
        await conexion.OpenAsync();
        await using var comando = conexion.CreateCommand();
        comando.CommandText = """
            SELECT column_name, is_nullable, data_type
            FROM information_schema.columns
            WHERE table_schema = 'evaluacion' AND table_name = 'caso_limite'
            """;
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
            resultado[lector.GetString(0)] = new Columna(lector.GetString(1), lector.GetString(2));
        await conexion.CloseAsync();
        return resultado;
    }

    private sealed record FilaCasoLimite(
        string? Seleccionadas, string? Justificaciones, string? JustificacionGeneral,
        string? DecisorRol, bool ResueltoEn);

    private sealed record FilaPosicion(Guid PostulacionId, int Posicion, string Ubicacion);

    private sealed record FilaLineaDeCorte(int Ultima, int CupoUsado, decimal Presupuesto);
}
