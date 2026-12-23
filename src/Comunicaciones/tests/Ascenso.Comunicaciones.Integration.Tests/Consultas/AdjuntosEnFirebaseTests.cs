using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Ascenso.Comunicaciones.Application.Consultas;
using Ascenso.Comunicaciones.Infrastructure.Mensajeria;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Ascenso.Comunicaciones.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Comunicaciones.Integration.Tests.Consultas;

/// <summary>
/// Tarea 1.4 · Tareas 5.1/5.2: adjuntos de consultas en IAlmacenDeArchivos con clave sanitizada, fallos 503 sin
/// confirmar transacciones, 404 si el objeto no existe y migración sin la tabla bytea.
/// </summary>
public sealed class AdjuntosEnFirebaseTests : IClassFixture<ApiDePrueba>
{
    private static readonly byte[] Pdf = "%PDF-1.7 constancia de estudios"u8.ToArray();

    private readonly ApiDePrueba _api;

    public AdjuntosEnFirebaseTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task Adjunto_Subida_SeGuardaConClaveSanitizadaYSeDescarga()
    {
        var (cuenta, postulacion) = await PostulacionRecibida();
        var postulante = _api.ClienteDe("Postulante", sujeto: cuenta);
        var respuesta = await postulante.PostAsync("api/comunicaciones/consultas",
            Formulario(("tipoDeExpediente", "Postulacion"), ("expedienteId", postulacion.ToString()),
                ("asunto", "Constancia"), ("texto", "Adjunto la constancia."), ("adjunto", Pdf, "constancia.pdf")));
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created, await respuesta.Content.ReadAsStringAsync());
        var consulta = (await respuesta.Content.ReadFromJsonAsync<ConsultaDto>(ApiJson.Opciones))!;
        var mensaje = consulta.Mensajes.Single();
        var adjuntoId = mensaje.Adjunto!.Id;
        var claveEsperada = $"comunicaciones/consultas/{consulta.Id:D}/{adjuntoId:D}";

        _api.Almacen.Rutas.Should().Contain(claveEsperada);
        _api.Almacen.Rutas.Should().OnlyContain(r => !r.Contains("constancia"));

