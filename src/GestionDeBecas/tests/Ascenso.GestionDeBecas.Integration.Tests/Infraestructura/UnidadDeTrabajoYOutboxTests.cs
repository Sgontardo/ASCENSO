using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Otorgamiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;

[Collection(ColeccionPostgres.Nombre)]
public class UnidadDeTrabajoYOutboxTests(PostgresFixture postgres)
{
    private static readonly JsonSerializerOptions JsonWeb = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task EmitirSeleccionada_SinEnsayo_RecuperaLaCartaSinRepetirLaReserva()
    {
        var ambiente = Substitute.For<IHostEnvironment>();
        ambiente.EnvironmentName = Environments.Production;
        var programa = Guid.NewGuid();
        var postulacion = Guid.NewGuid();
        var titular = Guid.NewGuid();
        var actor = Guid.NewGuid();
        var oferta = Guid.Empty;
        var reservas = 0;
        var cartas = 0;
        using var http = new HttpCapturadorHandler(async (req, ct) =>
        {
            HttpResponseMessage Ok(object valor) => new(HttpStatusCode.OK) { Content = JsonContent.Create(valor) };
            if (req.RequestUri!.Host == "keycloak.test") return Ok(new { access_token = "prueba" });
            req.Headers.Authorization?.ToString().Should().Be("Bearer prueba");
            var ruta = req.RequestUri.AbsolutePath;
            if (ruta == $"/internos/otorgamiento/programas/{programa}/postulaciones/{postulacion}/preparacion")
                return Ok(new
                {
                    cicloId = Guid.NewGuid(), postulanteId = titular, universidadId = Guid.NewGuid(),
                    carreraId = Guid.NewGuid(), periodoAcademicoId = Guid.NewGuid(), origen = "Ranking",
                    tipoDeCobertura = "MontoFijo", monto = 500m, permiteAcumulacion = false, diasParaResponder = 5,
                    duracionEnPeriodos = 2, exigeCompromiso = true,
                    carta = new DatosDeCartaDeEnsayo("Persona", "V-12345678", "Beca", "Universidad", "Carrera", "Monto fijo", [])
                });
            if (ruta == $"/api/programas/{programa}/reservas")
            {
                reservas++;
                oferta = (await req.Content!.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("origenId").GetGuid();
                return Ok(new { reservaId = Guid.NewGuid() });
            }
            ruta.Should().Be($"/internos/otorgamiento/programas/{programa}/cartas/{oferta}/gestion");
            if (req.Method == HttpMethod.Get) return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2]) };
            req.Method.Should().Be(HttpMethod.Put);
            if (++cartas == 1) return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            return Ok(new { ruta = $"cartas/gestion/{programa}/{oferta}.pdf", tamano = 2 });
        });
        await using var baseDatos = await postgres.CrearBaseMigradaAsync(services =>
        {
            services.AddSingleton(ambiente);
            services.AddHttpClient(EmisionDeEnsayo.ClienteHttp).ConfigurePrimaryHttpMessageHandler(() => http);
        }, new Dictionary<string, string?>
        {
            ["Otorgamiento:EscritorHabilitado"] = "true",
            ["GESTION_BECAS_PRESUPUESTO_URL"] = "https://programas.test",
            ["GESTION_BECAS_PRESUPUESTO_CLIENT_ID"] = "gestion",
            ["GESTION_BECAS_PRESUPUESTO_CLIENT_SECRET"] = Guid.NewGuid().ToString("N"),
            ["KEYCLOAK_URL"] = "https://keycloak.test"
        });
        await using var scope = baseDatos.CrearScope();
        var servicio = scope.ServiceProvider.GetRequiredService<EmisionDeEnsayo>();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            servicio.EmitirSeleccionadaAsync(programa, postulacion, actor, "Direccion", default));
        (await db.OutboxMensajes.AnyAsync()).Should().BeFalse();
        await servicio.RecuperarPendientesAsync(default);
        reservas.Should().Be(1);
        cartas.Should().Be(2);
        var registrada = await new ConsultasDeOtorgamiento(db).OfertaAsync(oferta, titular, default);
        registrada.Should().NotBeNull();
        (await servicio.LeerCartaAsync(registrada!, default)).Should().Equal(1, 2);
        (await db.Bitacora.SingleAsync()).ActorRol.Should().Be("Direccion");
        (await db.OutboxMensajes.SingleAsync()).Origen.Should().Be(EmisionDeEnsayo.OrigenBandeja);
        await db.OutboxMensajes.ExecuteUpdateAsync(m => m.SetProperty(x => x.Intentos, 1));
        (await servicio.RevertirAsync(oferta, default))!.Estado.Should().Be("Emitida");
        (await new ConsultasDeOtorgamiento(db).OfertaAsync(oferta, titular, default)).Should().NotBeNull();
    }

    [Fact]
    public async Task Despachar_OfertaDefinitiva_EntregaSoloLaPublicaAProgramasConJwt()
    {
        const string destino = "https://programas.test/internos/eventos";
        var id = Guid.NewGuid();
        var entregas = new List<Guid>();
        using var http = new HttpCapturadorHandler(async (req, ct) =>
        {
            if (req.RequestUri!.Host == "keycloak.test")
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"access_token":"jwt-prueba"}""") };
            req.RequestUri.AbsoluteUri.Should().Be(destino);
            req.Headers.Authorization?.ToString().Should().Be("Bearer jwt-prueba");
            entregas.Add(JsonSerializer.Deserialize<SobreDeEvento>(await req.Content!.ReadAsStringAsync(ct), JsonWeb)!.EventoId);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        await using var baseDatos = await postgres.CrearBaseMigradaAsync(
            sobrescribirServicios: s => s.AddHttpClient(DespachadorDeOutbox.NombreHttpClientProgramas)
                .ConfigurePrimaryHttpMessageHandler(() => http),
            configuracionExtra: new Dictionary<string, string?>
            {
                ["Otorgamiento:EscritorHabilitado"] = "true",
                ["GESTION_BECAS_PROGRAMAS_EVENTOS_URL"] = destino,
                ["GESTION_BECAS_PROGRAMAS_CLIENT_ID"] = "gestion",
                ["GESTION_BECAS_PROGRAMAS_CLIENT_SECRET"] = Guid.NewGuid().ToString("N"),
                ["KEYCLOAK_REALM"] = "ascenso",
                ["KEYCLOAK_URL"] = "https://keycloak.test"
            });
        await using var scope = baseDatos.CrearScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        foreach (var ofertaId in new[] { id, Guid.NewGuid() })
            db.OutboxMensajes.Add(new OutboxMensajeFila
            {
                Id = ofertaId, Tipo = "OfertaEmitida", Origen = ofertaId == id
                    ? "Ascenso.GestionDeBecas.Otorgamiento" : "Ascenso.GestionDeBecas",
                OcurridoEn = DateTimeOffset.UtcNow, CreadoEn = DateTimeOffset.UtcNow,
                Contenido = JsonSerializer.Serialize(new { ofertaId, carta = ofertaId == id
                    ? $"cartas/gestion/{Guid.NewGuid()}/{ofertaId}.pdf" : "cartas/ensayo/prueba.pdf" })
            });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var despachador = scope.ServiceProvider.GetRequiredService<DespachadorDeOutbox>();
        (await despachador.DespacharPendientesAsync()).Should().Be(1);
        (await despachador.DespacharPendientesAsync()).Should().Be(0);
        entregas.Should().Equal(id);
    }

    [Fact]
    public async Task Renovacion_se_rehidrata_y_su_aprobacion_persiste_beca_bitacora_y_outbox()
    {
        await using var baseDatos = await postgres.CrearBaseMigradaAsync();
        var id = Guid.NewGuid();
        var persona = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var renovacionId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var ahora = DateTimeOffset.UtcNow;
        var decision = ContextoDeDecision.Crear(persona, "Becario", ahora, "Solicitar renovación").Valor;
        var ventana = new VentanaDeRenovacion(new ProgramaId(programa), periodoId,
            PeriodoAcademico.Crear("2026-2").Valor, ahora.AddDays(-1), ahora.AddDays(1));

        await using (var scope = baseDatos.CrearScope())
        {
            var servicios = scope.ServiceProvider;
            var otorgamiento = await servicios.GetRequiredService<ISender>().Send(new ProcesarOfertaAceptada(
                Guid.NewGuid(), id, Guid.NewGuid(), Guid.NewGuid(), persona, null, programa, Guid.NewGuid(),
                Guid.NewGuid(), "2026-1", 1200m, "USD", 4, false));
            otorgamiento.EsExito.Should().BeTrue();
            var repositorio = servicios.GetRequiredService<IBecaRepository>();
            var unidad = servicios.GetRequiredService<IUnidadDeTrabajo>();
            await unidad.IniciarTransaccionAsync();
            var beca = (await repositorio.ObtenerPorIdConBloqueoAsync(new BecaId(id)))!;
            beca.SolicitarRenovacion(renovacionId, ventana, Dinero.Crear(900, "USD").Valor, decision)
                .EsExito.Should().BeTrue();
            await repositorio.GuardarAsync(beca);
            await unidad.ConfirmarAsync();
        }

        await using (var scope = baseDatos.CrearScope())
        {
            var servicios = scope.ServiceProvider;
            var repositorio = servicios.GetRequiredService<IBecaRepository>();
            var unidad = servicios.GetRequiredService<IUnidadDeTrabajo>();
            await unidad.IniciarTransaccionAsync();
            var beca = (await repositorio.ObtenerPorIdConBloqueoAsync(new BecaId(id)))!;
            var renovacion = beca.BuscarRenovacion(renovacionId)!;
            beca.RegistrarResultadoDeReserva(renovacion.Id, Guid.NewGuid(), decision).EsExito.Should().BeTrue();
            var aprobacion = ContextoDeDecision.Crear(Guid.NewGuid(), "Coordinador", ahora, "Aprobar renovación").Valor;
            var reglas = new[]
            {
                new ReglaDePermanencia("Promedio", TipoDeCondicion.Numero, true, true, 15, null,
                    ConsecuenciaDePermanencia.LlamadoDeAtencion),
            };
            var permanencia = EvaluadorDePermanencia.Evaluar(beca, beca.PeriodoAcademicoId, 16, reglas,
                new Dictionary<string, ValorAcademico>(), false);
            var dictamen = DictamenDeRenovacion.Evaluar(beca, renovacion, permanencia?.Evaluacion, 15);
            beca.AprobarRenovacion(renovacion, dictamen, aprobacion).EsExito.Should().BeTrue();
            await repositorio.GuardarAsync(beca);
            await unidad.ConfirmarAsync();
        }

        await using var verificacion = baseDatos.CrearScope();
        var db = verificacion.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        (await db.OutboxMensajes.CountAsync(e => e.Tipo == "RegistroDeBitacora")).Should().BeGreaterThanOrEqualTo(2);
        (await db.Bitacora.CountAsync(e => e.TipoDeEvento == "PresupuestoReservado")).Should().Be(1);
        (await db.Becas.SingleAsync()).Estado.Should().Be("Renovada");
        (await db.Renovaciones.SingleAsync()).Estado.Should().Be("Aprobada");
        (await db.Bitacora.CountAsync(e => e.TipoDeEvento == "RenovacionAprobada")).Should().Be(1);
        var evento = await db.OutboxMensajes.SingleAsync(e => e.Tipo == "BecaRenovada");
        using var contenido = JsonDocument.Parse(evento.Contenido);
        contenido.RootElement.GetProperty("periodoAcademicoId").GetGuid().Should().Be(periodoId);
        contenido.RootElement.GetProperty("montoAprobadoDelPeriodo").GetDecimal().Should().Be(900);
    }

    [Fact]
    public async Task ConfirmarAsync_escribe_beca_evento_procesado_bitacora_y_outbox_en_la_misma_transaccion()
    {
        await using var baseDatos = await postgres.CrearBaseMigradaAsync();
        var eventoId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var personaId = Guid.NewGuid();

        await using (var scope = baseDatos.CrearScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var r = await sender.Send(new ProcesarOfertaAceptada(
                EventoId: eventoId,
                BecaId: becaId,
                OfertaId: Guid.NewGuid(),
                BecarioId: Guid.NewGuid(),
                PersonaId: personaId,
                PostulanteId: null,
                ProgramaId: Guid.NewGuid(),
                UniversidadId: Guid.NewGuid(),
                PeriodoAcademicoId: Guid.NewGuid(),
                Periodo: "2026-1",
                MontoPorPeriodo: 2000m,
                Moneda: "USD",
                DuracionEnPeriodos: 8,
                ExigeCompromiso: false,
                ActorId: personaId,
                ActorRol: "Postulante"));

            r.EsExito.Should().BeTrue();
        }

        await using (var scopeVerificacion = baseDatos.CrearScope())
        {
            var db = scopeVerificacion.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();

            var beca = await db.Becas.AsNoTracking().SingleAsync(x => x.Id == becaId);
            beca.Estado.Should().Be("Activa");
            beca.VersionDeEstado.Should().Be(2);

            var procesados = await db.EventosProcesados.AsNoTracking().ToListAsync();
            procesados.Should().ContainSingle(x => x.EventoId == eventoId && x.Manejador == ProcesarOfertaAceptadaHandler.NombreManejador);

            var bitacora = await db.Bitacora.AsNoTracking().OrderBy(x => x.RegistradoEn).ToListAsync();
            bitacora.Select(x => x.TipoDeEvento).Should().BeEquivalentTo(["BecaOtorgada", "BecaActivada"]);
            bitacora.Should().OnlyContain(x => x.AgregadoId == becaId && x.ActorId == personaId && x.ActorRol == "Postulante");

            var outbox = await db.OutboxMensajes.AsNoTracking().ToListAsync();
            outbox.Select(x => x.Tipo).Should().BeEquivalentTo(["BecaOtorgada", "BecaActivada"]);
            outbox.Should().OnlyContain(x => x.Origen == "Ascenso.GestionDeBecas" && x.ProcesadoEn == null);

            foreach (var msg in outbox)
            {
                using var doc = JsonDocument.Parse(msg.Contenido);
                doc.RootElement.GetProperty("becaId").GetGuid().Should().Be(becaId);
                doc.RootElement.GetProperty("montoAprobadoDelPeriodo").GetDecimal().Should().Be(2000m);
            }
        }
    }

    [Fact]
    public async Task Si_falla_la_bitacora_se_revierte_toda_la_transaccion_sin_guardar_beca_ni_outbox()
    {
        await using var baseDatos = await postgres.CrearBaseMigradaAsync(
            sobrescribirServicios: services =>
            {
                services.RemoveAll<IBitacoraDeAuditoria>();
                services.AddScoped<IBitacoraDeAuditoria, BitacoraConFalloSimulado>();
            });

        await using (var scope = baseDatos.CrearScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var ejecutar = () => sender.Send(new ProcesarOfertaAceptada(
                EventoId: Guid.NewGuid(),
                BecaId: Guid.NewGuid(),
                OfertaId: Guid.NewGuid(),
                BecarioId: Guid.NewGuid(),
                PersonaId: Guid.NewGuid(),
                PostulanteId: null,
                ProgramaId: Guid.NewGuid(),
                UniversidadId: Guid.NewGuid(),
                PeriodoAcademicoId: Guid.NewGuid(),
                Periodo: "2026-1",
                MontoPorPeriodo: 1500m,
                Moneda: "USD",
                DuracionEnPeriodos: 6,
                ExigeCompromiso: true));

            await ejecutar.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*Fallo simulado de bitácora*");
        }

        await using (var scopeVerificacion = baseDatos.CrearScope())
        {
            var db = scopeVerificacion.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
            (await db.Becas.CountAsync()).Should().Be(0);
            (await db.Bitacora.CountAsync()).Should().Be(0);
            (await db.OutboxMensajes.CountAsync()).Should().Be(0);
            (await db.EventosProcesados.CountAsync()).Should().Be(0);
        }
    }

    [Fact]
    public async Task DespachadorDeOutbox_envia_SobreDeEvento_y_garantiza_entrega_unica_incluso_en_paralelo()
    {
        var capturados = new ConcurrentBag<SobreDeEvento>();
        var handlerHttp = new HttpCapturadorHandler(async (req, ct) =>
        {
            var json = await req.Content!.ReadAsStringAsync(ct);
            var sobre = JsonSerializer.Deserialize<SobreDeEvento>(json, JsonWeb)!;
            capturados.Add(sobre);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        await using var baseDatos = await postgres.CrearBaseMigradaAsync(
            sobrescribirServicios: services =>
            {
                services.AddHttpClient(DespachadorDeOutbox.NombreHttpClient)
                    .ConfigurePrimaryHttpMessageHandler(() => handlerHttp);
            },
            configuracionExtra: new Dictionary<string, string?>
            {
                ["EVENTOS_DESTINOS"] = "http://destino-prueba:8080/internos/eventos"
            });

        var becaId = Guid.NewGuid();
        await using (var scope = baseDatos.CrearScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var r = await sender.Send(new ProcesarOfertaAceptada(
                EventoId: Guid.NewGuid(),
                BecaId: becaId,
                OfertaId: Guid.NewGuid(),
                BecarioId: Guid.NewGuid(),
                PersonaId: Guid.NewGuid(),
                PostulanteId: null,
                ProgramaId: Guid.NewGuid(),
                UniversidadId: Guid.NewGuid(),
                PeriodoAcademicoId: Guid.NewGuid(),
                Periodo: "2026-2",
                MontoPorPeriodo: 1250m,
                Moneda: "USD",
                DuracionEnPeriodos: 4,
                ExigeCompromiso: false));
            r.EsExito.Should().BeTrue();
        }

        // Dos ejecuciones concurrentes + una ejecución posterior: cada mensaje debe entregarse una única vez
        await using var scopeA = baseDatos.CrearScope();
        await using var scopeB = baseDatos.CrearScope();
        var despachadorA = scopeA.ServiceProvider.GetRequiredService<DespachadorDeOutbox>();
        var despachadorB = scopeB.ServiceProvider.GetRequiredService<DespachadorDeOutbox>();

        await Task.WhenAll(
            despachadorA.DespacharPendientesAsync(),
            despachadorB.DespacharPendientesAsync());

        // Tercera pasada secuencial: no debe reenviar nada
        await using var scopeC = baseDatos.CrearScope();
        var enviadosEnTercera = await scopeC.ServiceProvider.GetRequiredService<DespachadorDeOutbox>()
            .DespacharPendientesAsync();
        enviadosEnTercera.Should().Be(0);

        capturados.Should().HaveCount(2);
        capturados.Select(s => s.Tipo).Should().BeEquivalentTo(["BecaOtorgada", "BecaActivada"]);
        capturados.Should().OnlyContain(s => s.Origen == "Ascenso.GestionDeBecas" && s.EventoId != Guid.Empty);
        foreach (var sobre in capturados)
        {
            sobre.Contenido.GetProperty("becaId").GetGuid().Should().Be(becaId);
            sobre.Contenido.GetProperty("periodo").GetString().Should().Be("2026-2");
            sobre.Contenido.GetProperty("montoAprobadoDelPeriodo").GetDecimal().Should().Be(1250m);
        }

        await using var scopeVerificacion = baseDatos.CrearScope();
        var db = scopeVerificacion.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        var mensajes = await db.OutboxMensajes.AsNoTracking().ToListAsync();
        mensajes.Should().OnlyContain(m => m.ProcesadoEn != null && m.Intentos == 1 && m.UltimoError == null);
    }

    [Fact]
    public async Task DespachadorDeOutbox_conserva_pendiente_ante_fallo_transitorio_y_entrega_al_recuperarse()
    {
        var responderOk = false;
        var entregasExitosas = 0;

        var handlerHttp = new HttpCapturadorHandler((_, _) =>
        {
            if (!responderOk)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

            Interlocked.Increment(ref entregasExitosas);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });

        await using var baseDatos = await postgres.CrearBaseMigradaAsync(
            sobrescribirServicios: services =>
            {
                services.AddHttpClient(DespachadorDeOutbox.NombreHttpClient)
                    .ConfigurePrimaryHttpMessageHandler(() => handlerHttp);
            },
            configuracionExtra: new Dictionary<string, string?>
            {
                ["EVENTOS_DESTINOS"] = "http://destino-prueba:8080"
            });

        await using (var scope = baseDatos.CrearScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            await sender.Send(new ProcesarOfertaAceptada(
                EventoId: Guid.NewGuid(),
                BecaId: Guid.NewGuid(),
                OfertaId: Guid.NewGuid(),
                BecarioId: Guid.NewGuid(),
                PersonaId: Guid.NewGuid(),
                PostulanteId: null,
                ProgramaId: Guid.NewGuid(),
                UniversidadId: Guid.NewGuid(),
                PeriodoAcademicoId: Guid.NewGuid(),
                Periodo: "2026-1",
                MontoPorPeriodo: 1500m,
                Moneda: "USD",
                DuracionEnPeriodos: 8,
                ExigeCompromiso: true));
        }

        // Primer intento falla con 503
        await using (var scopeFallo = baseDatos.CrearScope())
        {
            var enviados = await scopeFallo.ServiceProvider.GetRequiredService<DespachadorDeOutbox>()
                .DespacharPendientesAsync();
            enviados.Should().Be(0);
        }

        await using (var scopeRevision = baseDatos.CrearScope())
        {
            var db = scopeRevision.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
            var msg = await db.OutboxMensajes.AsNoTracking().SingleAsync();
            msg.ProcesadoEn.Should().BeNull();
            msg.Intentos.Should().Be(1);
            msg.UltimoError.Should().NotBeNullOrWhiteSpace();
        }

        // Segundo intento se recupera y entrega una sola vez
        responderOk = true;
        await using (var scopeExito = baseDatos.CrearScope())
        {
            var enviados = await scopeExito.ServiceProvider.GetRequiredService<DespachadorDeOutbox>()
                .DespacharPendientesAsync();
            enviados.Should().Be(1);
        }

        entregasExitosas.Should().Be(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Despachador_envia_BecaOtorgada_y_BecaActivada_a_Programas_con_Jwt_y_reintenta(bool destinoDuplicado)
    {
        const string destino = "https://programas.test/internos/eventos";
        var secreto = Guid.NewGuid().ToString("N");
        var tokenDisponible = false;
        var solicitudesDeToken = 0;
        var entregas = new List<SobreDeEvento>();
        using var handler = new HttpCapturadorHandler(async (req, ct) =>
        {
            if (req.RequestUri!.Host == "keycloak.test")
            {
                solicitudesDeToken++;
                req.RequestUri.AbsolutePath.Should().Be("/realms/ascenso/protocol/openid-connect/token");
                var formulario = await req.Content!.ReadAsStringAsync(ct);
                formulario.Should().Contain("grant_type=client_credentials").And.Contain("client_id=becas-prueba")
                    .And.Contain($"client_secret={secreto}");
                return new HttpResponseMessage(tokenDisponible ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable)
                {
                    Content = new StringContent("""{"access_token":"jwt-de-programas"}""")
                };
            }

            req.RequestUri.AbsoluteUri.Should().Be(destino);
            req.Headers.Authorization?.ToString().Should().Be("Bearer jwt-de-programas");
            var json = await req.Content!.ReadAsStringAsync(ct);
            entregas.Add(JsonSerializer.Deserialize<SobreDeEvento>(json, JsonWeb)!);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        await using var baseDatos = await postgres.CrearBaseMigradaAsync(
            sobrescribirServicios: services =>
            {
                services.AddHttpClient(DespachadorDeOutbox.NombreHttpClient).ConfigurePrimaryHttpMessageHandler(() => handler);
                services.AddHttpClient(DespachadorDeOutbox.NombreHttpClientProgramas).ConfigurePrimaryHttpMessageHandler(() => handler);
            },
            configuracionExtra: new Dictionary<string, string?>
            {
                ["EVENTOS_DESTINOS"] = destinoDuplicado ? destino : null,
                ["GESTION_BECAS_PROGRAMAS_EVENTOS_URL"] = destino,
                ["GESTION_BECAS_PROGRAMAS_CLIENT_ID"] = "becas-prueba",
                ["GESTION_BECAS_PROGRAMAS_CLIENT_SECRET"] = secreto,
                ["KEYCLOAK_URL"] = "https://keycloak.test",
                ["KEYCLOAK_REALM"] = "ascenso"
            });
        var becaId = Guid.NewGuid();
        await using var scope = baseDatos.CrearScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var alta = await sender.Send(new ProcesarOfertaAceptada(
            EventoId: Guid.NewGuid(), BecaId: becaId, OfertaId: Guid.NewGuid(), BecarioId: Guid.NewGuid(),
            PersonaId: Guid.NewGuid(), PostulanteId: null, ProgramaId: Guid.NewGuid(), UniversidadId: Guid.NewGuid(),
            PeriodoAcademicoId: Guid.NewGuid(), Periodo: "2026-2", MontoPorPeriodo: 1200m, Moneda: "USD",
            DuracionEnPeriodos: 4, ExigeCompromiso: false));
        alta.EsExito.Should().BeTrue();

        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        var encolados = await db.OutboxMensajes.AsNoTracking().ToListAsync();
        encolados.Select(m => m.Tipo).Should().BeEquivalentTo(["BecaOtorgada", "BecaActivada"]);
        var despachador = scope.ServiceProvider.GetRequiredService<DespachadorDeOutbox>();

        (await despachador.DespacharPendientesAsync()).Should().Be(0);
        entregas.Should().BeEmpty();
        solicitudesDeToken.Should().Be(2);
        var pendientes = await db.OutboxMensajes.AsNoTracking().ToListAsync();
        pendientes.Should().HaveCount(2).And.OnlyContain(m => m.ProcesadoEn == null && m.Intentos == 1);
        pendientes.Should().OnlyContain(m => !string.IsNullOrWhiteSpace(m.UltimoError));

        tokenDisponible = true;
        (await despachador.DespacharPendientesAsync()).Should().Be(2);
        (await despachador.DespacharPendientesAsync()).Should().Be(0);
        solicitudesDeToken.Should().Be(4);
        entregas.Select(s => new { Id = s.EventoId, s.Tipo })
            .Should().BeEquivalentTo(encolados.Select(m => new { m.Id, m.Tipo }));
        entregas.Should().OnlyContain(s => s.Contenido.GetProperty("becaId").GetGuid() == becaId);
        var enviados = await db.OutboxMensajes.AsNoTracking().ToListAsync();
        enviados.Should().HaveCount(2).And.OnlyContain(m =>
            m.ProcesadoEn != null && m.Intentos == 2 && m.UltimoError == null);
    }

    [Fact]
    public async Task Evaluacion_recibe_solo_vencimiento_y_reemplazo_de_ensayo_con_Jwt()
    {
        const string destino = "https://evaluacion.test/internos/eventos";
        var ambiente = Substitute.For<IHostEnvironment>();
        ambiente.EnvironmentName = Environments.Production;
        var sobres = new List<SobreDeEvento>();
        using var handler = new HttpCapturadorHandler(async (peticion, ct) =>
        {
            if (peticion.RequestUri!.Host == "keycloak.test")
            {
                (await peticion.Content!.ReadAsStringAsync(ct)).Should().Contain("client_id=gestion-evaluacion");
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"access_token":"jwt-evaluacion"}""")
                };
            }

            peticion.RequestUri.AbsoluteUri.Should().Be(destino);
            peticion.Headers.Authorization?.ToString().Should().Be("Bearer jwt-evaluacion");
            sobres.Add(JsonSerializer.Deserialize<SobreDeEvento>(await peticion.Content!.ReadAsStringAsync(ct), JsonWeb)!);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        await using var baseDatos = await postgres.CrearBaseMigradaAsync(
            services =>
            {
                services.AddSingleton(ambiente);
                services.AddHttpClient(DespachadorDeOutbox.NombreHttpClientProgramas).ConfigurePrimaryHttpMessageHandler(() => handler);
            },
            new Dictionary<string, string?>
            {
                ["Otorgamiento:EnsayoHabilitado"] = "true",
                ["GESTION_BECAS_EVALUACION_EVENTOS_URL"] = destino,
                ["GESTION_BECAS_EVALUACION_CLIENT_ID"] = "gestion-evaluacion",
                ["GESTION_BECAS_EVALUACION_CLIENT_SECRET"] = Guid.NewGuid().ToString("N"),
                ["KEYCLOAK_URL"] = "https://keycloak.test",
                ["KEYCLOAK_REALM"] = "ascenso"
            });
        await using var scope = baseDatos.CrearScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        void Encolar(string tipo, string origen) => db.OutboxMensajes.Add(new OutboxMensajeFila
        {
            Id = Guid.NewGuid(), Tipo = tipo, Origen = origen, Contenido = "{}",
            OcurridoEn = DateTimeOffset.UtcNow, CreadoEn = DateTimeOffset.UtcNow
        });
        Encolar("OfertaExpirada", EmisionDeEnsayo.OrigenRespuestasDeEnsayo);
        Encolar("OfertaEmitida", EmisionDeEnsayo.OrigenRespuestasDeEnsayo);
        Encolar("OfertaAceptada", EmisionDeEnsayo.OrigenRespuestasDeEnsayo);
        Encolar("OfertaEmitida", TraductorDeEventosDeOutbox.OrigenDelServicio);
        await db.SaveChangesAsync();

        var despachador = scope.ServiceProvider.GetRequiredService<DespachadorDeOutbox>();
        (await despachador.DespacharPendientesAsync()).Should().Be(0);
        ambiente.EnvironmentName = Environments.Development;
        (await despachador.DespacharPendientesAsync()).Should().Be(2);
        (await despachador.DespacharPendientesAsync()).Should().Be(0);
        sobres.Select(s => s.Tipo).Should().BeEquivalentTo(["OfertaExpirada", "OfertaEmitida"]);
        (await db.OutboxMensajes.CountAsync(m => m.ProcesadoEn == null)).Should().Be(2);
    }

    private sealed class BitacoraConFalloSimulado : IBitacoraDeAuditoria
    {
        public Task RegistrarAsync(EntradaDeBitacora entrada, CancellationToken ct = default) =>
            throw new InvalidOperationException("Fallo simulado de bitácora para probar rollback atómico.");
    }

    private sealed class HttpCapturadorHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            responder(request, cancellationToken);
    }
}
