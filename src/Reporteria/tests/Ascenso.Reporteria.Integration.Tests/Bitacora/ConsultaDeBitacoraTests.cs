using System.Net;
using System.Net.Http.Json;
using System.Text;
using Ascenso.Reporteria.Application.Bitacora;
using Ascenso.Reporteria.Domain.Bitacora;
using Ascenso.Reporteria.Infrastructure.Autorizacion;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Ascenso.Reporteria.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Reporteria.Integration.Tests.Bitacora;

/// <summary>HU-71: búsqueda, alcance por rol y exportación sobre PostgreSQL real (alcance simulado del Área 7).</summary>
public sealed class ConsultaDeBitacoraTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public ConsultaDeBitacoraTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task CA_71_1_ElHistorialDeUnaEntidadSaleEnOrdenCronologicoConActorYCambios()
    {
        var beca = $"beca-{Guid.NewGuid():N}";
        var coordinador = Guid.NewGuid();
        var hoy = DateTimeOffset.UtcNow;
        // Llegan desordenados: la consulta los ordena por cuándo ocurrieron.
        await Publicar(beca, "BecaRevocada", hoy, coordinador, estados: ("Suspendida", "Revocada"), justificacion: "Información falsa");
        await Publicar(beca, "BecaSuspendida", hoy.AddHours(-2), coordinador, estados: ("Activa", "Suspendida"));

        var pagina = await Buscar("Direccion", Guid.NewGuid(), $"entidadId={beca}");

        pagina.Total.Should().Be(2);
        pagina.Registros.Select(r => r.Accion).Should().Equal("BecaSuspendida", "BecaRevocada");
        var revocacion = pagina.Registros[1];
        (revocacion.ActorUsuarioId, revocacion.ActorRol, revocacion.EstadoAnterior, revocacion.EstadoNuevo, revocacion.Justificacion)
            .Should().Be((coordinador, "Coordinador", "Suspendida", "Revocada", "Información falsa"));
        pagina.Aviso.Should().BeNull();
    }

    [Fact]
    public async Task CA_71_2_PorPersonaYRangoDeFechasSoloEntraLoQueOcurrioEnEseRango()
    {
        var persona = Guid.NewGuid();
        await Publicar($"exp-{Guid.NewGuid():N}", "ExpedienteObservado", new DateTimeOffset(2026, 11, 10, 15, 0, 0, TimeSpan.Zero), persona: persona);
        await Publicar($"exp-{Guid.NewGuid():N}", "ExpedienteAprobado", new DateTimeOffset(2026, 11, 20, 15, 0, 0, TimeSpan.Zero), persona: persona);
        // 30/11 a las 23:30 en Venezuela (03:30 UTC del 1/12): todavía es el último día del rango.
        await Publicar($"exp-{Guid.NewGuid():N}", "ExpedienteCerrado", new DateTimeOffset(2026, 12, 1, 3, 30, 0, TimeSpan.Zero), persona: persona);

        var pagina = await Buscar("Direccion", Guid.NewGuid(), $"personaId={persona}&desde=2026-11-15&hasta=2026-11-30");

        pagina.Registros.Select(r => r.Accion).Should().Equal("ExpedienteAprobado", "ExpedienteCerrado");
    }

    [Fact]
    public async Task CA_71_4_UnCoordinadorSoloVeLosProgramasQueCoordina()
    {
        var suyo = Guid.NewGuid();
        var ajeno = Guid.NewGuid();
        var coordinador = Guid.NewGuid();
        _api.Services.GetRequiredService<AutorizacionSimulada>().Asignar(coordinador, suyo);
        var accion = $"Prueba{Guid.NewGuid():N}";
        await Publicar("p-1", accion, DateTimeOffset.UtcNow, programa: suyo);
        await Publicar("p-2", accion, DateTimeOffset.UtcNow, programa: ajeno);

        var pagina = await Buscar("Coordinador", coordinador, $"accion={accion}");
        var pidiendoElAjeno = await Buscar("Coordinador", coordinador, $"accion={accion}&programaId={ajeno}");

        pagina.Registros.Should().ContainSingle().Which.ProgramaId.Should().Be(suyo);
        pidiendoElAjeno.Total.Should().Be(0);
        var registroAjeno = (await Buscar("Direccion", Guid.NewGuid(), $"accion={accion}&programaId={ajeno}")).Registros.Single();
        (await _api.ClienteDe("Coordinador", coordinador).GetAsync($"api/reporteria/bitacora/{registroAjeno.Id}"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("Becario")]
    [InlineData("AdministradorFinanciero")]
    public async Task CA_71_5_YFA_3_SinPermisoDeConsultaSeDeniegaElAcceso(string rol)
    {
        var respuesta = await _api.ClienteDe(rol, Guid.NewGuid()).GetAsync("api/reporteria/bitacora");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task FA_1_SinCoincidenciasDevuelveElAvisoYConservaLosFiltros()
    {
        var pagina = await Buscar("Direccion", Guid.NewGuid(), "entidadId=no-existe&accion=Nada");

        pagina.Total.Should().Be(0);
        pagina.Aviso.Should().Be("No hay registros que coincidan con los filtros.");
        (pagina.Filtros.EntidadId, pagina.Filtros.Accion).Should().Be(("no-existe", "Nada"));
    }

    [Fact]
    public async Task Buscar_RangoInvertido_SeRechaza() =>
        (await _api.ClienteDe("Direccion", Guid.NewGuid()).GetAsync("api/reporteria/bitacora?desde=2026-12-02&hasta=2026-12-01"))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [Fact]
    public async Task Exportar_Csv_EntregaElResultadoYQuedaEnLaBitacora()
    {
        var beca = $"beca-{Guid.NewGuid():N}";
        var direccion = Guid.NewGuid();
        await Publicar(beca, "BecaRevocada", DateTimeOffset.UtcNow, justificacion: "=HIPERVINCULO(\"x\")");

        var respuesta = await _api.ClienteDe("Direccion", direccion).GetAsync($"api/reporteria/bitacora/exportar?formato=csv&entidadId={beca}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be("text/csv");
        var csv = Encoding.UTF8.GetString(await respuesta.Content.ReadAsByteArrayAsync());
        var lineas = csv.TrimStart('﻿').Split("\r\n", StringSplitOptions.RemoveEmptyEntries)
            .SelectMany(l => l.Split('\n', StringSplitOptions.RemoveEmptyEntries)).ToList();
        lineas.Should().HaveCount(2);
        lineas[0].Should().StartWith("Fecha y hora;Actor;Rol;Acción");
        lineas[1].Should().Contain(beca).And.Contain("'=HIPERVINCULO"); // sin inyección de fórmulas
        var exportacion = await RegistroDe(direccion);
        exportacion.Accion.Should().Be(CatalogoDeAcciones.BitacoraExportada);
        exportacion.Datos.Should().Contain("\"formato\":\"csv\"").And.Contain(beca);
    }

    [Fact]
    public async Task Exportar_Pdf_EntregaUnPdf()
    {
        var respuesta = await _api.ClienteDe("Direccion", Guid.NewGuid()).GetAsync("api/reporteria/bitacora/exportar?formato=pdf");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        Encoding.Latin1.GetString(await respuesta.Content.ReadAsByteArrayAsync()).Should().StartWith("%PDF-1.4").And.EndWith("%%EOF\n");
    }

    [Fact]
    public async Task Exportar_FormatoDesconocido_SeRechaza() =>
        (await _api.ClienteDe("Direccion", Guid.NewGuid()).GetAsync("api/reporteria/bitacora/exportar?formato=xlsx"))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

    private async Task<PaginaDeBitacoraDto> Buscar(string rol, Guid usuario, string consulta)
    {
        var respuesta = await _api.ClienteDe(rol, usuario).GetAsync($"api/reporteria/bitacora?{consulta}");
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<PaginaDeBitacoraDto>())!;
    }

    private async Task Publicar(string entidad, string accion, DateTimeOffset ocurridoEn, Guid? actor = null,
        (string, string)? estados = null, string? justificacion = null, Guid? persona = null, Guid? programa = null)
    {
        var registroId = Guid.NewGuid();
        var respuesta = await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", BitacoraDeAuditoriaTests.Sobre(registroId, new
        {
            registroId,
            accion,
            ocurridoEn,
            actor = new { tipo = "Usuario", usuarioId = actor ?? Guid.NewGuid(), rol = "Coordinador" },
            entidad = new { tipo = "Beca", id = entidad },
            programaId = programa,
            personaAfectadaId = persona,
            estadoAnterior = estados?.Item1,
            estadoNuevo = estados?.Item2,
            justificacion
        }));
        respuesta.IsSuccessStatusCode.Should().BeTrue();
        while (await _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes() > 0) { }
    }

    private async Task<RegistroDeBitacora> RegistroDe(Guid actor)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>().RegistrosDeBitacora
            .AsNoTracking().SingleAsync(r => r.ActorUsuarioId == actor);
    }
}
