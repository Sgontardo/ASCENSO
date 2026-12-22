using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Comunicaciones.Api.TiempoReal;
using Ascenso.Comunicaciones.Application.Consultas;
using Ascenso.Comunicaciones.Application.Recordatorios;
using Ascenso.Comunicaciones.Infrastructure.Consultas;
using Ascenso.Comunicaciones.Infrastructure.Mensajeria;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Ascenso.Comunicaciones.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Comunicaciones.Integration.Tests.Consultas;

/// <summary>
/// HU-65 y HU-66 de punta a punta: la postulación llega con el sobre de Postulaciones, el postulante abre la consulta,
/// el Coordinador del programa la ve en su bandeja y la responde, y el cambio llega por el hub sin recargar.
/// </summary>
public sealed class ConsultasTests : IClassFixture<ApiDePrueba>
{
    private const string Bandeja = "api/comunicaciones/consultas/bandeja";
    private static readonly byte[] Pdf = "%PDF-1.7 constancia de estudios"u8.ToArray();

    private readonly ApiDePrueba _api;

    public ConsultasTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task ElPostulanteAbreLaConsulta_ElCoordinadorLaVeYResponde_YElCambioLlegaEnTiempoReal()
    {
        var (cuenta, postulacion) = await PostulacionRecibida();
        var postulante = _api.ClienteDe("Postulante", sujeto: cuenta);
        var coordinador = _api.ClienteDe("Coordinador", sujeto: ApiDePrueba.CoordinadorDelPrograma);

        await using var hubDelPostulante = Conexion("Postulante", cuenta);
        var recibidos = new List<CambioDeConsultaDto>();
        var llegoRespuesta = new TaskCompletionSource();
        hubDelPostulante.On<CambioDeConsultaDto>(HubDeConsultas.MetodoConsultaActualizada, cambio =>
        {
            lock (recibidos) recibidos.Add(cambio);
            if (cambio.Mensaje?.DeLaFundacion == true) llegoRespuesta.TrySetResult();
        });
        await hubDelPostulante.StartAsync();

        var respuesta = await postulante.PostAsync("api/comunicaciones/consultas",
            Formulario(("tipoDeExpediente", "Postulacion"), ("expedienteId", postulacion.ToString()), ("asunto", "Documento pendiente"),
                ("texto", "¿Qué documento me falta?")));
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        var consulta = (await respuesta.Content.ReadFromJsonAsync<ConsultaDto>(ApiJson.Opciones))!;
        consulta.Estado.Should().Be("Abierta");
        consulta.ProgramaId.Should().Be(ApiDePrueba.ProgramaConCoordinador);

        (await Bandeja_(coordinador)).Should().Contain(c => c.Id == consulta.Id && c.Estado == "Abierta");
        await Despachar();
        (await NotificacionesDe(ApiDePrueba.CoordinadorDelPrograma))
            .Should().Contain(n => n.Tipo == "ConsultaRecibida" && n.Contenido.Enlace == $"/consultas/{consulta.Id}");

        (await coordinador.PostAsync($"api/comunicaciones/consultas/{consulta.Id}/respuestas",
                Formulario(("texto", "Le falta la constancia de estudios."))))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        await llegoRespuesta.Task.WaitAsync(TimeSpan.FromSeconds(10));
        lock (recibidos)
            recibidos.Should().Contain(c => c.ConsultaId == consulta.Id && c.Estado == "Respondida");

        var vista = await postulante.GetFromJsonAsync<ConsultaDto>($"api/comunicaciones/consultas/{consulta.Id}", ApiJson.Opciones);
        vista!.Estado.Should().Be("Respondida");
        vista.Mensajes.Should().HaveCount(2).And.Contain(m => m.DeLaFundacion && m.Texto.Contains("constancia"));
        await Despachar();
        (await NotificacionesDe(cuenta)).Should().Contain(n => n.Tipo == "ConsultaRespondida");

        (await postulante.GetFromJsonAsync<List<ResumenDeConsultaDto>>("api/comunicaciones/consultas/mias", ApiJson.Opciones))!
            .Should().ContainSingle(c => c.Id == consulta.Id);
    }

