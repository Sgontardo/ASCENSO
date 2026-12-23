using System.Net;
using System.Net.Http.Json;
using Ascenso.Comunicaciones.Application.Recordatorios;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using Ascenso.Comunicaciones.Infrastructure.Mensajeria;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Ascenso.Comunicaciones.Infrastructure.Recordatorios;
using Ascenso.Comunicaciones.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Comunicaciones.Integration.Tests.Recordatorios;

/// <summary>HU-63 de punta a punta: el evento abre el plazo, el proceso diario lo recuerda una sola vez y cumplirlo lo detiene.</summary>
public sealed class RecordatoriosTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public RecordatoriosTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task UnaOfertaQueVenceEnSieteDias_SeRecuerdaUnaSolaVezYAlResponderNoSeVuelveARecordar()
    {
        var oferta = Guid.NewGuid();
        var postulante = Guid.NewGuid();
        var programa = Guid.NewGuid();
        // Las antelaciones se cuentan en días de la Fundación: el límite va a mediodía de dentro de siete días locales,
        // para que la prueba no cambie de resultado si corre cerca de la medianoche de Caracas.
        var horario = _api.Services.GetRequiredService<IHorarioDeLaFundacion>();
        var desfase = horario.ALaHoraLocal(DateTimeOffset.UtcNow).Offset;
        var fechaLimite = new DateTimeOffset(horario.Hoy.AddDays(7).ToDateTime(new TimeOnly(12, 0)), desfase);
        await Publicar("OfertaEmitida", new
        {
            ofertaId = oferta, programaId = programa, postulanteId = postulante,
            fechaLimiteDeRespuesta = fechaLimite
        });
        await ProcesarBandeja();

        var trabajo = _api.Services.GetRequiredService<TrabajoEnviarRecordatoriosDelDia>();
        await trabajo.EnviarRecordatoriosDelDia();
        await trabajo.EnviarRecordatoriosDelDia(); // reanudar no duplica (FA-4)

        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            var plazo = await db.Plazos.AsNoTracking().SingleAsync(p => p.ReferenciaId == oferta);
            plazo.RecordatoriosEnviados.Should().Equal(7);
            (await db.Notificaciones.AsNoTracking().Where(n => n.Tipo == "RecordatorioRespuestaAOferta").ToListAsync())
                .Should().ContainSingle(n => n.Destinatario.CuentaId.Valor == postulante);
            (await db.Bitacora.AsNoTracking().Where(b => b.Evento.Contains(nameof(RecordatorioEnviado))).ToListAsync())
                .Should().Contain(b => b.Datos.Contains(plazo.Id.Valor.ToString()));
        }

        // Solo con los campos de los plazos: aunque el aviso de la HU-62 no pueda leerlo, el plazo igual se cumple.
        await Publicar("OfertaAceptada", new { ofertaId = oferta });
        await ProcesarBandeja();

        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            (await db.Plazos.AsNoTracking().SingleAsync(p => p.ReferenciaId == oferta)).Estado.Should().Be(EstadoDePlazo.Cumplido);
        }
    }

    [Fact]
    public async Task LaDireccionYElCoordinadorDelProgramaCambianLaAntelacionYOtroCoordinadorNo()
    {
        var ruta = $"api/comunicaciones/programas/{ApiDePrueba.ProgramaConCoordinador}/politica-de-comunicacion";

        var direccion = _api.ClienteDe("Direccion");
        var respuesta = await direccion.PutAsJsonAsync($"{ruta}/antelaciones", new { dias = new[] { 2, 10 } });
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var politica = await respuesta.Content.ReadFromJsonAsync<PoliticaDeComunicacionDto>(ApiJson.Opciones);
        politica!.Antelaciones.Should().Equal(10, 2);
        politica.VigenteDesde.Should().NotBeNull();

        (await _api.ClienteDe("Coordinador", sujeto: ApiDePrueba.CoordinadorDelPrograma)
                .PutAsJsonAsync($"{ruta}/antelaciones", new { dias = new[] { 5 } }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await _api.ClienteDe("Coordinador").PutAsJsonAsync($"{ruta}/antelaciones", new { dias = new[] { 5 } }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await direccion.PutAsJsonAsync($"{ruta}/antelaciones", new { dias = new[] { 3, 3 } }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _api.ClienteDe("Postulante").GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var vigente = await direccion.GetFromJsonAsync<PoliticaDeComunicacionDto>(ruta, ApiJson.Opciones);
        vigente!.Antelaciones.Should().Equal(5);
        vigente.AntelacionesDeHoy.Should().Equal(7, 2);
    }

    private async Task Publicar(string tipo, object contenido) =>
        (await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", new
        {
            eventoId = Guid.NewGuid(), tipo, origen = "Ascenso.Pruebas", ocurridoEn = DateTimeOffset.UtcNow,
            correlacion = "prueba", contenido
        })).StatusCode.Should().Be(HttpStatusCode.OK);

    private Task ProcesarBandeja() => _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes();
}
