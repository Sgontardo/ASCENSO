using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.ListasDeEspera;
using Ascenso.Evaluacion.Application.ListasDeEspera.Integracion;
using Ascenso.Evaluacion.Application.Rankings.Emitir;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Contexto;
using Ascenso.Evaluacion.Infrastructure.Mensajeria;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Evaluacion.Integration.Tests.Persistencia;

/// <summary>
/// HU-24 contra PostgreSQL real: migración aditiva de <c>lista_de_espera</c> y <c>entrada_de_lista_de_espera</c>,
/// conformación atómica al emitir, persistencia de propuestas y retiros, alternativas FA-1/FA-2, rollback, outbox,
/// idempotencia y serialización por ciclo bajo concurrencia (CA-24.1 a CA-24.6, FA-1 a FA-5, RD-102 a RD-107).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class ListaDeEsperaPersistenciaTests
{
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Vigencia = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30));
    private readonly BaseDeDatosFixture _bd;

    public ListaDeEsperaPersistenciaTests(BaseDeDatosFixture bd) => _bd = bd;

    // ── Migración aditiva ──

    [Fact]
    public async Task Migracion_Hu24ListaDeEspera_CreaAmbasTablasConSusColumnasEIndices()
    {
        await using var servicios = _bd.CrearServicios();
        await using var alcance = servicios.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();

        var lista = await Columnas(db, "lista_de_espera");
        lista.Should().ContainKeys(
            "ciclo_id", "programa_id", "vigencia_hasta", "esta_cerrada", "conformada_en", "cerrada_en");
        var entradas = await Columnas(db, "entrada_de_lista_de_espera");
        entradas.Should().ContainKeys(
            "ciclo_id", "postulacion_id", "postulante_id", "nombre_del_postulante", "posicion",
            "puntaje_consolidado", "monto_estimado", "estado", "propuesta_en", "monto_liberado_propuesta",
            "llamada_en");
        entradas["propuesta_en"].IsNullable.Should().Be("YES");
        entradas["monto_liberado_propuesta"].IsNullable.Should().Be("YES");
        entradas["llamada_en"].IsNullable.Should().Be("YES");

        var indices = await Indices(db);
        indices.Should().Contain(i => i.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase)
                                      && i.Contains("ciclo_id, posicion", StringComparison.Ordinal));
        indices.Should().Contain(i => i.Contains("esta_cerrada", StringComparison.Ordinal)
                                      && i.Contains("vigencia_hasta", StringComparison.Ordinal));
    }

    // ── Conformación atómica y bitácora/outbox ──

    [Fact]
    public async Task CA_24_1_Y_CA_24_6_EmitirRanking_PersisteLaListaConPosicionesYLaBitacoraYOutboxAtomicos()
    {
        var escenario = await PrepararEmitido(
            cupo: 10,
            ("P1", 1000m, 90m), ("P2", 1000m, 89m), ("P3", 1000m, 88m), ("P4", 1000m, 87m),
            ("P5", 1000m, 86m), ("P6", 1000m, 85m), ("P7", 1000m, 84m), ("P8", 1000m, 83m),
            ("P9", 1000m, 82m), ("P10", 1000m, 81m), ("P11", 700m, 80m), ("P12", 700m, 79m),
            ("P13", 700m, 78m), ("P14", 700m, 77m), ("P15", 700m, 76m), ("P16", 700m, 75m));
        await using var _ = escenario.Sp;

        await using var alcance = escenario.Sp.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();

        var lista = await db.ListasDeEspera.AsNoTracking()
            .Include(l => l.Entradas)
            .SingleAsync(l => l.CicloId == escenario.Ciclo);
        lista.Entradas.Should().HaveCount(6);
        lista.Entradas.OrderBy(e => e.Posicion).Select(e => e.Posicion).Should().Equal(1, 2, 3, 4, 5, 6);
        lista.Entradas.Should().OnlyContain(e => e.Estado == EstadoDeEntradaEnListaDeEspera.EnEspera);
        lista.Vigencia.Hasta.Should().Be(Vigencia);

        // CA-24.2: el estado de las postulaciones En evaluación no cambió.
        var postulaciones = await _bd.Postulaciones.ObtenerEnEvaluacion(escenario.Ciclo);
        postulaciones.Should().HaveCount(16);

        // CA-24.6: el evento lleva cada posición y la vigencia, en bitácora y outbox.
        var registro = await db.Bitacora.AsNoTracking().SingleAsync(b =>
            b.ProgramaId == escenario.Programa.Valor && b.Evento == nameof(ListaDeEsperaConformada));
        var serializador = new SerializadorDeEventos();
        var evento = (ListaDeEsperaConformada)serializador.Deserializar(registro.Evento, registro.Datos);
        evento.VigenciaHasta.Should().Be(Vigencia);
        evento.Entradas.Should().HaveCount(6);
        evento.Entradas.Select(e => e.Posicion).Should().Equal(1, 2, 3, 4, 5, 6);
        evento.Entradas.Should().OnlyContain(e => e.MontoEstimado == 700m && e.PuntajeConsolidado > 0m);

        var mensaje = await db.Outbox.AsNoTracking().SingleAsync(o => o.Id == registro.EventoId);
        mensaje.Tipo.Should().Be(nameof(ListaDeEsperaConformada));
    }

    // ── Postulación intacta (CA-24.2) ──

    [Fact]
    public async Task CA_24_2_TrasLaConformacion_LaPostulacionSigueEnEvaluacionSinEventosHaciaPostulaciones()
    {
        var escenario = await PrepararEmitido(1, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        await using var _ = escenario.Sp;

        var postulaciones = await _bd.Postulaciones.ObtenerEnEvaluacion(escenario.Ciclo);
        postulaciones.Should().HaveCount(2);
        postulaciones.Select(p => p.NombreDelPostulante).Should().BeEquivalentTo(new[] { "Ana", "Luis" });

        await using var alcance = escenario.Sp.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var tipos = await db.Outbox.AsNoTracking()
            .Where(o => db.Bitacora.Any(b => b.EventoId == o.Id && b.ProgramaId == escenario.Programa.Valor))
            .Select(o => o.Tipo)
            .ToListAsync();
        tipos.Should().Contain(nameof(ListaDeEsperaConformada));
        tipos.Should().NotContain(t =>
            t.Contains("Postulacion", StringComparison.Ordinal) && t != nameof(ListaDeEsperaConformada));
    }

    // ── Propuesta, retiro y alternativas FA-1/FA-2 ──
    [Fact]
    public async Task CA_24_3_Y_RD_104_PersistenPropuestaYLlamadaConservandoPosiciones()
    {
        var escenario = await PrepararEmitido(1,
            ("Ana", 1000m, 95m), ("Luis", 1000m, 85m), ("Carla", 700m, 75m), ("Pedro", 500m, 65m));
        await using var _ = escenario.Sp;

        var propuesto = await Enviar(escenario, new ProponerSiguienteAlLiberarseCupo(
            Guid.NewGuid(), escenario.Ciclo.Valor, 800m, MotivoDeLiberacionDeCupo.OfertaExpirada));
        propuesto.EsExito.Should().BeTrue();

        await using (var alcance = escenario.Sp.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            var entradas = await EntradasDe(db, escenario.Ciclo);
            entradas.Should().HaveCount(3);
            entradas.Single(e => e.Posicion == 1).Estado.Should().Be("EnEspera");
            entradas.Single(e => e.Posicion == 2).Estado.Should().Be("Propuesta");
            entradas.Single(e => e.Posicion == 2).MontoLiberadoPropuesta.Should().Be(800m);
            entradas.Select(e => e.Posicion).Should().Equal(1, 2, 3);

            // Ida y vuelta por EF Core del monto liberado y la fecha de propuesta opcionales.
            var recargada = await db.ListasDeEspera.AsNoTracking().Include(l => l.Entradas)
                .SingleAsync(l => l.CicloId == escenario.Ciclo);
            var propuesta = recargada.Entradas.Single(e => e.Posicion == 2);
            propuesta.Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.Propuesta);
            propuesta.PropuestaEn.Should().NotBeNull();
            propuesta.MontoLiberadoPropuesta!.Valor.Should().Be(800m);
        }

        var segunda = escenario.Lista.Entradas.Single(e => e.Posicion == 2);
        var retiro = await Enviar(escenario, new RetirarDeListaDeEsperaAlEmitirOferta(
            Guid.NewGuid(), escenario.Ciclo.Valor, segunda.PostulacionId.Valor));
        retiro.EsExito.Should().BeTrue();
        retiro.Valor.Retirada.Should().BeTrue();

        await using (var alcance = escenario.Sp.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            var entradas = await EntradasDe(db, escenario.Ciclo);
            entradas.Single(e => e.Posicion == 2).Estado.Should().Be("Llamada");
            entradas.Single(e => e.Posicion == 2).LlamadaEn.Should().NotBeNull();
            entradas.Single(e => e.Posicion == 1).Estado.Should().Be("EnEspera");
            entradas.Single(e => e.Posicion == 3).Estado.Should().Be("EnEspera");

            // Ida y vuelta por EF Core de la fecha de llamada opcional.
            var recargada = await db.ListasDeEspera.AsNoTracking().Include(l => l.Entradas)
                .SingleAsync(l => l.CicloId == escenario.Ciclo);
            var llamada = recargada.Entradas.Single(e => e.Posicion == 2);
            llamada.Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.Llamada);
            llamada.LlamadaEn.Should().NotBeNull();
            llamada.MontoLiberadoPropuesta!.Valor.Should().Be(800m);
        }
    }

    [Fact]
    public async Task FA_1_PersisteCupoReintegradoPorListaVaciaEnBitacoraYOutbox()
    {
        var escenario = await PrepararEmitido(2, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        await using var _ = escenario.Sp;

        var resultado = await Enviar(escenario, new ProponerSiguienteAlLiberarseCupo(
            Guid.NewGuid(), escenario.Ciclo.Valor, 1000m, MotivoDeLiberacionDeCupo.BecaRevocada));

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Resultado.Should().Be("ListaVacia");

        await using var alcance = escenario.Sp.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var registro = await db.Bitacora.AsNoTracking().SingleAsync(b =>
            b.ProgramaId == escenario.Programa.Valor && b.Evento == nameof(CupoReintegradoPorListaVacia));
        var evento = (CupoReintegradoPorListaVacia)new SerializadorDeEventos()
            .Deserializar(registro.Evento, registro.Datos);
        evento.MontoLiberado.Should().Be(1000m);
        evento.Motivo.Should().Be(MotivoDeLiberacionDeCupo.BecaRevocada);
        (await db.Outbox.AsNoTracking().AnyAsync(o => o.Id == registro.EventoId)).Should().BeTrue();
    }

    [Fact]
    public async Task FA_2_PersistePresupuestoLiberadoInsuficienteConAmbosMontos()
    {
        var escenario = await PrepararEmitido(1, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        await using var _ = escenario.Sp;

        var resultado = await Enviar(escenario, new ProponerSiguienteAlLiberarseCupo(
            Guid.NewGuid(), escenario.Ciclo.Valor, 800m, MotivoDeLiberacionDeCupo.OfertaRechazada));

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Resultado.Should().Be("PresupuestoInsuficiente");

        await using var alcance = escenario.Sp.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var registro = await db.Bitacora.AsNoTracking().SingleAsync(b =>
            b.ProgramaId == escenario.Programa.Valor
            && b.Evento == nameof(PresupuestoLiberadoInsuficienteParaListaDeEspera));
        var evento = (PresupuestoLiberadoInsuficienteParaListaDeEspera)new SerializadorDeEventos()
            .Deserializar(registro.Evento, registro.Datos);
        evento.MontoLiberado.Should().Be(800m);
        evento.MontoDeLaPrimera.Should().Be(1000m);
        evento.PrimeraPostulacionId.Should().Be(escenario.Lista.Entradas.Single().PostulacionId);
    }

    // ── Rollback, outbox e idempotencia ──

    [Fact]
    public async Task Rollback_SiFallaLaBitacora_LaEntradaSigueEnEsperaYSinEventos()
    {
        var escenario = await PrepararEmitido(1, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        await using var _ = escenario.Sp;

        await using (var alcance = escenario.Sp.CreateAsyncScope())
        {
            alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().EstablecerUsuario(
                UsuarioId.Nuevo(), "Coordinador", [escenario.Programa], tiene2FA: true,
                correlacion: new string('x', 101));
            var enviar = () => alcance.ServiceProvider.GetRequiredService<ISender>()
                .Send(new ProponerSiguienteAlLiberarseCupo(
                    Guid.NewGuid(), escenario.Ciclo.Valor, 1000m, MotivoDeLiberacionDeCupo.OfertaExpirada));
            await enviar.Should().ThrowAsync<DbUpdateException>();
        }

        await using var consulta = escenario.Sp.CreateAsyncScope();
        var db = consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        (await EntradasDe(db, escenario.Ciclo)).Single().Estado.Should().Be("EnEspera");
        (await db.Bitacora.AsNoTracking().AnyAsync(b =>
            b.ProgramaId == escenario.Programa.Valor && b.Evento == nameof(PostulanteDeListaDeEsperaPropuesto)))
            .Should().BeFalse();
    }

    [Fact]
    public async Task FalloDelDespachadorDeOutbox_NoRevierteLaConformacionDeLaLista()
    {
        var publicador = Substitute.For<IPublicadorDeIntegracion>();
        publicador.Publicar(default!, default).ThrowsAsyncForAnyArgs(new HttpRequestException("Área 6 no responde"));
        var escenario = await PrepararEmitido(
            s =>
            {
                s.RemoveAll<IPublicadorDeIntegracion>();
                s.AddSingleton(publicador);
            },
            cupo: 1, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        await using var _ = escenario.Sp;

        Guid eventoId;
        await using (var alcance = escenario.Sp.CreateAsyncScope())
        {
            var dbBitacora = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            eventoId = await dbBitacora.Bitacora.AsNoTracking()
                .Where(b => b.ProgramaId == escenario.Programa.Valor && b.Evento == nameof(ListaDeEsperaConformada))
                .Select(b => b.EventoId)
                .SingleAsync();
        }

        var exito = await escenario.Sp.GetRequiredService<DespachadorDeOutbox>().ProcesarAsync(eventoId);

        exito.Should().BeFalse();
        await using var consulta = escenario.Sp.CreateAsyncScope();
        var db = consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        (await db.ListasDeEspera.AsNoTracking().AnyAsync(l => l.CicloId == escenario.Ciclo))
            .Should().BeTrue("el fallo del outbox no revierte la transacción confirmada");
        var mensaje = await db.Outbox.AsNoTracking().SingleAsync(o => o.Id == eventoId);
        mensaje.ProcesadoEn.Should().BeNull();
        mensaje.Intentos.Should().Be(1);
        mensaje.UltimoError.Should().Contain("Área 6 no responde");
    }

    [Fact]
    public async Task RD_106_EventoDuplicado_NoProponeUnaSegundaPostulacionNiDuplicaRegistros()
    {
        var escenario = await PrepararEmitido(1,
            ("Ana", 1000m, 95m), ("Luis", 1000m, 85m), ("Carla", 1000m, 75m));
        await using var _ = escenario.Sp;
        var eventoId = Guid.NewGuid();
        var comando = new ProponerSiguienteAlLiberarseCupo(
            eventoId, escenario.Ciclo.Valor, 1000m, MotivoDeLiberacionDeCupo.OfertaExpirada);

        var primera = await Enviar(escenario, comando);
        var segunda = await Enviar(escenario, comando);

        primera.EsExito.Should().BeTrue();
        segunda.EsExito.Should().BeTrue();
        segunda.Valor.YaProcesado.Should().BeTrue();

        await using var alcance = escenario.Sp.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var entradas = await EntradasDe(db, escenario.Ciclo);
        entradas.Count(e => e.Estado == "Propuesta").Should().Be(1);
        (await db.Bitacora.AsNoTracking().CountAsync(b =>
            b.ProgramaId == escenario.Programa.Valor && b.Evento == nameof(PostulanteDeListaDeEsperaPropuesto)))
            .Should().Be(1);
        (await db.EventosProcesados.AsNoTracking().CountAsync(p => p.EventoId == eventoId)).Should().Be(1);
    }

    [Fact]
    public async Task RD_106_DosEntregasConcurrentesDelMismoEvento_RespondenIdempotenteYProponenUnaSolaVez()
    {
        var escenario = await PrepararEmitido(1,
            ("Ana", 1000m, 95m), ("Luis", 1000m, 85m), ("Carla", 1000m, 75m));
        await using var _ = escenario.Sp;
        var comando = new ProponerSiguienteAlLiberarseCupo(
            Guid.NewGuid(), escenario.Ciclo.Valor, 1000m, MotivoDeLiberacionDeCupo.OfertaExpirada);

        var respuestas = await Task.WhenAll(Enviar(escenario, comando), Enviar(escenario, comando));

        respuestas.Should().OnlyContain(r => r.EsExito, "el mismo EventoId debe ser idempotente incluso en paralelo");
        respuestas.Count(r => !r.Valor.YaProcesado).Should().Be(1, "solo una entrega ejecuta la propuesta");

        await using var alcance = escenario.Sp.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var entradas = await EntradasDe(db, escenario.Ciclo);
        entradas.Count(e => e.Estado == "Propuesta").Should().Be(1);
        (await db.Bitacora.AsNoTracking().CountAsync(b =>
            b.ProgramaId == escenario.Programa.Valor && b.Evento == nameof(PostulanteDeListaDeEsperaPropuesto)))
            .Should().Be(1);
        (await db.EventosProcesados.AsNoTracking().CountAsync(p => p.EventoId == comando.EventoId))
            .Should().Be(1);
    }

    // ── Concurrencia (RD-106) ──

    [Fact]
    public async Task RD_106_DosLiberacionesSimultaneas_ProponenPostulacionesDistintas()
    {
        var escenario = await PrepararEmitido(1, ("Ana", 1000m, 95m), ("Luis", 1000m, 85m), ("Carla", 1000m, 75m));
        await using var _ = escenario.Sp;

        var respuestas = await Task.WhenAll(
            Enviar(escenario, new ProponerSiguienteAlLiberarseCupo(
                Guid.NewGuid(), escenario.Ciclo.Valor, 1000m, MotivoDeLiberacionDeCupo.OfertaExpirada)),
            Enviar(escenario, new ProponerSiguienteAlLiberarseCupo(
                Guid.NewGuid(), escenario.Ciclo.Valor, 1000m, MotivoDeLiberacionDeCupo.BecaRevocada)));

        respuestas.Should().OnlyContain(r => r.EsExito);
        respuestas.Select(r => r.Valor.Resultado).Should().OnlyContain(r => r == "PropuestaEmitida");
        respuestas.Select(r => r.Valor.Posicion).Should().BeEquivalentTo(new int?[] { 1, 2 });

        await using var alcance = escenario.Sp.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var entradas = await EntradasDe(db, escenario.Ciclo);
        entradas.Count(e => e.Estado == "Propuesta").Should().Be(2);
        (await db.Bitacora.AsNoTracking().CountAsync(b =>
            b.ProgramaId == escenario.Programa.Valor && b.Evento == nameof(PostulanteDeListaDeEsperaPropuesto)))
            .Should().Be(2);
    }

    // ── Apoyo ──

    private sealed record Escenario(
        ServiceProvider Sp,
        ProgramaId Programa,
        CicloId Ciclo,
        UsuarioId Coordinador,
        ListaDeEspera Lista);

    private Task<Escenario> PrepararEmitido(
        int cupo, params (string Nombre, decimal Monto, decimal Puntaje)[] datos) =>
        PrepararEmitido(null, cupo, datos);

    /// <summary>Ciclo cerrado, ranking persistido y emitido; el resultado incluye la lista ya conformada.</summary>
    private async Task<Escenario> PrepararEmitido(
        Action<IServiceCollection>? ajustes,
        int cupo,
        params (string Nombre, decimal Monto, decimal Puntaje)[] datos)
    {
        var programa = ProgramaId.Nuevo();
        var cicloId = _bd.Ciclo(programa, Apertura);
        var coordinador = UsuarioId.Nuevo();
        var sp = _bd.CrearServicios(s =>
        {
            s.RemoveAll<ICatalogoDeCiclos>();
            s.AddSingleton(_bd.Catalogo);
            ajustes?.Invoke(s);
        });
        var ahora = DateTimeOffset.UtcNow;

        var ciclo = CicloDeEvaluacion.Abrir(cicloId, programa, Apertura);
        var posts = new List<PostulacionAConsolidar>();
        foreach (var (nombre, monto, puntaje) in datos)
        {
            var post = _bd.Postulaciones.Registrar(cicloId, programa, nombre: nombre);
            posts.Add(new PostulacionAConsolidar(
                post.PostulacionId, post.PostulanteId, nombre, post.RecibidaEn,
                Dinero.Crear(monto).Valor, [Puntaje.Crear(puntaje).Valor]));
        }

        await using (var alcance = sp.ComoCoordinador(programa))
        {
            ciclo.GuardarRubrica(new DefinicionDeRubrica(
                [new DefinicionDeCriterio("Mérito", "Desc", 100m, 0m, 10m)], 20m, null), ahora);
            ciclo.RegistrarAsignacion(FechaLimite.Crear(ahora.AddDays(15), ahora).Valor, ahora);
            ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, coordinador, ahora);
            ciclo.LimpiarEventos();
            alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().Agregar(ciclo);
            await Confirmar(alcance.ServiceProvider);
        }

        var presupuesto = Dinero.Sumar(posts.Select(p => p.MontoEstimado)).Sumar(Dinero.Crear(1000m).Valor);
        var ranking = Ranking.Consolidar(ciclo, posts,
            new CondicionesDeOtorgamiento(cupo, presupuesto),
            new ServicioDeConsolidacion(), new PoliticaDeLineaDeCorte(), ahora).Valor;
        ranking.LimpiarEventos();

        await using (var alcance = sp.ComoCoordinador(programa))
        {
            alcance.ServiceProvider.GetRequiredService<IRankingRepository>().Agregar(ranking);
            await Confirmar(alcance.ServiceProvider);
        }

        await using (var alcance = sp.ComoCoordinador(programa))
        {
            var emitido = await alcance.ServiceProvider.GetRequiredService<ISender>()
                .Send(new EmitirRanking(programa.Valor, cicloId.Valor, Vigencia));
            emitido.EsExito.Should().BeTrue(
                $"la emisión debía funcionar; error: {emitido.Error.Codigo} - {emitido.Error.Descripcion}");
        }

        await using var consulta = sp.CreateAsyncScope();
        var lista = await consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>()
            .ListasDeEspera.AsNoTracking().Include(l => l.Entradas).SingleAsync(l => l.CicloId == cicloId);

        return new Escenario(sp, programa, cicloId, coordinador, lista);
    }

    private static async Task<Result<T>> Enviar<T>(Escenario escenario, IRequest<Result<T>> comando)
    {
        await using var alcance = escenario.Sp.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
            .EstablecerUsuario(escenario.Coordinador, "Coordinador", [escenario.Programa], tiene2FA: true);
        return await alcance.ServiceProvider.GetRequiredService<ISender>().Send(comando);
    }

    private static async Task Confirmar(IServiceProvider sp)
    {
        var unidad = sp.GetRequiredService<IUnidadDeTrabajo>();
        await using var transaccion = await unidad.IniciarTransaccionAsync();
        await unidad.ConfirmarAsync();
        await transaccion.CompletarAsync();
    }

    private sealed record Columna(string IsNullable, string Tipo);

    private static async Task<Dictionary<string, Columna>> Columnas(EvaluacionDbContext db, string tabla)
    {
        var resultado = new Dictionary<string, Columna>();
        var conexion = db.Database.GetDbConnection();
        await conexion.OpenAsync();
        await using var comando = conexion.CreateCommand();
        comando.CommandText = $"""
            SELECT column_name, is_nullable, data_type
            FROM information_schema.columns
            WHERE table_schema = 'evaluacion' AND table_name = '{tabla}'
            """;
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
            resultado[lector.GetString(0)] = new Columna(lector.GetString(1), lector.GetString(2));
        await conexion.CloseAsync();
        return resultado;
    }

    private static async Task<List<string>> Indices(EvaluacionDbContext db)
    {
        var resultado = new List<string>();
        var conexion = db.Database.GetDbConnection();
        await conexion.OpenAsync();
        await using var comando = conexion.CreateCommand();
        comando.CommandText = """
            SELECT indexdef FROM pg_indexes
            WHERE schemaname = 'evaluacion'
              AND tablename IN ('lista_de_espera', 'entrada_de_lista_de_espera')
            """;
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
            resultado.Add(lector.GetString(0));
        await conexion.CloseAsync();
        return resultado;
    }

    private sealed record FilaEntrada(
        Guid PostulacionId, int Posicion, string Estado, DateTimeOffset? PropuestaEn,
        decimal? MontoLiberadoPropuesta, DateTimeOffset? LlamadaEn);

    private static async Task<List<FilaEntrada>> EntradasDe(EvaluacionDbContext db, CicloId cicloId) =>
        await db.Database.SqlQueryRaw<FilaEntrada>("""
            SELECT postulacion_id AS "postulacion_id",
                   posicion AS "posicion",
                   estado AS "estado",
                   propuesta_en AS "propuesta_en",
                   monto_liberado_propuesta AS "monto_liberado_propuesta",
                   llamada_en AS "llamada_en"
            FROM evaluacion.entrada_de_lista_de_espera
            WHERE ciclo_id = {0}
            ORDER BY posicion
            """, cicloId.Valor).ToListAsync();
}
