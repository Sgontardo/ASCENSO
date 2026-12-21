using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.CicloDeVida;
using Ascenso.GestionDeBecas.Infrastructure.Autorizacion;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Ascenso.GestionDeBecas.Infrastructure.Calendario;
using Ascenso.GestionDeBecas.Application.Renovaciones;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

namespace Ascenso.GestionDeBecas.Integration.Tests.Api;

[Collection(ColeccionPostgres.Nombre)]
public partial class GestionDeBecasApiTests(PostgresFixture postgres)
{
    private const string IssuerPrueba = "http://keycloak-test/realms/ascenso";
    private const string AudienciaPrueba = "gestion-becas-api";
    private static readonly SymmetricSecurityKey ClaveFirma =
        new(Encoding.UTF8.GetBytes("clave-simetrica-de-prueba-para-jwt-area5-32bytes!"));

    [Fact]
    public async Task Otorgamiento_consulta_la_oferta_y_el_compromiso_importados_sin_habilitar_escritura()
    {
        await using var host = await CrearHostAsync();
        using var cliente = host.CreateClient();
        var titular = Guid.NewGuid();
        var ofertaId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var compromisoId = Guid.NewGuid();
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO ofertas_de_beca (id, programa_id, ciclo_id, postulacion_id, postulante_id,
                    universidad_id, carrera_id, periodo_academico_id, origen, tipo_de_cobertura,
                    monto_por_periodo, duracion_en_periodos, exige_compromiso, fecha_limite_de_respuesta,
                    carta_ruta, carta_tipo, carta_tamano, reserva_id, estado, emitida_en, version, condiciones, beca_id)
                VALUES ({ofertaId}, {programaId}, {Guid.NewGuid()}, {Guid.NewGuid()}, {titular},
                    {Guid.NewGuid()}, {Guid.NewGuid()}, {Guid.NewGuid()}, 'Ranking', 'MontoFijo',
                    900, 4, true, now() + interval '1 day', 'cartas/a.pdf', 'application/pdf', 100, {Guid.NewGuid()},
                    'Aceptada', now(), 2, ARRAY['Mantener matrícula'], {becaId});
                INSERT INTO compromisos_del_becario (id, beca_id, becario_id, oferta_id, programa_id, coordinador_id,
                    texto_de_obligaciones, fecha_limite_de_entrega, estado, requerido_en, version, alerta_de_vencimiento_emitida)
                VALUES ({compromisoId}, {becaId}, {Guid.NewGuid()}, {ofertaId}, {programaId}, {Guid.NewGuid()},
                    'Obligaciones', now() + interval '1 day', 'Aprobado', now(), 3, false);
                INSERT INTO versiones_del_compromiso (id, compromiso_id, numero, archivo_ruta,
                    archivo_tipo, archivo_tamano, cargada_en, resultado)
                VALUES ({Guid.NewGuid()}, {compromisoId}, 1, 'compromisos/a.pdf', 'application/pdf', 100, now(), 'Aprobada');
                """);
        }

        var rutaOferta = $"/api/seguimiento/ofertas/{ofertaId}";
        var rutaCompromiso = $"/api/seguimiento/becas/{becaId}/compromiso";
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Postulante", titular));
        var oferta = await cliente.GetFromJsonAsync<JsonElement>(rutaOferta);
        oferta.GetProperty("becaId").GetGuid().Should().Be(becaId);
        (await cliente.PostAsJsonAsync(rutaOferta + "/rechazo", new { motivo = "Ensayo" }))
            .StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Postulante"));
        (await cliente.GetAsync(rutaOferta)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Becario", titular));
        var compromiso = await cliente.GetFromJsonAsync<JsonElement>(rutaCompromiso);
        compromiso.GetProperty("versiones")[0].GetProperty("numero").GetInt32().Should().Be(1);
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Becario"));
        (await cliente.GetAsync(rutaCompromiso)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var integracion = host.crearClienteIntegracion();
        var pagos = await integracion.GetFromJsonAsync<JsonElement>(rutaCompromiso + "/habilita-desembolsos");
        pagos.GetProperty("habilitaDesembolsos").GetBoolean().Should().BeTrue();
    }

    [Theory]
    [InlineData("Reservado")]
    [InlineData("SinReserva")]
    [InlineData("MontoPendienteDeCalcular")]
    [InlineData("ReservaSolicitada")]
    [InlineData("ReservaSolicitada", true)]
    [InlineData("ReservaSolicitada", false, true)]
    [InlineData("ReservaSolicitada", true, true)]
    [InlineData("ReservaSolicitada", false, true, "suspender")]
    [InlineData("ReservaSolicitada", false, true, "revocar")]
    [InlineData("Reservado", false, false, "suspender")]
    [InlineData("Reservado", false, false, "revocar")]
    [InlineData("Reservado", false, true)]
    public async Task Renovacion_usa_contexto_academico_autorizado_y_reserva_antes_de_aprobar(string esperado, bool sinOperacion = false, bool denegar = false, string? concurrente = null)
    {
        await using var baseApi = await CrearHostAsync();
        var conexion = baseApi.Services.GetRequiredService<IConfiguration>().GetConnectionString("GestionDeBecas")!;
        var llamadas = 0;
        var consultas = 0;
        var preparada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var continuar = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<HttpResponseMessage> EsperarConfirmacion(HttpRequestMessage req)
        {
            preparada.TrySetResult();
            await continuar.Task.WaitAsync(TimeSpan.FromSeconds(15));
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { permitido = true, validadoEn = DateTimeOffset.UtcNow }) };
        }
        var confirmacionRemota = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var devolverReserva = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var liberaciones = new List<Guid>();
        var operacion = Guid.Empty;
        var periodo = Guid.Empty;
        var reservaId = Guid.NewGuid();
        async Task<HttpResponseMessage> Programas(HttpRequestMessage req)
        {
            if (req.RequestUri!.Host == "keycloak-test")
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { access_token = "prueba" }) };
            if (req.Method == HttpMethod.Get)
            {
                consultas++;
                if (concurrente != null)
                {
                    confirmacionRemota.TrySetResult();
                    await devolverReserva.Task.WaitAsync(TimeSpan.FromSeconds(15));
                }
                if (denegar && sinOperacion) throw new TaskCanceledException("Aún pendiente");
                if (esperado == "SinReserva") return new(HttpStatusCode.NotFound);
                req.RequestUri.AbsolutePath.Should().EndWith($"/operaciones/{operacion}");
                if (sinOperacion) return new(HttpStatusCode.NotFound);
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { reservaId, origenId = operacion,
                    origen = "Renovacion", estado = "Vigente", periodoAcademicoId = periodo, monto = 850 }) };
            }
            if (req.RequestUri.AbsolutePath.EndsWith("/liberacion"))
            {
                Assert.EndsWith($"/{operacion}/liberacion",req.RequestUri.AbsolutePath);
                var datos = await req.Content!.ReadFromJsonAsync<JsonElement>();
                Assert.True(datos.GetProperty("repetirMontoConfirmado").GetBoolean());
                liberaciones.Add(datos.GetProperty("operacionId").GetGuid());
                return liberaciones.Count == 1 ? new(HttpStatusCode.ServiceUnavailable) :
                    new(HttpStatusCode.OK) { Content = JsonContent.Create(new { montoLiberado = 850 }) };
            }
            llamadas++;
            var cuerpo = await req.Content!.ReadFromJsonAsync<JsonElement>();
            if (llamadas > 1) cuerpo.GetProperty("operacionId").GetGuid().Should().Be(operacion);
            operacion = cuerpo.GetProperty("operacionId").GetGuid();
            periodo = cuerpo.GetProperty("periodoAcademicoId").GetGuid();
            cuerpo.GetProperty("origenId").GetGuid().Should().Be(operacion);
            using var db = new NpgsqlConnection(conexion);
            db.Open();
            using var cmd = new NpgsqlCommand("SELECT id FROM becas WHERE id = @id FOR UPDATE NOWAIT", db);
            var beca = cuerpo.GetProperty("becaDeRenovacionId").GetGuid();
            cmd.Parameters.AddWithValue("id", beca);
            if (esperado != "SinReserva") cmd.ExecuteScalar().Should().Be(beca);
            return esperado switch
            {
                "SinReserva" => new(HttpStatusCode.UnprocessableEntity)
                    { Content = JsonContent.Create(new { motivo = "PresupuestoInsuficiente", disponible = 400m }) },
                "ReservaSolicitada" when llamadas == 1 => throw new TaskCanceledException("Confirmación perdida"),
                _ => new(HttpStatusCode.Created) { Content = JsonContent.Create(new { reservaId, monto = 850 }) }
            };
        }
        var universidad = Guid.NewGuid();
        using var api = baseApi.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["GESTION_BECAS_PRESUPUESTO_URL"] = "http://programas-test",
                    ["GESTION_BECAS_PRESUPUESTO_CLIENT_ID"] = "prueba",
                    ["GESTION_BECAS_PRESUPUESTO_CLIENT_SECRET"] = "prueba",
                    ["AREA7_CONFLICTOS_URL"] = "http://administracion-test",
                    ["GESTION_BECAS_RENOVACIONES_FUENTE_CLIENT_ID"] = "fuente-de-contexto",
                    [$"GESTION_BECAS_REPORTES_CLIENTES:{universidad:D}"] = "universidad-de-prueba"
                }));
            builder.ConfigureServices(s =>
            {
                s.AddHttpClient<IAutorizacionDeSuspension,AutorizacionDeSuspensionHttp>(c => c.BaseAddress = new Uri("http://administracion/"))
                    .ConfigurePrimaryHttpMessageHandler(() => new ReceptorDePrueba(EsperarConfirmacion));
                s.AddHttpClient<IAutorizacionDeRevocacion,AutorizacionDeRevocacionHttp>(c => c.BaseAddress = new Uri("http://administracion/"))
                    .ConfigurePrimaryHttpMessageHandler(() => new SimuladorHttpHandler(_ => new(HttpStatusCode.OK)
                        { Content = JsonContent.Create(new { permitido = true }) }));
                s.AddHttpClient<IServicioOtp,Infrastructure.Seguridad.ServicioOtpIdentidad>(c => c.BaseAddress = new Uri("http://administracion/"))
                    .ConfigurePrimaryHttpMessageHandler(() => new ReceptorDePrueba(EsperarConfirmacion));
                s.AddHttpClient<Application.Renovaciones.IAccesoRenovaciones, Infrastructure.Autorizacion.AccesoARenovacionesHttp>(
                    http => http.BaseAddress = new Uri("http://administracion-test/"))
                    .ConfigurePrimaryHttpMessageHandler(() => new SimuladorHttpHandler(req => new(HttpStatusCode.OK)
                        { Content = JsonContent.Create(new { permitido = true, tieneConflicto = false }) }));
                s.AddHttpClient("PresupuestoDeEnsayo").ConfigurePrimaryHttpMessageHandler(() => new SimuladorDePresupuesto(Programas));
            });
        });
        using var cliente = api.CreateClient();
        var titular = Guid.NewGuid();
        var coordinador = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var periodoActual = Guid.NewGuid();
        var ahora = DateTimeOffset.UtcNow;
        var ruta = $"/api/seguimiento/becas/{becaId}/renovaciones";
        var rutaInterna = $"/internos/renovaciones/{becaId}/contexto";
        void Autenticar(string rol, Guid? sujeto = null, string? azp = null, bool otp = false) =>
            cliente.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt(rol, sujeto, azp, otp));

        Autenticar("Integracion");
        var aceptacion = new
        {
            eventoId = Guid.NewGuid(), tipo = "OfertaAceptada",
            contenido = new
            {
                becaId, ofertaId = Guid.NewGuid(), becarioId = Guid.NewGuid(), personaId = titular,
                programaId = Guid.NewGuid(), universidadId = universidad, periodoAcademicoId = periodoActual,
                periodo = "2026-1", montoPorPeriodo = 900m, duracionEnPeriodos = 4, exigeCompromiso = false
            }
        };
        (await cliente.PostAsJsonAsync("/internos/eventos", aceptacion)).StatusCode.Should().Be(HttpStatusCode.OK);
        var datos = new DatosParaRenovacion(1, periodoActual, Guid.NewGuid(), "2026-2", ahora.AddDays(-1),
            ahora.AddDays(1), esperado == "MontoPendienteDeCalcular" ? null : 850, "USD", 15, coordinador, false,
            [new ReglaDePermanencia("Promedio", TipoDeCondicion.Numero, true, true, 14, null, null)], false);
        (await cliente.PutAsJsonAsync(rutaInterna, datos)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        Autenticar("Integracion", azp: "fuente-de-contexto");
        (await cliente.PutAsJsonAsync(rutaInterna, datos)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var apertura = new { eventoId = Guid.NewGuid(), tipo = "VentanaDeRenovacionAbierta",
            contenido = new { aceptacion.contenido.programaId, periodoAcademicoId = datos.PeriodoSiguienteId,
                periodo = datos.PeriodoSiguiente, desde = ahora.AddHours(-2), hasta = ahora.AddHours(2), version = 1 } };
        for (int i = 0; i < 2; i++)
            (await cliente.PostAsJsonAsync("/internos/eventos", apertura)).IsSuccessStatusCode.Should().BeTrue();
        Autenticar("Becario", titular);
        var resumen = await cliente.GetFromJsonAsync<JsonElement>(ruta);
        resumen.GetProperty("puedeSolicitar").GetBoolean().Should().BeTrue();
        resumen.GetProperty("ventana").GetProperty("desde").GetDateTimeOffset().Should().BeCloseTo(ahora.AddHours(-2), TimeSpan.FromSeconds(1));
        // La segunda solicitud también toma el bloqueo. Separarla de la comprobación NOWAIT.
        var envios = esperado == "SinReserva"
            ? await Task.WhenAll(cliente.PostAsync(ruta, null), cliente.PostAsync(ruta, null))
            : new[] { await cliente.PostAsync(ruta, null), await cliente.PostAsync(ruta, null) };
        var cuerpos = await Task.WhenAll(envios.Select(r => r.Content.ReadAsStringAsync()));
        envios.Select(e => e.StatusCode).Should().BeEquivalentTo(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, string.Join(" ", cuerpos));
        using var primera = envios.Single(e => e.StatusCode == HttpStatusCode.OK);
        primera.StatusCode.Should().Be(HttpStatusCode.OK);
        var creada = await primera.Content.ReadFromJsonAsync<JsonElement>();
        var id = creada.GetProperty("id").GetGuid();
        using var repetida = envios.Single(e => e.StatusCode == HttpStatusCode.Conflict);
        (await repetida.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid().Should().Be(id);
        creada.GetProperty("resultadoDeReserva").GetString().Should().Be(esperado);
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        (await db.Renovaciones.CountAsync()).Should().Be(1);
        (await db.Bitacora.CountAsync(b => b.TipoDeEvento == "RenovacionSolicitada")).Should().Be(1);
        (await db.Set<VentanaDeRenovacionFila>().CountAsync()).Should().Be(1);
        var mensaje = await db.OutboxMensajes.SingleAsync(m => m.Tipo == "RenovacionSolicitada");
        using var aviso = JsonDocument.Parse(mensaje.Contenido);
        aviso.RootElement.GetProperty("avisarBecario").GetBoolean().Should().BeTrue();
        aviso.RootElement.GetProperty("avisarCoordinador").GetBoolean().Should().BeTrue();
        aviso.RootElement.GetProperty("informarADireccion").GetBoolean().Should().Be(esperado == "MontoPendienteDeCalcular");
        if (esperado == "MontoPendienteDeCalcular")
        {
            llamadas.Should().Be(0);
            (await db.Renovaciones.SingleAsync()).Monto.Should().BeNull();
            return;
        }
        operacion.Should().Be(id);
        llamadas.Should().Be(1);
        var trabajo = scope.ServiceProvider.GetRequiredService<Infrastructure.Renovaciones.RecuperarReservasDeRenovacion>();
        if (esperado == "SinReserva")
        {
            await trabajo.EjecutarAsync(default);
            llamadas.Should().Be(1);
            (await db.OutboxMensajes.CountAsync(m => m.Tipo == "ReservaDePresupuestoRechazada")).Should().Be(1);
        }
        if (esperado == "ReservaSolicitada" && !denegar)
        {
            await db.Renovaciones.ExecuteUpdateAsync(u => u.SetProperty(r => r.ProximoIntentoEn, ahora.AddMinutes(-1)));
            await trabajo.EjecutarAsync(default);
            await trabajo.EjecutarAsync(default);
            consultas.Should().Be(1);
            (await db.Renovaciones.AsNoTracking().SingleAsync()).ReservaId.Should().Be(reservaId);
        }

        Autenticar("Integracion");
        var calendario = new { eventoId = Guid.NewGuid(), tipo = "PeriodoActualCambiado", contenido = new { periodo = "2026-2" } };
        Assert.Equal(HttpStatusCode.OK,(await cliente.PostAsJsonAsync("/internos/eventos",calendario)).StatusCode);
        Assert.Equal(periodoActual,(await db.Becas.AsNoTracking().SingleAsync()).PeriodoAcademicoId);
        Assert.Equal("PendienteDeEvaluacion",(await db.Renovaciones.AsNoTracking().SingleAsync()).Estado);
        var rechazar = $"{ruta}/{id}/rechazar";
        var aprobar = $"{ruta}/{id}/aprobar";
        Autenticar("Coordinador", coordinador);
        (await cliente.PostAsync(aprobar, null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        Autenticar("Coordinador", Guid.NewGuid(), otp: true);
        (await cliente.PostAsync(aprobar, null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        Autenticar("Coordinador", coordinador, otp: true);
        (await cliente.PostAsync(aprobar, null)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        var bandeja = await cliente.GetFromJsonAsync<JsonElement[]>("/api/seguimiento/renovaciones");
        Assert.False(Assert.Single(bandeja!).GetProperty("puedeRechazar").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await cliente.PostAsJsonAsync(rechazar, new { motivo = "Sin presupuesto" })).StatusCode);
        var rutaReporte = $"/internos/becas/{becaId}/periodos/{periodoActual}/reporte-certificado";
        var reporte = new ReporteAcademicoCertificado(1, universidad, 80, 100, 6, 0, true,
            "certificacion-academica-de-prueba", new Dictionary<string, ValorAcademico>());
        Autenticar("Integracion", azp: "fuente-de-contexto");
        (await cliente.PutAsJsonAsync(rutaReporte, reporte)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        Autenticar("Integracion", azp: "universidad-de-prueba");
        (await cliente.PutAsJsonAsync($"/internos/becas/{becaId}/periodos/{Guid.NewGuid()}/reporte-certificado", reporte))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await cliente.PutAsJsonAsync(rutaReporte, reporte)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await cliente.PutAsJsonAsync(rutaReporte, reporte)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await cliente.PutAsJsonAsync(rutaReporte, reporte with { Promedio = 100 })).StatusCode.Should().Be(HttpStatusCode.Conflict);
        Autenticar("Coordinador", coordinador, otp: true);
        Assert.Equal(HttpStatusCode.BadRequest, (await cliente.PostAsJsonAsync(rechazar, new { motivo = " " })).StatusCode);
        if (esperado == "SinReserva")
        {
            var insuficiente = await cliente.PostAsync(aprobar,null);
            Assert.Equal(HttpStatusCode.Conflict,insuficiente.StatusCode);
            Assert.Equal(400m,(await insuficiente.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("disponible").GetDecimal());
            Assert.Equal(2,llamadas);
            return;
        }
        if (denegar && concurrente != null)
        {
            var enCurso = cliente.PostAsync(aprobar,null);
            await confirmacionRemota.Task.WaitAsync(TimeSpan.FromSeconds(10));
            continuar.TrySetResult();
            var destino = $"/api/seguimiento/becas/{becaId}/{concurrente}";
            var cambio = concurrente == "revocar"
                ? await cliente.PostAsJsonAsync(destino,new { causa = "Otra", motivo = "Revisión", codigoOtp = "123456" })
                : await cliente.PostAsJsonAsync(destino,new { motivo = "Revisión", accionEsperada = "Entregar informe", revisionIndefinida = true });
            devolverReserva.TrySetResult();
            Assert.True(cambio.IsSuccessStatusCode);
            Assert.Equal(HttpStatusCode.Conflict,(await enCurso).StatusCode);
            var pendiente = await db.Renovaciones.AsNoTracking().SingleAsync();
            Assert.NotNull(pendiente.OperacionDeLiberacionId);
            Assert.NotNull(pendiente.ProximaLiberacionEn);
            Assert.Empty(await db.Bitacora.Where(x => x.TipoDeEvento == "BecaRenovada").ToListAsync());
            return;
        }
        if (denegar && esperado == "ReservaSolicitada")
        {
            Assert.Equal(sinOperacion ? HttpStatusCode.Accepted : HttpStatusCode.OK,(await cliente.PostAsync(aprobar,null)).StatusCode);
            Assert.Equal(1,consultas);
            return;
        }
        if (denegar)
        {
            Assert.Equal(HttpStatusCode.OK, (await cliente.PostAsJsonAsync(rechazar, new { motivo = "Sin presupuesto" })).StatusCode);
            Assert.Single(liberaciones);
            Assert.Equal("Rechazada", (await db.Renovaciones.AsNoTracking().SingleAsync()).Estado);
            await db.Renovaciones.ExecuteUpdateAsync(u => u.SetProperty(r => r.ProximaLiberacionEn,DateTimeOffset.MinValue));
            await using var recuperacion = api.Services.CreateAsyncScope();
            await recuperacion.ServiceProvider.GetRequiredService<Infrastructure.Renovaciones.RecuperarLiberacionesDeRenovacion>().EjecutarAsync(default);
            Assert.Equal(2, liberaciones.Count);
            Assert.Equal(liberaciones[0],liberaciones[1]);
            Assert.Equal(850m,(await db.Renovaciones.AsNoTracking().SingleAsync()).MontoLiberado);
            return;
        }
        Task<HttpResponseMessage>? otra = null;
        if (concurrente != null)
        {
            var destino = $"/api/seguimiento/becas/{becaId}/{concurrente}";
            otra = concurrente == "revocar"
                ? cliente.PostAsJsonAsync(destino,new { causa = "Otra", motivo = "Revisión", codigoOtp = "123456" })
                : cliente.PostAsJsonAsync(destino,new { motivo = "Revisión", accionEsperada = "Entregar informe", revisionIndefinida = true });
            await preparada.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }
        using var decision = await cliente.PostAsync(aprobar, null);
        continuar.TrySetResult();
        if (otra != null) Assert.Equal(HttpStatusCode.Conflict,(await otra).StatusCode);
        decision.StatusCode.Should().Be(HttpStatusCode.OK);
        (await decision.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("estado").GetString().Should().Be("Aprobada");
        llamadas.Should().Be(sinOperacion ? 2 : 1);
        Assert.Equal(2, (await db.OutboxMensajes.Where(x => x.Tipo == "RegistroDeBitacora").ToArrayAsync())
            .Count(x => x.Contenido.Contains("RenovacionAprobada") || x.Contenido.Contains("BecaRenovada")));
    }

    [Fact]
    public async Task Renovaciones_se_muestran_solo_al_becario_titular()
    {
        await using var host = await CrearHostAsync();
        var titular = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var renovacionId = Guid.NewGuid();
        var ruta = $"/api/seguimiento/becas/{becaId}/renovaciones";
        using var consulta = host.CreateClient();
        using var integracion = host.crearClienteIntegracion();
        var aceptacion = new
        {
            eventoId = Guid.NewGuid(), tipo = "OfertaAceptada",
            contenido = new
            {
                becaId, ofertaId = Guid.NewGuid(), becarioId = Guid.NewGuid(), personaId = titular,
                programaId = Guid.NewGuid(), universidadId = Guid.NewGuid(), periodoAcademicoId = Guid.NewGuid(),
                periodo = "2026-1", montoPorPeriodo = 900m, duracionEnPeriodos = 4, exigeCompromiso = false
            }
        };
        (await integracion.PostAsJsonAsync("/internos/eventos", aceptacion)).StatusCode.Should().Be(HttpStatusCode.OK);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
            db.Renovaciones.Add(new RenovacionFila
            {
                Id = renovacionId, BecaId = becaId, PeriodoAcademicoId = Guid.NewGuid(), Periodo = "2026-2",
                Monto = 850, Moneda = "USD", Estado = "PendienteDeEvaluacion"
            });
            await db.SaveChangesAsync();
        }

        (await consulta.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        consulta.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Postulante", titular));
        (await consulta.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        consulta.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Becario"));
        (await consulta.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await consulta.PostAsync(ruta, null)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        consulta.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Becario", titular));
        using var respuesta = await consulta.GetAsync(ruta);
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var datos = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        datos.GetProperty("periodosRestantes").GetInt32().Should().Be(3);
        datos.GetProperty("solicitudes")[0].GetProperty("id").GetGuid().Should().Be(renovacionId);
        datos.GetProperty("solicitudes")[0].GetProperty("estado").GetString().Should().Be("PendienteDeEvaluacion");
    }

    [Fact]
    public async Task Salud_responde_200_sin_autenticacion()
    {
        await using var host = await CrearHostAsync();
        using var client = host.CreateClient();

        using var respuesta = await client.GetAsync("/salud");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Receptor_de_eventos_exige_JWT_con_politica_Integracion()
    {
        await using var host = await CrearHostAsync();
        var sobre = new
        {
            eventoId = Guid.NewGuid(),
            tipo = "BecarioHabilitado",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            contenido = new { becarioId = Guid.NewGuid() }
        };

        using var anonimo = host.CreateClient();
        (await anonimo.PostAsJsonAsync("/internos/eventos", sobre))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var postulante = host.CreateClient();
        postulante.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", EmitirJwt("Postulante"));
        (await postulante.PostAsJsonAsync("/internos/eventos", sobre))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var integracion = host.crearClienteIntegracion();
        (await integracion.PostAsJsonAsync("/internos/eventos", sobre))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task OfertaAceptada_sin_periodo_lo_resuelve_en_Calendario_y_reintenta_con_503_si_Calendario_falla()
    {
        var calendarioDisponible = false;
        var periodoAcademicoId = Guid.NewGuid();

        await using var host = await CrearHostAsync(req =>
        {
            if (!calendarioDisponible)
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

            req.RequestUri!.AbsolutePath.Should().Be($"/api/calendario/periodos/{periodoAcademicoId}");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new
                {
                    id = periodoAcademicoId,
                    codigo = "2026-2",
                    fechaInicio = "2026-09-01",
                    fechaFin = "2026-12-31",
                    estado = "Actual"
                })
            };
        });

        using var client = host.crearClienteIntegracion();
        var eventoId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();

        // Payload exacto de Programas (PR #177 + PR #180): sin campo 'periodo' y con 'postulanteId'
        var sobreOferta = new
        {
            eventoId,
            tipo = "OfertaAceptada",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            contenido = new
            {
                ofertaId = Guid.NewGuid(),
                programaId = Guid.NewGuid(),
                cicloId = Guid.NewGuid(),
                postulacionId = Guid.NewGuid(),
                postulanteId,
                becaId,
                becarioId = Guid.NewGuid(),
                universidadId = Guid.NewGuid(),
                periodoAcademicoId,
                montoPorPeriodo = 1600m,
                duracionEnPeriodos = 8,
                condiciones = new[] { "Mantener promedio >= 16" },
                exigeCompromiso = true,
                actorId = postulanteId,
                actorRol = "Postulante"
            }
        };

        // 1) Calendario caído -> 503 Service Unavailable y NO marca el evento procesado
        using var rFallo = await client.PostAsJsonAsync("/internos/eventos", sobreOferta);
        rFallo.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
            (await db.EventosProcesados.AnyAsync(e => e.EventoId == eventoId)).Should().BeFalse();
        }

        // 2) Calendario operativo -> reintento con el mismo eventoId responde 200 OK, guarda postulanteId como PersonaId y periodo 2026-2
        calendarioDisponible = true;
        using var rExito = await client.PostAsJsonAsync("/internos/eventos", sobreOferta);
        rExito.StatusCode.Should().Be(HttpStatusCode.OK);

        using var rDetalle = await client.GetAsync($"/api/seguimiento/becas/{becaId}");
        rDetalle.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await rDetalle.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("periodo").GetString().Should().Be("2026-2");
        doc.RootElement.GetProperty("estado").GetString().Should().Be("Otorgada");

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
            var beca = await db.Becas.AsNoTracking().SingleAsync(b => b.Id == becaId);
            beca.PersonaId.Should().Be(postulanteId);
            beca.PeriodoActual.Should().Be("2026-2");
        }
    }

    [Fact]
    public async Task Consultas_de_beca_exigen_JWT_con_politica_Integracion()
    {
        await using var host = await CrearHostAsync();
        using var anonimo = host.CreateClient();
        var becaId = Guid.NewGuid();

        (await anonimo.GetAsync($"/api/seguimiento/becas/{becaId}/estado-para-pagos"))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonimo.GetAsync($"/api/seguimiento/becas/{becaId}"))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var sinRol = host.CreateClient();
        sinRol.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", EmitirJwt("Postulante"));
        (await sinRol.GetAsync($"/api/seguimiento/becas/{becaId}/estado-para-pagos"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var integracion = host.crearClienteIntegracion();
        (await integracion.GetAsync($"/api/seguimiento/becas/{becaId}/estado-para-pagos"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await integracion.GetAsync($"/api/seguimiento/becas/{becaId}"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Caso1_E2E_programa_con_compromiso_nace_Otorgada_y_pasa_a_Activa_con_CompromisoAprobado()
    {
        await using var host = await CrearHostAsync();
        using var client = host.crearClienteIntegracion();

        var becaId = Guid.NewGuid();
        var ofertaId = Guid.NewGuid();
        var becarioId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var universidadId = Guid.NewGuid();
        var periodoAcademicoId = Guid.NewGuid();

        // 1) Llega OfertaAceptada con exigeCompromiso = true (usando postulanteId como respaldo de personaId)
        using var rOferta = await client.PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(),
            tipo = "OfertaAceptada",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            correlacion = ofertaId.ToString(),
            contenido = new
            {
                ofertaId,
                programaId,
                postulanteId,
                becaId,
                becarioId,
                universidadId,
                periodoAcademicoId,
                periodo = "2026-1",
                montoPorPeriodo = 1850.50m,
                duracionEnPeriodos = 8,
                exigeCompromiso = true,
                actorId = postulanteId,
                actorRol = "Postulante"
            }
        });
        rOferta.StatusCode.Should().Be(HttpStatusCode.OK);

        // Verificar estado Otorgada como texto en ambos endpoints de lectura
        using var rEstado1 = await client.GetAsync($"/api/seguimiento/becas/{becaId}/estado-para-pagos");
        rEstado1.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var doc = JsonDocument.Parse(await rEstado1.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("becarioId").GetGuid().Should().Be(becarioId);
            doc.RootElement.GetProperty("estado").ValueKind.Should().Be(JsonValueKind.String);
            doc.RootElement.GetProperty("estado").GetString().Should().Be("Otorgada");
        }

        using var rDetalle1 = await client.GetAsync($"/api/seguimiento/becas/{becaId}");
        rDetalle1.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var doc = JsonDocument.Parse(await rDetalle1.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("estado").GetString().Should().Be("Otorgada");
            doc.RootElement.GetProperty("programaId").GetGuid().Should().Be(programaId);
            doc.RootElement.GetProperty("universidadId").GetGuid().Should().Be(universidadId);
            doc.RootElement.GetProperty("periodo").GetString().Should().Be("2026-1");
            doc.RootElement.GetProperty("montoAprobadoDelPeriodo").GetDecimal().Should().Be(1850.50m);
            doc.RootElement.GetProperty("compromisoExigido").GetBoolean().Should().BeTrue();
            doc.RootElement.GetProperty("compromisoAprobado").GetBoolean().Should().BeFalse();
            doc.RootElement.GetProperty("versionDeEstado").GetInt64().Should().Be(1);
        }

        // 2) Llega CompromisoAprobado con el mismo becaId
        var coordinadorId = Guid.NewGuid();
        using var rCompromiso = await client.PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(),
            tipo = "CompromisoAprobado",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            correlacion = becaId.ToString(),
            contenido = new
            {
                compromisoId = Guid.NewGuid(),
                becaId,
                becarioId,
                programaId,
                coordinadorId
            }
        });
        rCompromiso.StatusCode.Should().Be(HttpStatusCode.OK);

        using var rDetalle2 = await client.GetAsync($"/api/seguimiento/becas/{becaId}");
        rDetalle2.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var doc = JsonDocument.Parse(await rDetalle2.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("estado").GetString().Should().Be("Activa");
            doc.RootElement.GetProperty("compromisoAprobado").GetBoolean().Should().BeTrue();
            doc.RootElement.GetProperty("versionDeEstado").GetInt64().Should().Be(2);
        }

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        (await db.Bitacora.AsNoTracking().Select(b => b.TipoDeEvento).ToListAsync())
            .Should().BeEquivalentTo(["BecaOtorgada", "BecaActivada"]);
        (await db.OutboxMensajes.AsNoTracking().Select(o => o.Tipo).ToListAsync())
            .Should().BeEquivalentTo(["BecaOtorgada", "BecaActivada"]);
    }

    [Fact]
    public async Task Caso2_E2E_programa_sin_compromiso_queda_Activa_de_inmediato()
    {
        await using var host = await CrearHostAsync();
        using var client = host.crearClienteIntegracion();
        var becaId = Guid.NewGuid();

        using var rOferta = await client.PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(),
            tipo = "OfertaAceptada",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            contenido = new
            {
                ofertaId = Guid.NewGuid(),
                programaId = Guid.NewGuid(),
                personaId = Guid.NewGuid(),
                becaId,
                becarioId = Guid.NewGuid(),
                universidadId = Guid.NewGuid(),
                periodoAcademicoId = Guid.NewGuid(),
                periodo = "2026-2",
                montoPorPeriodo = 1400m,
                duracionEnPeriodos = 6,
                exigeCompromiso = false
            }
        });
        rOferta.StatusCode.Should().Be(HttpStatusCode.OK);

        using var rEstado = await client.GetAsync($"/api/seguimiento/becas/{becaId}/estado-para-pagos");
        rEstado.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await rEstado.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("estado").GetString().Should().Be("Activa");

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        (await db.OutboxMensajes.AsNoTracking().Select(o => o.Tipo).ToListAsync())
            .Should().BeEquivalentTo(["BecaOtorgada", "BecaActivada"]);
    }

    [Fact]
    public async Task CompromisoAprobado_fuera_de_orden_responde_503_sin_marcar_procesado_y_triunfa_al_reintentar()
    {
        await using var host = await CrearHostAsync();
        using var client = host.crearClienteIntegracion();

        var eventoCompromisoId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var becarioId = Guid.NewGuid();
        var programaId = Guid.NewGuid();

        var sobreCompromiso = new
        {
            eventoId = eventoCompromisoId,
            tipo = "CompromisoAprobado",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            contenido = new
            {
                compromisoId = Guid.NewGuid(),
                becaId,
                becarioId,
                programaId,
                coordinadorId = Guid.NewGuid()
            }
        };

        // 1) Llega antes de OfertaAceptada -> 503 Service Unavailable y NO queda en eventos_procesados
        using var rTemprano = await client.PostAsJsonAsync("/internos/eventos", sobreCompromiso);
        rTemprano.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
            (await db.EventosProcesados.AnyAsync(e => e.EventoId == eventoCompromisoId)).Should().BeFalse();
        }

        // 2) Llega OfertaAceptada -> 200 OK (Otorgada)
        using var rOferta = await client.PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(),
            tipo = "OfertaAceptada",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            contenido = new
            {
                ofertaId = Guid.NewGuid(),
                programaId,
                postulanteId = Guid.NewGuid(),
                becaId,
                becarioId,
                universidadId = Guid.NewGuid(),
                periodoAcademicoId = Guid.NewGuid(),
                periodo = "2026-1",
                montoPorPeriodo = 1500m,
                duracionEnPeriodos = 8,
                exigeCompromiso = true
            }
        });
        rOferta.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3) Reintento del mismo eventoId de CompromisoAprobado -> ahora responde 200 OK y activa la beca
        using var rReintento = await client.PostAsJsonAsync("/internos/eventos", sobreCompromiso);
        rReintento.StatusCode.Should().Be(HttpStatusCode.OK);

        using var rEstado = await client.GetAsync($"/api/seguimiento/becas/{becaId}/estado-para-pagos");
        using var doc = JsonDocument.Parse(await rEstado.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("estado").GetString().Should().Be("Activa");
    }

    [Fact]
    public async Task Receptor_rechaza_400_si_faltan_campos_obligatorios_e_ignora_200_eventos_no_suscritos()
    {
        await using var host = await CrearHostAsync();
        using var client = host.crearClienteIntegracion();

        // Falta universidadId y periodo -> 400 Bad Request
        using var rIncompleto = await client.PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(),
            tipo = "OfertaAceptada",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            contenido = new
            {
                ofertaId = Guid.NewGuid(),
                programaId = Guid.NewGuid(),
                postulanteId = Guid.NewGuid(),
                becaId = Guid.NewGuid(),
                becarioId = Guid.NewGuid(),
                periodoAcademicoId = Guid.NewGuid(),
                montoPorPeriodo = 1500m,
                duracionEnPeriodos = 8,
                exigeCompromiso = true
            }
        });
        rIncompleto.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Evento de otra índole en EVENTOS_DESTINOS -> 200 OK ignorado sin bloquear el outbox emisor
        using var rAjeno = await client.PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(),
            tipo = "BecarioHabilitado",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            contenido = new { becarioId = Guid.NewGuid() }
        });
        rAjeno.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<FabricaApiPrueba> CrearHostAsync(
        Func<HttpRequestMessage, HttpResponseMessage>? simuladorCalendario = null)
    {
        var nombreDb = $"api_e2e_{Guid.NewGuid():N}";
        await using (var adminConn = new NpgsqlConnection(postgres.CadenaBase))
        {
            await adminConn.OpenAsync();
            await using var cmd = adminConn.CreateCommand();
            cmd.CommandText = $"CREATE DATABASE \"{nombreDb}\" TEMPLATE \"{PostgresFixture.BasePlantilla}\";";
            await cmd.ExecuteNonQueryAsync();
        }

        var cs = new NpgsqlConnectionStringBuilder(postgres.CadenaBase) { Database = nombreDb }.ConnectionString;
        return new FabricaApiPrueba(cs, rol => EmitirJwt(rol), simuladorCalendario);
    }

    private static string EmitirJwt(string rolRealm, Guid? sujeto = null, string? azp = null, bool otp = false)
    {
        var realmAccessJson = JsonSerializer.Serialize(new { roles = new[] { rolRealm } });
        var claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Sub, (sujeto ?? Guid.NewGuid()).ToString()),
            new Claim("realm_access", realmAccessJson, JsonClaimValueTypes.Json),
        };
        if (azp is not null)
            claims.Add(new Claim("azp", azp));
        if (otp)
        {
            claims.Add(new Claim("amr", "pwd"));
            claims.Add(new Claim("amr", "OTP"));
        }

        var credenciales = new SigningCredentials(ClaveFirma, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: IssuerPrueba,
            audience: AudienciaPrueba,
            claims: claims,
            notBefore: DateTime.UtcNow.AddMinutes(-1),
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: credenciales);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed class FabricaApiPrueba(
        string cadenaDeConexion,
        Func<string, string> emitirJwt,
        Func<HttpRequestMessage, HttpResponseMessage>? simuladorCalendario)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, cfg) =>
            {
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:GestionDeBecas"] = cadenaDeConexion,
                    ["GestionDeBecas:AplicarMigracionesAlIniciar"] = "true",
                    ["Hangfire:Habilitado"] = "false",
                    ["KEYCLOAK_URL"] = "http://keycloak-test",
                    ["KEYCLOAK_REALM"] = "ascenso",
                    ["KEYCLOAK_AUDIENCIA"] = AudienciaPrueba,
                    ["AREA7_CALENDARIO_URL"] = "http://calendario-test:8080",
                });
            });

            builder.ConfigureServices(services =>
            {
                if (simuladorCalendario is not null)
                {
                    services.AddHttpClient(ConsultaDePeriodosHttp.NombreHttpClient)
                        .ConfigurePrimaryHttpMessageHandler(() => new SimuladorHttpHandler(simuladorCalendario));
                }

                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opts =>
                {
                    opts.Authority = null;
                    opts.MetadataAddress = null!;
                    opts.RequireHttpsMetadata = false;
                    opts.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = IssuerPrueba,
                        ValidateAudience = true,
                        ValidAudience = AudienciaPrueba,
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = ClaveFirma,
                        ValidateLifetime = true,
                    };
                });
            });
        }

        public HttpClient crearClienteIntegracion()
        {
            var client = CreateClient();
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", emitirJwt("Integracion"));
            return client;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
                NpgsqlConnection.ClearPool(new NpgsqlConnection(cadenaDeConexion));
        }
    }

    private sealed class SimuladorDePresupuesto(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            responder(request);
    }

    private sealed class SimuladorHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