        var descarga = await _api.ClienteDe("Coordinador", sujeto: ApiDePrueba.CoordinadorDelPrograma)
            .GetAsync($"api/comunicaciones/consultas/{consulta.Id}/mensajes/{mensaje.Id}/adjunto");
        descarga.StatusCode.Should().Be(HttpStatusCode.OK);
        (await descarga.Content.ReadAsByteArrayAsync()).Should().Equal(Pdf);
    }

    [Fact]
    public async Task SiElAlmacenFallaAlAbrirConsulta_Devuelve503SinConfirmarLaConsulta()
    {
        var (cuenta, postulacion) = await PostulacionRecibida();
        var postulante = _api.ClienteDe("Postulante", sujeto: cuenta);
        _api.Almacen.FallarGuardar = true;
        try
        {
            var respuesta = await postulante.PostAsync("api/comunicaciones/consultas",
                Formulario(("tipoDeExpediente", "Postulacion"), ("expedienteId", postulacion.ToString()),
                    ("asunto", "Constancia"), ("texto", "Adjunto la constancia."), ("adjunto", Pdf, "constancia.pdf")));

            respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!.Title
                .Should().Be("Integracion.AlmacenDeArchivosNoDisponible");
        }
        finally
        {
            _api.Almacen.FallarGuardar = false;
        }

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        (await db.Consultas.AsNoTracking().CountAsync(c => c.ExpedienteId == postulacion)).Should().Be(0);
    }

    [Fact]
    public async Task SiElAlmacenFallaAlEscribir_Devuelve503SinConfirmarElMensaje()
    {
        var (cuenta, postulacion) = await PostulacionRecibida();
        var postulante = _api.ClienteDe("Postulante", sujeto: cuenta);
        var consulta = await Abrir(postulante, postulacion);
        _api.Almacen.FallarGuardar = true;
        try
        {
            var respuesta = await postulante.PostAsync($"api/comunicaciones/consultas/{consulta.Id}/mensajes",
                Formulario(("texto", "Agrego la constancia."), ("adjunto", Pdf, "constancia.pdf")));

            respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!.Title
                .Should().Be("Integracion.AlmacenDeArchivosNoDisponible");
        }
        finally
        {
            _api.Almacen.FallarGuardar = false;
        }

        var vista = await postulante.GetFromJsonAsync<ConsultaDto>($"api/comunicaciones/consultas/{consulta.Id}", ApiJson.Opciones);
        vista!.Mensajes.Should().ContainSingle();
    }

    [Fact]
    public async Task SiElAlmacenFallaAlResponder_Devuelve503SinConfirmarLaRespuesta()
    {
        var (cuenta, postulacion) = await PostulacionRecibida();
        var postulante = _api.ClienteDe("Postulante", sujeto: cuenta);
        var coordinador = _api.ClienteDe("Coordinador", sujeto: ApiDePrueba.CoordinadorDelPrograma);
        var consulta = await Abrir(postulante, postulacion);
        _api.Almacen.FallarGuardar = true;
        try
        {
            var respuesta = await coordinador.PostAsync($"api/comunicaciones/consultas/{consulta.Id}/respuestas",
                Formulario(("texto", "Le envío la constancia."), ("adjunto", Pdf, "constancia.pdf")));

            respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!.Title
                .Should().Be("Integracion.AlmacenDeArchivosNoDisponible");
        }
        finally
        {
            _api.Almacen.FallarGuardar = false;
        }

        var vista = await postulante.GetFromJsonAsync<ConsultaDto>($"api/comunicaciones/consultas/{consulta.Id}", ApiJson.Opciones);
        vista!.Estado.Should().Be("Abierta");
        vista.Mensajes.Should().ContainSingle();
    }

    [Fact]
    public async Task SiFallaLaLecturaDelAdjunto_Devuelve503YSiNoExiste_Devuelve404()
    {
        var (cuenta, postulacion) = await PostulacionRecibida();
        var postulante = _api.ClienteDe("Postulante", sujeto: cuenta);
        var respuesta = await postulante.PostAsync("api/comunicaciones/consultas",
            Formulario(("tipoDeExpediente", "Postulacion"), ("expedienteId", postulacion.ToString()),
                ("asunto", "Constancia"), ("texto", "Adjunto la constancia."), ("adjunto", Pdf, "constancia.pdf")));
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        var consulta = (await respuesta.Content.ReadFromJsonAsync<ConsultaDto>(ApiJson.Opciones))!;
        var mensaje = consulta.Mensajes.Single();
        var url = $"api/comunicaciones/consultas/{consulta.Id}/mensajes/{mensaje.Id}/adjunto";
        var coordinador = _api.ClienteDe("Coordinador", sujeto: ApiDePrueba.CoordinadorDelPrograma);

        _api.Almacen.FallarLeer = true;
        try
        {
            var fallo = await coordinador.GetAsync(url);
            fallo.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            (await fallo.Content.ReadFromJsonAsync<ProblemDetails>())!.Title
                .Should().Be("Integracion.AlmacenDeArchivosNoDisponible");
        }
        finally
        {
            _api.Almacen.FallarLeer = false;
        }

        var clave = $"comunicaciones/consultas/{consulta.Id:D}/{mensaje.Adjunto!.Id:D}";
        (await _api.Almacen.EliminarAsync(clave)).EsExito.Should().BeTrue();
        (await coordinador.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Migracion_Aplicada_EliminaLaTablaByteaYAgregaLaColumnaTelefono()
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();

        var tablasBytea = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*)::int AS \"Value\" FROM information_schema.tables " +
            "WHERE table_schema = 'comunicaciones' AND table_name = 'adjunto_de_consulta'").SingleAsync();
        var columnasTelefono = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*)::int AS \"Value\" FROM information_schema.columns " +
            "WHERE table_schema = 'comunicaciones' AND table_name = 'notificacion' " +
            "AND column_name = 'destinatario_telefono' AND is_nullable = 'YES' " +
            "AND character_maximum_length = 30").SingleAsync();

        tablasBytea.Should().Be(0);
        columnasTelefono.Should().Be(1);
    }

    private async Task<(Guid Cuenta, Guid Postulacion)> PostulacionRecibida()
    {
        var (cuenta, postulacion) = (Guid.NewGuid(), Guid.NewGuid());
        var sobre = new
        {
            eventoId = Guid.NewGuid(), nombre = "PostulacionRecibida", version = 1, origen = "Ascenso.Postulaciones",
            ocurridoEn = DateTimeOffset.UtcNow, actor = cuenta, programaId = ApiDePrueba.ProgramaConCoordinador, personaId = cuenta,
            datos = new { postulacionId = postulacion }
        };
        (await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", sobre)).StatusCode.Should().Be(HttpStatusCode.OK);
        await _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes();
        return (cuenta, postulacion);
    }

    private static async Task<ConsultaDto> Abrir(HttpClient cliente, Guid postulacion)
    {
        var respuesta = await cliente.PostAsync("api/comunicaciones/consultas",
            Formulario(("tipoDeExpediente", "Postulacion"), ("expedienteId", postulacion.ToString()),
                ("asunto", "Consulta de prueba"), ("texto", "Hola")));
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<ConsultaDto>(ApiJson.Opciones))!;
    }

    private static MultipartFormDataContent Formulario(params object[] campos)
    {
        var formulario = new MultipartFormDataContent();
        foreach (var campo in campos)
        {
            switch (campo)
            {
                case (string nombre, string valor):
                    formulario.Add(new StringContent(valor), nombre);
                    break;
                case (string nombre, byte[] contenido, string archivo):
                    var parte = new ByteArrayContent(contenido);
                    parte.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
                    formulario.Add(parte, nombre, archivo);
                    break;
            }
        }
        return formulario;
    }
}