    [Fact]
    public async Task NadiePuedeConsultarSobreUnExpedienteAjenoNiVerUnaConsultaAjena()
    {
        var (cuenta, postulacion) = await PostulacionRecibida();
        var otro = _api.ClienteDe("Postulante");

        (await otro.PostAsync("api/comunicaciones/consultas", Formulario(("tipoDeExpediente", "Postulacion"),
                ("expedienteId", postulacion.ToString()), ("asunto", "Consulta ajena"), ("texto", "Hola"))))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

        var consulta = await Abrir(_api.ClienteDe("Postulante", sujeto: cuenta), postulacion);
        (await otro.GetAsync($"api/comunicaciones/consultas/{consulta.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await otro.PostAsync($"api/comunicaciones/consultas/{consulta.Id}/mensajes", Formulario(("texto", "intruso"))))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await otro.PostAsync($"api/comunicaciones/consultas/{consulta.Id}/respuestas", Formulario(("texto", "intruso"))))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _api.CreateClient().GetAsync("api/comunicaciones/consultas/mias")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ReintentarConElMismoIdCliente_NoDuplicaLaConsultaNiElMensaje()
    {
        var (cuenta, postulacion) = await PostulacionRecibida();
        var postulante = _api.ClienteDe("Postulante", sujeto: cuenta);
        var idCliente = Guid.NewGuid();

        var primera = await Abrir(postulante, postulacion, idCliente);
        var segunda = await Abrir(postulante, postulacion, idCliente);
        segunda.Id.Should().Be(primera.Id);

        var idMensaje = Guid.NewGuid().ToString();
        for (var i = 0; i < 2; i++)
            (await postulante.PostAsync($"api/comunicaciones/consultas/{primera.Id}/mensajes",
                Formulario(("texto", "Agrego un dato"), ("idCliente", idMensaje)))).StatusCode.Should().Be(HttpStatusCode.OK);

        var vista = await postulante.GetFromJsonAsync<ConsultaDto>($"api/comunicaciones/consultas/{primera.Id}", ApiJson.Opciones);
        vista!.Mensajes.Should().HaveCount(2);
        (await postulante.GetFromJsonAsync<List<ResumenDeConsultaDto>>("api/comunicaciones/consultas/mias", ApiJson.Opciones))!
            .Should().ContainSingle();
    }

    [Fact]
    public async Task ElAdjuntoSeGuardaYSeDescarga_YUnArchivoNoPermitidoSeRechaza()
    {
        var (cuenta, postulacion) = await PostulacionRecibida();
        var postulante = _api.ClienteDe("Postulante", sujeto: cuenta);

        var formulario = Formulario(("tipoDeExpediente", "Postulacion"), ("expedienteId", postulacion.ToString()),
            ("asunto", "Constancia"), ("texto", "Adjunto la constancia."));
        formulario.Add(Archivo(Pdf, "application/pdf"), "adjunto", "constancia.pdf");
        var respuesta = await postulante.PostAsync("api/comunicaciones/consultas", formulario);
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        var consulta = (await respuesta.Content.ReadFromJsonAsync<ConsultaDto>(ApiJson.Opciones))!;
        var mensaje = consulta.Mensajes.Single();
        mensaje.Adjunto!.Nombre.Should().Be("constancia.pdf");

        var descarga = await _api.ClienteDe("Coordinador", sujeto: ApiDePrueba.CoordinadorDelPrograma)
            .GetAsync($"api/comunicaciones/consultas/{consulta.Id}/mensajes/{mensaje.Id}/adjunto");
        descarga.StatusCode.Should().Be(HttpStatusCode.OK);
        descarga.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        (await descarga.Content.ReadAsByteArrayAsync()).Should().Equal(Pdf);
        (await _api.ClienteDe("Postulante").GetAsync($"api/comunicaciones/consultas/{consulta.Id}/mensajes/{mensaje.Id}/adjunto"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

        var falso = Formulario(("texto", "Otro archivo"));
        falso.Add(Archivo("MZ ejecutable"u8.ToArray(), "application/pdf"), "adjunto", "programa.pdf");
        var rechazo = await postulante.PostAsync($"api/comunicaciones/consultas/{consulta.Id}/mensajes", falso);
        rechazo.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await rechazo.Content.ReadFromJsonAsync<ProblemDetails>())!.Title.Should().Be("Validacion.AdjuntoDeConsulta");
    }

    [Fact]
    public async Task ElSolicitanteReabreAlEscribir_YCerradaNoAdmiteMasMensajes()
    {
        var (cuenta, postulacion) = await PostulacionRecibida();
        var postulante = _api.ClienteDe("Postulante", sujeto: cuenta);
        var coordinador = _api.ClienteDe("Coordinador", sujeto: ApiDePrueba.CoordinadorDelPrograma);
        var consulta = await Abrir(postulante, postulacion);

        await coordinador.PostAsync($"api/comunicaciones/consultas/{consulta.Id}/respuestas", Formulario(("texto", "Respuesta")));
        await postulante.PostAsync($"api/comunicaciones/consultas/{consulta.Id}/mensajes", Formulario(("texto", "Tengo otra duda")));
        (await Bandeja_(coordinador, "?estado=Abierta")).Should().Contain(c => c.Id == consulta.Id);

        (await coordinador.PostAsync($"api/comunicaciones/consultas/{consulta.Id}/cierre", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        var cerrada = await postulante.GetFromJsonAsync<ConsultaDto>($"api/comunicaciones/consultas/{consulta.Id}", ApiJson.Opciones);
        cerrada!.Estado.Should().Be("Cerrada");
        cerrada.AdmiteMensajes.Should().BeFalse();
        cerrada.Aviso.Should().NotBeNullOrWhiteSpace();

        var rechazo = await postulante.PostAsync($"api/comunicaciones/consultas/{consulta.Id}/mensajes", Formulario(("texto", "¿Sigue ahí?")));
        rechazo.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await rechazo.Content.ReadFromJsonAsync<ProblemDetails>())!.Title.Should().Be("Consulta.Cerrada");
        (await Bandeja_(coordinador, "?estado=Abierta")).Should().NotContain(c => c.Id == consulta.Id);
        (await Bandeja_(coordinador, "?estado=Cerrada")).Should().Contain(c => c.Id == consulta.Id);
        (await coordinador.GetAsync($"{Bandeja}?estado=Pendiente")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task LaBandejaSoloMuestraLasDelProgramaDelCoordinador_YLaDerivadaLaVeElAdministradorFinanciero()
    {
        var (cuenta, postulacion) = await PostulacionRecibida();
        var consulta = await Abrir(_api.ClienteDe("Postulante", sujeto: cuenta), postulacion);
        var otroCoordinador = _api.ClienteDe("Coordinador");
        var financiero = _api.ClienteDe("AdministradorFinanciero", sujeto: ApiDePrueba.AdministradorFinanciero);
        var coordinador = _api.ClienteDe("Coordinador", sujeto: ApiDePrueba.CoordinadorDelPrograma);

        (await Bandeja_(otroCoordinador)).Should().NotContain(c => c.Id == consulta.Id);
        (await otroCoordinador.PostAsync($"api/comunicaciones/consultas/{consulta.Id}/respuestas", Formulario(("texto", "No es mía"))))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Bandeja_(financiero)).Should().NotContain(c => c.Id == consulta.Id);
        (await Bandeja_(coordinador, $"?programaId={Guid.NewGuid()}")).Should().NotContain(c => c.Id == consulta.Id);
        (await _api.ClienteDe("Postulante", sujeto: cuenta).GetAsync(Bandeja)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await coordinador.PostAsJsonAsync($"api/comunicaciones/consultas/{consulta.Id}/derivacion", new { rol = "Direccion" }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await coordinador.PostAsJsonAsync($"api/comunicaciones/consultas/{consulta.Id}/derivacion",
            new { rol = "AdministradorFinanciero" })).StatusCode.Should().Be(HttpStatusCode.OK);

        (await Bandeja_(financiero)).Should().Contain(c => c.Id == consulta.Id && c.DerivadaA == "AdministradorFinanciero");
        (await financiero.PostAsync($"api/comunicaciones/consultas/{consulta.Id}/respuestas", Formulario(("texto", "El pago sale el lunes."))))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        await Despachar();
        (await NotificacionesDe(ApiDePrueba.AdministradorFinanciero)).Should().Contain(n => n.Tipo == "ConsultaDerivada");
    }

    [Fact]
    public async Task ConConflictoDeInteres_ElCoordinadorNoLaVe_SinAlternoSeAvisaALaDireccion_YElAlternoLaAtiende()
    {
        var (cuenta, postulacion) = await PostulacionRecibida();
        await PublicarDelArea2("ConflictoDeInteresDeclarado",
            new { declaranteId = ApiDePrueba.CoordinadorDelPrograma, postulanteId = cuenta, motivo = "familiar" });
        await ProcesarBandeja();
        var coordinador = _api.ClienteDe("Coordinador", sujeto: ApiDePrueba.CoordinadorDelPrograma);

        var consulta = await Abrir(_api.ClienteDe("Postulante", sujeto: cuenta), postulacion);
        (await Bandeja_(coordinador)).Should().NotContain(c => c.Id == consulta.Id);
        (await coordinador.GetAsync($"api/comunicaciones/consultas/{consulta.Id}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await Despachar();
        (await NotificacionesDe(ApiDePrueba.UsuarioDeDireccion)).Should().Contain(n => n.Tipo == "ConsultaRecibidaSinResponsable");
        (await NotificacionesDe(ApiDePrueba.CoordinadorDelPrograma))
            .Should().NotContain(n => n.Contenido.Enlace == $"/consultas/{consulta.Id}");

        var alterno = Guid.NewGuid();
        await PublicarDelArea2("ResponsableReasignado",
            new { postulanteId = cuenta, alternoId = alterno, responsableOriginalId = ApiDePrueba.CoordinadorDelPrograma });
        await ProcesarBandeja();
        var clienteDelAlterno = _api.ClienteDe("Coordinador", sujeto: alterno);
        (await Bandeja_(clienteDelAlterno)).Should().ContainSingle(c => c.Id == consulta.Id);
        (await clienteDelAlterno.PostAsync($"api/comunicaciones/consultas/{consulta.Id}/respuestas", Formulario(("texto", "La atiendo yo."))))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task UnaConsultaSinRespuestaPasadoElLimiteSeResaltaYSeAvisaUnaSolaVez()
    {
        var (cuenta, postulacion) = await PostulacionRecibida();
        var consulta = await Abrir(_api.ClienteDe("Postulante", sujeto: cuenta), postulacion);
        var coordinador = _api.ClienteDe("Coordinador", sujeto: ApiDePrueba.CoordinadorDelPrograma);

        (await coordinador.PutAsJsonAsync(
                $"api/comunicaciones/programas/{ApiDePrueba.ProgramaConCoordinador}/politica-de-comunicacion/dias-sin-respuesta", new { dias = 0 }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Bandeja_(coordinador)).Single(c => c.Id == consulta.Id).Resaltada.Should().BeFalse();

        await using (var alcance = _api.Services.CreateAsyncScope())
            await alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>().Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE comunicaciones.consulta SET esperando_desde = {DateTimeOffset.UtcNow.AddDays(-14)} WHERE id = {consulta.Id}");

        var trabajo = _api.Services.GetRequiredService<TrabajoConsultasSinRespuesta>();
        (await trabajo.Ejecutar()).Should().BeGreaterThanOrEqualTo(1);
        await trabajo.Ejecutar();
        var fila = (await Bandeja_(coordinador)).Single(c => c.Id == consulta.Id);
        fila.Resaltada.Should().BeTrue();
        fila.DiasHabilesSinRespuesta.Should().BeGreaterThanOrEqualTo(9);

        await Despachar();
        (await NotificacionesDe(ApiDePrueba.CoordinadorDelPrograma))
            .Where(n => n.Tipo == "ConsultaSinRespuesta" && n.Contenido.Enlace == $"/consultas/{consulta.Id}").Should().ContainSingle();
    }

    private async Task<(Guid Cuenta, Guid Postulacion)> PostulacionRecibida()
    {
        var (cuenta, postulacion) = (Guid.NewGuid(), Guid.NewGuid());
        // Sobre de Postulaciones (Área 1): el actor es la cuenta del postulante y el programa viaja fuera de los datos.
        var sobre = new
        {
            eventoId = Guid.NewGuid(), nombre = "PostulacionRecibida", version = 1, origen = "Ascenso.Postulaciones",
            ocurridoEn = DateTimeOffset.UtcNow, actor = cuenta, programaId = ApiDePrueba.ProgramaConCoordinador, personaId = cuenta,
            datos = new { postulacionId = postulacion }
        };
        (await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", sobre)).StatusCode.Should().Be(HttpStatusCode.OK);
        await ProcesarBandeja();
        return (cuenta, postulacion);
    }

    private async Task PublicarDelArea2(string tipo, object contenido) =>
        (await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", new
        {
            eventoId = Guid.NewGuid(), tipo, origen = "Ascenso.Administracion", ocurridoEn = DateTimeOffset.UtcNow, correlacion = "prueba", contenido
        })).StatusCode.Should().Be(HttpStatusCode.OK);

    private static async Task<ConsultaDto> Abrir(HttpClient cliente, Guid postulacion, Guid? idCliente = null)
    {
        var campos = new List<(string, string)>
        {
            ("tipoDeExpediente", "Postulacion"), ("expedienteId", postulacion.ToString()), ("asunto", "Consulta de prueba"), ("texto", "Hola")
        };
        if (idCliente is { } id) campos.Add(("idCliente", id.ToString()));
        var respuesta = await cliente.PostAsync("api/comunicaciones/consultas", Formulario(campos.ToArray()));
        respuesta.IsSuccessStatusCode.Should().BeTrue(await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<ConsultaDto>(ApiJson.Opciones))!;
    }

    private static async Task<List<ResumenDeConsultaDto>> Bandeja_(HttpClient cliente, string filtro = "")
    {
        var respuesta = await cliente.GetAsync(Bandeja + filtro);
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<List<ResumenDeConsultaDto>>(ApiJson.Opciones))!;
    }

    private static MultipartFormDataContent Formulario(params (string Nombre, string Valor)[] campos)
    {
        var formulario = new MultipartFormDataContent();
        foreach (var (nombre, valor) in campos) formulario.Add(new StringContent(valor), nombre);
        return formulario;
    }

    private static ByteArrayContent Archivo(byte[] contenido, string tipo)
    {
        var archivo = new ByteArrayContent(contenido);
        archivo.Headers.ContentType = new MediaTypeHeaderValue(tipo);
        return archivo;
    }

    private Task ProcesarBandeja() => _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes();

    private Task Despachar() => _api.Services.GetRequiredService<DespachadorDeOutbox>().ProcesarPendientesAsync();

    private async Task<List<Domain.Notificaciones.Notificacion>> NotificacionesDe(Guid cuenta)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var todas = await alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>().Notificaciones.AsNoTracking().ToListAsync();
        return todas.Where(n => n.Destinatario.CuentaId.Valor == cuenta).ToList();
    }

    private HubConnection Conexion(string rol, Guid sujeto)
    {
        var token = ApiDePrueba.Token(new[] { rol }, sujeto: sujeto);
        return new HubConnectionBuilder()
            .WithUrl(new Uri(_api.Server.BaseAddress, HubDeConsultas.Ruta.TrimStart('/')), opciones =>
            {
                opciones.Transports = HttpTransportType.LongPolling;
                opciones.HttpMessageHandlerFactory = _ => _api.Server.CreateHandler();
                opciones.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .AddJsonProtocol(json => json.PayloadSerializerOptions = ApiJson.Opciones)
            .Build();
    }
}
