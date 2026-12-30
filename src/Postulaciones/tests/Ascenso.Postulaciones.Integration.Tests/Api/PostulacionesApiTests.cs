using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Application.Documentos;
using Ascenso.Postulaciones.Application.Postulaciones;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.DobleBeneficio;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Ascenso.Postulaciones.Domain.Postulantes;
using Ascenso.Postulaciones.Infrastructure.Adaptadores;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Infrastructure.Trabajos;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Integration.Tests.Api;

[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class PostulacionesApiTests(BaseDeDatosFixture bd)
{
    private static readonly Guid Universidad = ConveniosSimuladoAdapter.UniversidadDemoId;
    private static readonly Guid Carrera = ConveniosSimuladoAdapter.CarreraDemoId;
    private readonly Guid _programa = Guid.NewGuid();
    private readonly Guid _coordinador = Guid.NewGuid();
    private readonly Reloj _reloj = new();
    private readonly Guid _beca = Guid.NewGuid();

    [Theory]
    [InlineData("")]
    [InlineData("/ConstanciaAcademica/versiones/1/enlace")]
    public async Task LeerDocumentos_CredencialesInsuficientes_DeniegaLaSolicitud(string sufijo)
    {
        using var api = new ApiDePrueba(bd);
        using var servidor = Preparar(api, acumula: true);
        using var cliente = servidor.CreateClient();
        var ruta = $"/postulaciones/{Guid.NewGuid()}/documentos{sufijo}";

        using var respuestaAnonima = await cliente.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.Unauthorized, respuestaAnonima.StatusCode);

        var cuenta = Guid.NewGuid().ToString();
        var tokens = new[]
        {
            ApiDePrueba.Token(cuenta, ["Postulante"], correoVerificado: false),
            ApiDePrueba.Token(cuenta, ["Coordinador"]),
            ApiDePrueba.Token(cuenta, ["Direccion"], segundoFactor: true),
            ApiDePrueba.Token("evaluacion", [], clienteAutorizado: "ascenso-evaluacion-prueba")
        };
        foreach (var token in tokens)
        {
            cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var respuesta = await cliente.GetAsync(ruta);
            Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        }
    }

    [Fact]
    public async Task CargarDocumento_ReemplazoTrasEnvio_ConservaCopia()
    {
        using var api = new ApiDePrueba(bd);
        using var servidor = Preparar(api, acumula: true);
        var ciclo = await PublicarAsync(servidor);
        using var titular = Cliente(servidor, Guid.NewGuid(), "Postulante");
        await RegistrarPerfilAsync(titular);
        using var ajeno = Cliente(servidor, Guid.NewGuid(), "Postulante");
        using var coordinador = Cliente(servidor, _coordinador, "Coordinador de programa");
        using var otroCoordinador = Cliente(servidor, Guid.NewGuid(), "Coordinador de programa");
        var id = await IniciarAsync(titular, ciclo.Id);
        var ruta = $"/postulaciones/{id}/documentos";
        var documento = $"{ruta}/ConstanciaAcademica";

        var excedido = await SubirAsync(titular, documento, new byte[5 * 1024 * 1024 + 1]);
        Assert.Equal(HttpStatusCode.BadRequest, excedido.StatusCode);
        Assert.Contains("Documento.TamanoNoPermitido", await excedido.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await SubirAsync(titular, documento, "texto"u8.ToArray())).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await SubirAsync(titular, $"{ruta}/otro")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SubirAsync(ajeno, documento)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await SubirAsync(titular, documento)).StatusCode);

        var lista = (await titular.GetFromJsonAsync<DocumentosDto>(ruta))!;
        Assert.Equal(1, lista.ObligatoriosCargados);
        Assert.Equal("Cargado", lista.Documentos.Single(d => d.Obligatorio).Estado);
        Assert.Equal(HttpStatusCode.OK, (await coordinador.GetAsync(ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otroCoordinador.GetAsync(ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ajeno.GetAsync(ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await titular.PostAsync($"/postulaciones/{id}/envio", null)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await SubirAsync(titular, $"{ruta}/Referencia")).StatusCode);

        await using var alcance = servidor.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var copia = await db.CopiasDePerfil.AsNoTracking().SingleAsync(p => p.PostulacionId == id);
        Assert.Equal(HttpStatusCode.Created, (await SubirAsync(titular, documento, "%PDF- nueva"u8.ToArray())).StatusCode);
        var versiones = (await titular.GetFromJsonAsync<DocumentosDto>(ruta))!.Documentos.Single(d => d.Obligatorio).Versiones;
        Assert.Equal(new[] { 2, 1 }, versiones.Select(v => v.Numero));
        Assert.Equal(2, Assert.Single(versiones, v => v.Vigente).Numero);
        Assert.Equal(copia.CopiaCifrada, (await db.CopiasDePerfil.AsNoTracking().SingleAsync(p => p.PostulacionId == id)).CopiaCifrada);
        Assert.Equal(1, await db.Outbox.CountAsync(m => m.ProgramaId == _programa && m.Nombre == "DocumentoReemplazado"));
        Assert.Equal(1, await db.Bitacora.CountAsync(m => m.EntidadId == id && m.Evento == "DocumentoCargado"));
        Assert.False(await db.ArchivosHuerfanos.AnyAsync(a => a.Ruta.StartsWith($"postulaciones/{id:D}/")));

        var rutaDeEnlace = $"{documento}/versiones/1/enlace";
        Assert.Equal(HttpStatusCode.OK, (await titular.GetAsync(rutaDeEnlace)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ajeno.GetAsync(rutaDeEnlace)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otroCoordinador.GetAsync(rutaDeEnlace)).StatusCode);
        var enlace = (await coordinador.GetFromJsonAsync<EnlaceDeDocumento>(rutaDeEnlace))!;
        Assert.Equal(_reloj.AhoraUtc.AddMinutes(5), enlace.VenceEn);
        using var anonimo = servidor.CreateClient();
        var descarga = await anonimo.GetAsync(enlace.Url);
        Assert.Equal("attachment", descarga.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("%PDF- prueba", await descarga.Content.ReadAsStringAsync());
        _reloj.AhoraUtc = enlace.VenceEn;
        Assert.Equal(HttpStatusCode.NotFound, (await anonimo.GetAsync(enlace.Url)).StatusCode);
        _reloj.AhoraUtc = ciclo.Cierre;
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await SubirAsync(titular, documento)).StatusCode);

        using var evaluacion = servidor.CreateClient();
        evaluacion.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token("cliente-interno", ["ServicioInterno"], clienteAutorizado: "ascenso-evaluacion-prueba"));
        Assert.Equal(HttpStatusCode.NotFound, (await evaluacion.GetAsync(rutaDeEnlace)).StatusCode);
        await db.Postulaciones.Where(p => p.Id == id).ExecuteUpdateAsync(s =>
            s.SetProperty(p => p.Estado, Ascenso.Postulaciones.Domain.Postulaciones.EstadoPostulacion.EnEvaluacion));
        Assert.Equal(HttpStatusCode.OK, (await evaluacion.GetAsync(rutaDeEnlace)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await evaluacion.GetAsync(ruta)).StatusCode);
        evaluacion.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token("otra-area", ["ServicioInterno"], clienteAutorizado: "otra-area"));
        Assert.Equal(HttpStatusCode.NotFound, (await evaluacion.GetAsync(rutaDeEnlace)).StatusCode);
    }

    [Fact]
    public async Task ResolverCompletitud_CierreDeCiclo_EntregaSoloEnEvaluacion()
    {
        using var api = new ApiDePrueba(bd);
        using var servidor = Preparar(api, acumula: true);
        var ciclo = await PublicarAsync(servidor);
        using var completa = Cliente(servidor, Guid.NewGuid(), "Postulante");
        using var incompleta = Cliente(servidor, Guid.NewGuid(), "Postulante");
        using var coordinador = Cliente(servidor, _coordinador, "Coordinador de programa");
        var perfilId = await RegistrarPerfilAsync(completa);
        await RegistrarPerfilAsync(incompleta);
        var completaId = await IniciarAsync(completa, ciclo.Id);
        var incompletaId = await IniciarAsync(incompleta, ciclo.Id);
        var documentoCompleto = $"/postulaciones/{completaId}/documentos/ConstanciaAcademica";
        var documentoIncompleto = $"/postulaciones/{incompletaId}/documentos/ConstanciaAcademica";
        Assert.Equal(HttpStatusCode.Created, (await SubirAsync(completa, documentoCompleto)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await SubirAsync(incompleta, documentoIncompleto)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await SubirAsync(completa, $"/postulaciones/{completaId}/documentos/Referencia")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await completa.PostAsync($"/postulaciones/{completaId}/envio", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await incompleta.PostAsync($"/postulaciones/{incompletaId}/envio", null)).StatusCode);
        await using var scope = servidor.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        await db.Postulantes.Where(p => p.Id == perfilId).ExecuteUpdateAsync(s => s.SetProperty(p => p.Direccion, "Dirección cambiada"));
        await db.Ciclos.Where(c => c.Id == ciclo.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Estado, EstadoCiclo.Cerrado));

        _reloj.AhoraUtc = ciclo.LimiteSubsanacion;
        await EjecutarCompletitudAsync();
        Assert.False(await db.Outbox.AnyAsync(o => o.ProgramaId == _programa && o.Nombre == "CompletitudDelCicloResuelta"));
        Assert.Equal(2, await db.Postulaciones.CountAsync(p => p.CicloId == ciclo.Id && p.Estado == EstadoPostulacion.Recibida));

        _reloj.AhoraUtc = ciclo.LimiteSubsanacion.AddSeconds(-1);
        await using (var trabajo = servidor.Services.CreateAsyncScope())
            await trabajo.ServiceProvider.GetRequiredService<ProcesarCierreDeCicloJob>().EjecutarAsync(ciclo.Id, default);
        Assert.Equal(HttpStatusCode.OK, (await coordinador.PostAsJsonAsync($"{documentoIncompleto}/versiones/1/rechazo",
            new { motivo = "Ilegible" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await coordinador.PostAsJsonAsync($"/postulaciones/{completaId}/documentos/Referencia/versiones/1/rechazo",
            new { motivo = "Opcional ilegible" })).StatusCode);
        await EjecutarCompletitudAsync();
        Assert.Equal(2, await db.Postulaciones.CountAsync(p => p.CicloId == ciclo.Id && p.Estado == EstadoPostulacion.EnVerificacion));

        _reloj.AhoraUtc = ciclo.LimiteSubsanacion;
        await using (var trabajo = servidor.Services.CreateAsyncScope())
            await trabajo.ServiceProvider.GetRequiredService<IPersistenciaDeCompletitud>().ResolverAsync(completaId, false, default);
        Assert.False(await db.Outbox.AnyAsync(o => o.ProgramaId == _programa && o.Nombre == "CompletitudDelCicloResuelta"));
        await EjecutarCompletitudAsync();
        await EjecutarCompletitudAsync();
        Assert.Equal(1, await db.Outbox.CountAsync(o => o.ProgramaId == _programa && o.Nombre == "PostulacionEnEvaluacion"));
        Assert.Equal(1, await db.Outbox.CountAsync(o => o.ProgramaId == _programa && o.Nombre == "PostulacionNoElegible"));
        var resumen = await db.Outbox.SingleAsync(o => o.ProgramaId == _programa && o.Nombre == "CompletitudDelCicloResuelta");
        using var datos = JsonDocument.Parse(resumen.DatosJson);
        Assert.Equal(1, datos.RootElement.GetProperty("totalEnEvaluacion").GetInt32());
        Assert.Equal(1, datos.RootElement.GetProperty("totalNoElegible").GetInt32());
        Assert.Equal("ConstanciaAcademica", datos.RootElement.GetProperty("documentosSinRevisar")[0].GetProperty("documentos")[0].GetString());
        var resultado = await incompleta.GetFromJsonAsync<PostulacionDto>($"/mis-postulaciones/{incompletaId}");
        Assert.Equal("Documentación incompleta", resultado!.MotivoNoElegible!.Motivo);
        Assert.Equal("ConstanciaAcademica", Assert.Single(resultado.MotivoNoElegible.Documentos));

        using var evaluacion = servidor.CreateClient();
        var listado = $"/ciclos/{ciclo.Id}/postulaciones?estado=EnEvaluacion";
        Assert.Equal(HttpStatusCode.Forbidden, (await coordinador.GetAsync(listado)).StatusCode);
        evaluacion.DefaultRequestHeaders.Authorization = new("Bearer",
            ApiDePrueba.Token("otro-servicio", ["ServicioInterno"], clienteAutorizado: "otro-cliente"));
        Assert.Equal(HttpStatusCode.Forbidden, (await evaluacion.GetAsync(listado)).StatusCode);
        evaluacion.DefaultRequestHeaders.Authorization = new("Bearer",
            ApiDePrueba.Token("evaluacion", ["ServicioInterno"], clienteAutorizado: "ascenso-evaluacion-prueba"));
        Assert.Equal(HttpStatusCode.BadRequest, (await evaluacion.GetAsync($"/ciclos/{ciclo.Id}/postulaciones")).StatusCode);
        Assert.Equal(completaId, Assert.Single((await evaluacion.GetFromJsonAsync<PostulacionParaEvaluacion[]>(listado))!).Id);
        Assert.Equal(HttpStatusCode.NotFound, (await evaluacion.GetAsync($"/postulaciones/{incompletaId}/expediente")).StatusCode);
        var expediente = (await evaluacion.GetFromJsonAsync<ExpedienteParaEvaluacion>($"/postulaciones/{completaId}/expediente"))!;
        Assert.Contains(expediente.Datos, d => d.Nombre == "Dirección" && d.Valor == "Dirección de prueba");
        Assert.All(expediente.Documentos, d => Assert.True(Uri.TryCreate(d.Enlace, UriKind.Absolute, out _)));
        Assert.Equal(HttpStatusCode.OK, (await evaluacion.GetAsync(expediente.Documentos[0].Enlace)).StatusCode);

        var propio = _reloj.AhoraUtc.AddDays(1);
        await db.Postulaciones.Where(p => p.Id == incompletaId).ExecuteUpdateAsync(s => s
            .SetProperty(p => p.Estado, EstadoPostulacion.EnVerificacion).SetProperty(p => p.FechaLimitePropia, propio));
        await EjecutarCompletitudAsync();
        Assert.Equal(1, await db.Outbox.CountAsync(o => o.ProgramaId == _programa && o.Nombre == "PostulacionNoElegible"));
        _reloj.AhoraUtc = propio;
        await EjecutarCompletitudAsync();
        Assert.Equal(2, await db.Outbox.CountAsync(o => o.ProgramaId == _programa && o.Nombre == "PostulacionNoElegible"));
        Assert.Equal(1, await db.Outbox.CountAsync(o => o.ProgramaId == _programa && o.Nombre == "CompletitudDelCicloResuelta"));

        async Task EjecutarCompletitudAsync()
        {
            await using var trabajo = servidor.Services.CreateAsyncScope();
            await trabajo.ServiceProvider.GetRequiredService<ResolverCompletitudVencidaJob>().EjecutarAsync(default);
        }
    }

    [Fact]
    public async Task Subsanar_OpcionalDosVeces_ConservaMotivos()
    {
        using var api = new ApiDePrueba(bd);
        var almacen = new AlmacenControlado(_reloj);
        using var servidor = Preparar(api, acumula: true, almacen);
        var ciclo = await PublicarAsync(servidor);
        using var titular = Cliente(servidor, Guid.NewGuid(), "Postulante");
        using var ajeno = Cliente(servidor, Guid.NewGuid(), "Postulante");
        using var coordinador = Cliente(servidor, _coordinador, "Coordinador de programa");
        await RegistrarPerfilAsync(titular);
        var id = await IniciarAsync(titular, ciclo.Id);
        var lista = $"/postulaciones/{id}/documentos";
        var constancia = $"{lista}/ConstanciaAcademica";
        var referencia = $"{lista}/Referencia";
        Assert.Equal(HttpStatusCode.Created, (await SubirAsync(titular, constancia)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await SubirAsync(titular, referencia)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await titular.PostAsync($"/postulaciones/{id}/envio", null)).StatusCode);
        _reloj.AhoraUtc = ciclo.Cierre;
        await using var scope = servidor.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        await db.Postulaciones.Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Estado, EstadoPostulacion.EnVerificacion));
        Assert.Equal(HttpStatusCode.OK, (await coordinador.PostAsJsonAsync($"{constancia}/versiones/1/aprobacion",
            new { acreditaCondicion = true })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await SubirAsync(titular, $"{constancia}/subsanacion")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await coordinador.PostAsJsonAsync($"{referencia}/versiones/1/rechazo",
            new { motivo = "Ilegible" })).StatusCode);
        var documentos = (await titular.GetFromJsonAsync<DocumentosDto>(lista))!;
        Assert.Equal(ciclo.LimiteSubsanacion, documentos.FechaLimiteSubsanacion);
        Assert.True(documentos.Documentos.Single(d => d.Tipo == "Referencia").PuedeSubsanar);
        Assert.Equal("Ilegible", documentos.Documentos.Single(d => d.Tipo == "Referencia").Versiones.Single().MotivoRechazo);
        var detalle = (await titular.GetFromJsonAsync<PostulacionDto>($"/mis-postulaciones/{id}"))!;
        var accion = Assert.Single(detalle.ProximasAcciones!);
        Assert.Equal("Reemplazar", accion.Tipo);
        Assert.Equal("Referencia", accion.Documento);
        Assert.Equal(ciclo.LimiteSubsanacion, accion.FechaLimite);

        var subsanacion = $"{referencia}/subsanacion";
        Assert.Equal(HttpStatusCode.NotFound, (await SubirAsync(ajeno, subsanacion)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SubirAsync(titular, subsanacion, "archivo inválido"u8.ToArray())).StatusCode);
        almacen.Fallar = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await SubirAsync(titular, subsanacion)).StatusCode);
        almacen.Fallar = false;
        Assert.Equal(HttpStatusCode.Created, (await SubirAsync(titular, subsanacion)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await coordinador.PostAsJsonAsync($"{referencia}/versiones/2/rechazo",
            new { motivo = "Sin firma" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await SubirAsync(titular, subsanacion)).StatusCode);
        var versiones = (await coordinador.GetFromJsonAsync<DetalleDeVerificacion>($"/postulaciones/{id}/verificacion"))!
            .Documentos.Single(d => d.Tipo == "Referencia").Versiones;
        Assert.Equal(new[] { 3, 2, 1 }, versiones.Select(v => v.Numero));
        Assert.Equal("Sin firma", versiones[1].MotivoRechazo);
        Assert.Equal("Ilegible", versiones[2].MotivoRechazo);
        Assert.All(await db.Outbox.Where(o => o.ProgramaId == _programa && o.Nombre == "DocumentoReemplazado").ToListAsync(), o =>
        {
            using var evento = JsonDocument.Parse(o.DatosJson);
            Assert.True(evento.RootElement.GetProperty("eraRechazado").GetBoolean());
            Assert.Equal(_coordinador, evento.RootElement.GetProperty("coordinadorId").GetGuid());
        });
        Assert.Equal(2, await db.Outbox.CountAsync(o => o.ProgramaId == _programa && o.Nombre == "DocumentoReemplazado"));

        Assert.Equal(HttpStatusCode.OK, (await coordinador.PostAsJsonAsync($"{referencia}/versiones/3/rechazo",
            new { motivo = "Incompleto" })).StatusCode);
        almacen.DespuesDeGuardar = () => _reloj.AhoraUtc = ciclo.LimiteSubsanacion;
        var vencido = await SubirAsync(titular, subsanacion);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, vencido.StatusCode);
        Assert.Contains("Subsanacion.PlazoVencido", await vencido.Content.ReadAsStringAsync());
        documentos = (await titular.GetFromJsonAsync<DocumentosDto>(lista))!;
        Assert.True(documentos.SubsanacionVencida);
        Assert.False(documentos.Documentos.Single(d => d.Tipo == "Referencia").PuedeSubsanar);
        Assert.Equal(3, documentos.Documentos.Single(d => d.Tipo == "Referencia").Versiones.Count);
        Assert.Empty((await titular.GetFromJsonAsync<PostulacionDto>($"/mis-postulaciones/{id}"))!.ProximasAcciones!);
    }

    [Fact]
    public async Task Subsanar_ObligatorioFaltante_PermiteSoloConPlazoPropio()
    {
        using var api = new ApiDePrueba(bd);
        using var servidor = Preparar(api, acumula: true);
        var ciclo = await PublicarAsync(servidor);
        using var titular = Cliente(servidor, Guid.NewGuid(), "Postulante");
        await RegistrarPerfilAsync(titular);
        var id = await IniciarAsync(titular, ciclo.Id);
        await using var scope = servidor.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var post = db.Postulaciones.Where(p => p.Id == id);
        await post.ExecuteUpdateAsync(s => s.SetProperty(p => p.Estado, EstadoPostulacion.EnVerificacion));
        _reloj.AhoraUtc = ciclo.Cierre;
        var ruta = $"/postulaciones/{id}/documentos";
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await SubirAsync(titular, $"{ruta}/ConstanciaAcademica/subsanacion")).StatusCode);
        var propio = ciclo.LimiteSubsanacion.AddDays(2);
        await post.ExecuteUpdateAsync(s => s.SetProperty(p => p.FechaLimitePropia, propio));
        _reloj.AhoraUtc = ciclo.LimiteSubsanacion;
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await SubirAsync(titular, $"{ruta}/Referencia/subsanacion")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await SubirAsync(titular, $"{ruta}/ConstanciaAcademica/subsanacion")).StatusCode);
        var aviso = await db.Outbox.SingleAsync(o => o.ProgramaId == _programa && o.Nombre == "DocumentoCargado");
        using var datos = JsonDocument.Parse(aviso.DatosJson);
        Assert.Equal(propio, datos.RootElement.GetProperty("fechaLimiteSubsanacion").GetDateTimeOffset());
        Assert.Equal(_coordinador, datos.RootElement.GetProperty("coordinadorId").GetGuid());
    }

    [Fact]
    public async Task CargarDocumento_FallaSinConfirmacion_ConservaEstadoYLimpiaHuerfanos()
    {
        using var api = new ApiDePrueba(bd);
        var almacen = new AlmacenControlado(_reloj);
        using var servidor = Preparar(api, acumula: true, almacen);
        var ciclo = await PublicarAsync(servidor);
        using var titular = Cliente(servidor, Guid.NewGuid(), "Postulante");
        await RegistrarPerfilAsync(titular);
        var id = await IniciarAsync(titular, ciclo.Id);
        var ruta = $"/postulaciones/{id}/documentos";
        almacen.Fallar = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await SubirAsync(titular, $"{ruta}/ConstanciaAcademica")).StatusCode);
        almacen.Fallar = false;
        almacen.DespuesDeGuardar = () => _reloj.AhoraUtc = ciclo.Cierre.AddSeconds(-1);

        // Un fallo de PostgreSQL después de almacenar el objeto revierte la versión, el outbox y la bitácora.
        await using var alcance = servidor.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION postulaciones.rechazar_version_prueba() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'Fallo de persistencia de prueba'; END;
            $$;
            CREATE TRIGGER rechazar_version_prueba BEFORE INSERT ON postulaciones.postulacion_versiones_documento
            FOR EACH ROW EXECUTE FUNCTION postulaciones.rechazar_version_prueba();
            """);
        try
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await SubirAsync(titular, $"{ruta}/ConstanciaAcademica")).StatusCode);
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("""
                DROP TRIGGER rechazar_version_prueba ON postulaciones.postulacion_versiones_documento;
                DROP FUNCTION postulaciones.rechazar_version_prueba();
                """);
        }
        Assert.Equal(0, (await titular.GetFromJsonAsync<DocumentosDto>(ruta))!.ObligatoriosCargados);
        Assert.False(await db.Bitacora.AnyAsync(m => m.EntidadId == id && m.Evento == "DocumentoCargado"));
        Assert.Equal(2, await db.ArchivosHuerfanos.CountAsync(a => a.Ruta.StartsWith($"postulaciones/{id:D}/")));

        var limpieza = alcance.ServiceProvider.GetRequiredService<LimpiarArchivosHuerfanosJob>();
        _reloj.AhoraUtc = ciclo.Cierre.AddHours(25);
        await limpieza.EjecutarAsync(default);
        Assert.Equal(2, almacen.Eliminados.Count(r => r.StartsWith($"postulaciones/{id:D}/")));
        Assert.False(await db.ArchivosHuerfanos.AnyAsync(a => a.Ruta.StartsWith($"postulaciones/{id:D}/")));
    }

    [Fact]
    public async Task CargarDocumento_DosCargasConcurrentes_ConservaUnaVersionVigente()
    {
        using var api = new ApiDePrueba(bd);
        var almacen = new AlmacenControlado(_reloj);
        var completadas = 0;
        var barrera = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        almacen.EsperarConfirmacion = async ct =>
        {
            if (Interlocked.Increment(ref completadas) == 2) barrera.TrySetResult();
            await barrera.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
        };
        using var servidor = Preparar(api, acumula: true, almacen);
        var ciclo = await PublicarAsync(servidor);
        using var titular = Cliente(servidor, Guid.NewGuid(), "Postulante");
        await RegistrarPerfilAsync(titular);
        var id = await IniciarAsync(titular, ciclo.Id);
        var ruta = $"/postulaciones/{id}/documentos";
        var respuestas = await Task.WhenAll(SubirAsync(titular, $"{ruta}/ConstanciaAcademica"),
            SubirAsync(titular, $"{ruta}/ConstanciaAcademica"));
        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Conflict);
        var documentos = (await titular.GetFromJsonAsync<DocumentosDto>(ruta))!;
        Assert.True(Assert.Single(documentos.Documentos.Single(d => d.Obligatorio).Versiones).Vigente);
        await using var alcance = servidor.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        Assert.Equal(1, await db.ArchivosHuerfanos.CountAsync(a => a.Ruta.StartsWith($"postulaciones/{id:D}/")));
    }

    private static async Task<Guid> IniciarAsync(HttpClient cliente, Guid ciclo)
    {
        using var inicio = await cliente.PostAsync($"/ciclos/{ciclo}/postulaciones", null);
        Assert.Equal(HttpStatusCode.Created, inicio.StatusCode);
        return (await inicio.Content.ReadFromJsonAsync<PostulacionDto>())!.Id;
    }

    private static async Task<HttpResponseMessage> SubirAsync(HttpClient cliente, string ruta, byte[]? contenido = null)
    {
        using var solicitud = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(contenido ?? "%PDF- prueba"u8.ToArray());
        archivo.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        solicitud.Add(archivo, "archivo", "constancia.pdf");
        return await cliente.PostAsync(ruta, solicitud);
    }

    [Fact]
    public async Task Numeracion_RespetaNumerosImportadosYContadorExistente()
    {
        using var api = new ApiDePrueba(bd);
        using var servidor = Preparar(api, acumula: true);
        var ciclo = await PublicarAsync(servidor);
        using var titular = Cliente(servidor, Guid.NewGuid(), "Postulante");
        await RegistrarPerfilAsync(titular);
        var id = await IniciarAsync(titular, ciclo.Id);

        await using var alcance = servidor.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var persistencia = alcance.ServiceProvider.GetRequiredService<IPostulacionesPersistencia>();
        await using var transaccion = await db.Database.BeginTransactionAsync();
        const int anio = 2097;
        // Simula una postulación recibida e importada sin contador anual.
        // La restricción de recepción exige número y fecha en la misma actualización.
        await db.Postulaciones.Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.Estado, EstadoPostulacion.Recibida)
                .SetProperty(p => p.RecibidaEn, new DateTimeOffset(anio, 1, 1, 12, 0, 0, TimeSpan.Zero))
                .SetProperty(p => p.Numero, "POS-2097-000005"));

        Assert.Equal(6, await persistencia.SiguienteNumeroAsync(anio, default));
        await db.Postulaciones.Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Numero, "POS-2097-000090"));
        Assert.Equal(91, await persistencia.SiguienteNumeroAsync(anio, default));
        Assert.Equal(92, await persistencia.SiguienteNumeroAsync(anio, default));
        await db.Postulaciones.Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Numero, "POS-2097-999999"));
        Assert.Null(await persistencia.SiguienteNumeroAsync(anio, default));
        await transaccion.RollbackAsync();
    }

    [Fact]
    public async Task Enviar_FlujoCompleto_ConfirmaUnaVezConCopiaYEventos()
    {
        using var api = new ApiDePrueba(bd);
        using var servidor = Preparar(api, acumula: true);
        var ciclo = await PublicarAsync(servidor);
        using var titular = Cliente(servidor, Guid.NewGuid(), "Postulante");
        var perfilId = await RegistrarPerfilAsync(titular);
        using var otro = Cliente(servidor, Guid.NewGuid(), "Postulante");
        await RegistrarPerfilAsync(otro);

        var consulta = await titular.GetFromJsonAsync<JsonElement>($"/convocatorias/{ciclo.Id}");
        Assert.True(consulta.GetProperty("puedePostular").GetBoolean());
        var rutaDeInicio = $"/ciclos/{ciclo.Id}/postulaciones";
        var inicios = await Task.WhenAll(titular.PostAsync(rutaDeInicio, null), titular.PostAsync(rutaDeInicio, null));
        var alta = Assert.Single(inicios, r => r.StatusCode == HttpStatusCode.Created);
        var duplicada = Assert.Single(inicios, r => r.StatusCode == HttpStatusCode.Conflict);
        var borrador = (await alta.Content.ReadFromJsonAsync<PostulacionDto>())!;
        var conflicto = await duplicada.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(borrador.Id, conflicto.GetProperty("errores").GetProperty("postulacionId")[0].GetGuid());
        Assert.Equal("No enviada", borrador.EstadoVisible);
        Assert.Equal(new AvanceDocumental(0, 1), borrador.Obligatorios);
        Assert.Equal(_beca, borrador.BecaAcumuladaId);

        var ruta = $"/mis-postulaciones/{borrador.Id}";
        var envio = $"/postulaciones/{borrador.Id}/envio";
        using var coordinador = servidor.CreateClient();
        coordinador.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token(
            _coordinador.ToString(), ["Coordinador de programa"], programas: [_programa], segundoFactor: true));
        var rutaPerfil = $"/postulantes/{perfilId}";
        var perfilEnPreparacion = await coordinador.GetFromJsonAsync<JsonElement>(rutaPerfil);
        Assert.Equal(JsonValueKind.Null, perfilEnPreparacion.GetProperty("ingresoFamiliar").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, (await otro.GetAsync(ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otro.PostAsync(envio, null)).StatusCode);

        await using var alcance = servidor.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var obligatorio = Assert.Single(borrador.Documentos, d => d.Obligatorio);
        db.VersionesDeDocumento.Add(new VersionDeDocumentoRegistro
        {
            Id = Guid.NewGuid(), DocumentoId = obligatorio.Id, Numero = 1, ReferenciaArchivo = "prueba/anterior.pdf",
            CargadaEn = _reloj.AhoraUtc, Vigente = false
        });
        await db.SaveChangesAsync();
        var incompleta = await titular.PostAsync(envio, null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, incompleta.StatusCode);
        Assert.Equal("ConstanciaAcademica", (await incompleta.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("errores").GetProperty("documentosFaltantes")[0].GetString());
        db.VersionesDeDocumento.Add(new VersionDeDocumentoRegistro
        {
            Id = Guid.NewGuid(), DocumentoId = obligatorio.Id, Numero = 2, ReferenciaArchivo = "prueba/constancia.pdf",
            CargadaEn = _reloj.AhoraUtc, Vigente = true
        });
        await db.SaveChangesAsync();
        Assert.Equal(new AvanceDocumental(1, 1), (await titular.GetFromJsonAsync<PostulacionDto>(ruta))!.Obligatorios);

        await db.Postulantes.Where(p => p.Id == perfilId).ExecuteUpdateAsync(s => s.SetProperty(p => p.CarreraId, Guid.NewGuid()));
        var inelegible = await titular.PostAsync(envio, null);
        Assert.Equal("Postulacion.NoElegible", (await inelegible.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
        await db.Postulantes.Where(p => p.Id == perfilId).ExecuteUpdateAsync(s => s.SetProperty(p => p.CarreraId, Carrera));

        _reloj.AhoraUtc = ciclo.Cierre;
        var fueraDeVentana = await titular.PostAsync(envio, null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, fueraDeVentana.StatusCode);
        Assert.Contains("El ciclo cerró el", (await fueraDeVentana.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("mensaje").GetString());
        _reloj.AhoraUtc = ciclo.Apertura;
        var envios = await Task.WhenAll(titular.PostAsync(envio, null), titular.PostAsync(envio, null));
        var aceptado = Assert.Single(envios, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(envios, r => r.StatusCode == HttpStatusCode.UnprocessableEntity);
        var recibida = (await aceptado.Content.ReadFromJsonAsync<PostulacionDto>())!;
        Assert.Equal("Recibida", recibida.Estado);
        Assert.Matches("^POS-2038-[0-9]{6}$", recibida.Numero!);
        Assert.Equal(_reloj.AhoraUtc, recibida.RecibidaEn);
        Assert.Equal(_beca, recibida.BecaAcumuladaId);
        Assert.Equal(HttpStatusCode.Conflict, (await titular.PostAsync(rutaDeInicio, null)).StatusCode);
        var perfilTrasEnvio = await coordinador.GetFromJsonAsync<JsonElement>(rutaPerfil);
        Assert.Equal(609.25m, perfilTrasEnvio.GetProperty("ingresoFamiliar").GetDecimal());

        await db.Postulantes.Where(p => p.Id == perfilId).ExecuteUpdateAsync(s => s.SetProperty(p => p.CarreraId, Guid.NewGuid()));
        var cifrada = await db.CopiasDePerfil.SingleAsync(c => c.PostulacionId == borrador.Id);
        Assert.StartsWith("v1.", cifrada.CopiaCifrada);
        var cifrador = alcance.ServiceProvider.GetRequiredService<ICifradorDeDatos>();
        using var copia = JsonDocument.Parse(cifrador.Descifrar(cifrada.CopiaCifrada));
        Assert.Equal(Carrera, copia.RootElement.GetProperty("carreraId").GetGuid());
        Assert.Equal(609.25m, copia.RootElement.GetProperty("ingresoFamiliar").GetDecimal());
        Assert.Equal(1, await db.Postulaciones.CountAsync(p => p.CicloId == ciclo.Id));
        Assert.Equal(1, await db.CambiosDePostulacion.CountAsync(p => p.PostulacionId == borrador.Id));
        Assert.Equal(1, await db.Outbox.CountAsync(m => m.ProgramaId == _programa && m.Nombre == "PostulacionIniciada"));
        var evento = await db.Outbox.SingleAsync(m => m.ProgramaId == _programa && m.Nombre == "PostulacionRecibida");
        using var datos = JsonDocument.Parse(evento.DatosJson);
        Assert.Equal(recibida.Numero, datos.RootElement.GetProperty("numero").GetString());
        Assert.Equal("Beca HU-05", datos.RootElement.GetProperty("nombrePrograma").GetString());
        Assert.True(datos.RootElement.TryGetProperty("proximoPaso", out _));
        Assert.False(datos.RootElement.TryGetProperty("ingresoFamiliar", out _));
        Assert.Equal(1, await db.Bitacora.CountAsync(m => m.EntidadId == borrador.Id && m.Evento == evento.Nombre));
    }

    [Fact]
    public async Task Iniciar_BecaMismoPeriodoOCierre_BloqueaSinPlanificador()
    {
        using var api = new ApiDePrueba(bd);
        using var servidor = Preparar(api, acumula: false);
        var ciclo = await PublicarAsync(servidor, inmediata: false);
        using var titular = Cliente(servidor, Guid.NewGuid(), "Postulante");
        var ruta = $"/ciclos/{ciclo.Id}/postulaciones";
        var sinPerfil = await titular.PostAsync(ruta, null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, sinPerfil.StatusCode);
        Assert.Equal("Postulacion.RequierePerfil",
            (await sinPerfil.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());

        var perfilId = await RegistrarPerfilAsync(titular);
        var futura = await titular.PostAsync(ruta, null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, futura.StatusCode);
        Assert.Contains("El ciclo abre el", await futura.Content.ReadAsStringAsync());

        _reloj.AhoraUtc = ciclo.Apertura;
        var bloqueada = await titular.PostAsync(ruta, null);
        Assert.Equal("DobleBeneficio.Bloqueado", (await bloqueada.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
        await using var alcance = servidor.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        Assert.Equal(1, await db.Bitacora.CountAsync(m => m.EntidadId == perfilId && m.Evento == "PostulacionBloqueadaPorDobleBeneficio"));

        _reloj.AhoraUtc = ciclo.Cierre;
        var vencida = await titular.PostAsync(ruta, null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, vencida.StatusCode);
        Assert.Contains("El ciclo cerró el", (await vencida.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("mensaje").GetString());
        Assert.False(await db.Postulaciones.AnyAsync(p => p.CicloId == ciclo.Id));
    }

    [Theory]
    [InlineData(EstadoBeca.Concluida, HttpStatusCode.Created)]
    [InlineData(EstadoBeca.Revocada, HttpStatusCode.Created)]
    [InlineData(EstadoBeca.Activa, HttpStatusCode.UnprocessableEntity)]
    public async Task Iniciar_CoberturaCompleta_BloqueaSoloBecaCompletaVigente(
        EstadoBeca estadoAnterior, HttpStatusCode estadoEsperado)
    {
        var anterior = new BecaExistente(_beca, Guid.NewGuid(), "Beca anterior", "2025-2",
            TipoCobertura.Completa, estadoAnterior, Guid.NewGuid());
        using var api = new ApiDePrueba(bd);
        using var servidor = Preparar(api, acumula: true, cobertura: TipoCobertura.Completa, becaAnterior: anterior);
        var ciclo = await PublicarAsync(servidor);
        using var titular = Cliente(servidor, Guid.NewGuid(), "Postulante");
        await RegistrarPerfilAsync(titular);

        using var respuesta = await titular.PostAsync($"/ciclos/{ciclo.Id}/postulaciones", null);

        Assert.Equal(estadoEsperado, respuesta.StatusCode);
        if (estadoEsperado == HttpStatusCode.Created)
        {
            var borrador = (await respuesta.Content.ReadFromJsonAsync<PostulacionDto>())!;
            Assert.False(borrador.ConAcumulacion);
            Assert.Null(borrador.BecaAcumuladaId);
        }
        else
        {
            var bloqueo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("DobleBeneficio.Bloqueado", bloqueo.GetProperty("codigo").GetString());
            Assert.Equal("B", bloqueo.GetProperty("errores").GetProperty("regla")[0].GetString());
        }

        await using var alcance = servidor.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        Assert.Equal(estadoEsperado == HttpStatusCode.Created ? 1 : 0,
            await db.Postulaciones.CountAsync(p => p.CicloId == ciclo.Id));
    }

    [Fact]
    public async Task ConsultarSeguimiento_CicloVencido_ListaPropiasYOcultaContinuar()
    {
        using var api = new ApiDePrueba(bd);
        using var servidor = Preparar(api, acumula: true);
        var ciclo = await PublicarAsync(servidor);
        using var titular = Cliente(servidor, Guid.NewGuid(), "Postulante");
        using var otra = Cliente(servidor, Guid.NewGuid(), "Postulante");
        Assert.Empty((await titular.GetFromJsonAsync<PostulacionResumenDto[]>("/mis-postulaciones"))!);
        await RegistrarPerfilAsync(titular);
        await RegistrarPerfilAsync(otra);
        var id = await IniciarAsync(titular, ciclo.Id);
        var otroId = await IniciarAsync(otra, ciclo.Id);
        var resumen = Assert.Single((await titular.GetFromJsonAsync<PostulacionResumenDto[]>("/mis-postulaciones"))!);
        Assert.Equal(id, resumen.Id);
        Assert.Equal("Beca HU-05", resumen.Programa);
        Assert.Equal(ciclo.Periodo, resumen.Periodo);
        Assert.Equal(ciclo.Cierre, resumen.Cierre);
        Assert.Equal(_reloj.AhoraUtc, resumen.UltimoCambio);
        Assert.True(resumen.PuedeContinuar);
        Assert.Equal("No enviada", resumen.EstadoVisible);
        using var ajena = await titular.GetAsync($"/mis-postulaciones/{otroId}");
        Assert.Equal(HttpStatusCode.NotFound, ajena.StatusCode);
        var ruta = $"/mis-postulaciones/{id}";
        var detalle = (await titular.GetFromJsonAsync<PostulacionDto>(ruta))!;
        Assert.Equal("ConstanciaAcademica", Assert.Single(Assert.Single(detalle.ProximasAcciones!).ObligatoriosFaltantes!));
        _reloj.AhoraUtc = ciclo.Cierre;
        detalle = (await titular.GetFromJsonAsync<PostulacionDto>(ruta))!;
        Assert.Empty(detalle.ProximasAcciones!);
        Assert.False(Assert.Single((await titular.GetFromJsonAsync<PostulacionResumenDto[]>("/mis-postulaciones"))!).PuedeContinuar);
        await using var scope = servidor.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        await db.Ciclos.Where(c => c.Id == ciclo.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Estado, EstadoCiclo.Cerrado));
        await scope.ServiceProvider.GetRequiredService<ProcesarCierreDeCicloJob>().EjecutarAsync(ciclo.Id, default);
        resumen = Assert.Single((await titular.GetFromJsonAsync<PostulacionResumenDto[]>("/mis-postulaciones"))!);
        Assert.Equal("No enviada", resumen.EstadoVisible);
        Assert.False(resumen.PuedeContinuar);
    }

    [Theory]
    [InlineData("OfertaEmitida", "ascenso-programas-prueba", "Otorgada")]
    [InlineData("PostulacionRechazadaPorDobleBeneficio", "ascenso-programas-prueba", "Rechazada")]
    [InlineData("PostulacionRechazada", "ascenso-evaluacion-prueba", "Rechazada")]
    public async Task ActualizarSeguimiento_EventoEnEvaluacion_AplicaSoloUnaVez(string tipo, string emisor, string destino)
    {
        using var api = new ApiDePrueba(bd);
        using var servidor = Preparar(api, acumula: true);
        var ciclo = await PublicarAsync(servidor);
        using var titular = Cliente(servidor, Guid.NewGuid(), "Postulante");
        using var sinEnviar = Cliente(servidor, Guid.NewGuid(), "Postulante");
        var perfil = await RegistrarPerfilAsync(titular);
        var otroPerfil = await RegistrarPerfilAsync(sinEnviar);
        var id = await IniciarAsync(titular, ciclo.Id);
        var borrador = await IniciarAsync(sinEnviar, ciclo.Id);
        Assert.Equal(HttpStatusCode.Created, (await SubirAsync(titular, $"/postulaciones/{id}/documentos/ConstanciaAcademica")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await titular.PostAsync($"/postulaciones/{id}/envio", null)).StatusCode);
        await using var scope = servidor.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        _reloj.AhoraUtc = ciclo.Cierre;
        await db.Ciclos.Where(c => c.Id == ciclo.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Estado, EstadoCiclo.Cerrado));
        await scope.ServiceProvider.GetRequiredService<ProcesarCierreDeCicloJob>().EjecutarAsync(ciclo.Id, default);
        var detalleRuta = $"/mis-postulaciones/{id}";
        var verificacion = (await titular.GetFromJsonAsync<PostulacionDto>(detalleRuta))!;
        Assert.Equal(new[] { "Recibida", "En verificación" }, verificacion.Etapas!.Select(e => e.EstadoVisible));
        Assert.Equal(ciclo.Cierre, verificacion.Etapas![1].Fecha);
        _reloj.AhoraUtc = ciclo.LimiteSubsanacion;
        await using (var proceso = servidor.Services.CreateAsyncScope())
            await proceso.ServiceProvider.GetRequiredService<ResolverCompletitudVencidaJob>().EjecutarAsync(default);
        Assert.Empty((await titular.GetFromJsonAsync<PostulacionDto>(detalleRuta))!.ProximasAcciones!);

        const string eventos = "/integracion/eventos/resultados-postulacion";
        using var interno = servidor.CreateClient();
        var ocurrido = _reloj.AhoraUtc.AddMinutes(30);
        var oferta = Guid.NewGuid();
        var evento = new { eventoId = Guid.NewGuid(), tipo, ocurridoEn = ocurrido, contenido = new
        {
            postulacionId = id, postulanteId = perfil, programaId = _programa, cicloId = ciclo.Id, ofertaId = oferta,
            puntajeConsolidado = 47, evaluador = "Privado", comentarios = "Privado"
        } };
        interno.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token("interno", ["ServicioInterno"],
            clienteAutorizado: emisor == "ascenso-programas-prueba" ? "ascenso-evaluacion-prueba" : "ascenso-programas-prueba"));
        Assert.Equal(HttpStatusCode.Forbidden, (await interno.PostAsJsonAsync(eventos, evento)).StatusCode);
        interno.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token("interno", ["ServicioInterno"], clienteAutorizado: emisor));
        var envios = await Task.WhenAll(interno.PostAsJsonAsync(eventos, evento), interno.PostAsJsonAsync(eventos, evento));
        Assert.All(envios, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
        var idIgnorado = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await interno.PostAsJsonAsync(eventos, evento with
        {
            eventoId = idIgnorado, contenido = evento.contenido with { postulacionId = borrador, postulanteId = otroPerfil }
        })).StatusCode);
        Assert.Equal("EstadoNoPermiteResultado", await db.EventosIgnorados.Where(e => e.EventoId == idIgnorado)
            .Select(e => e.Motivo).SingleAsync());
        var auditoria = await db.Bitacora.Where(b => b.EntidadId == id && b.OcurridoEn == ocurrido).SingleAsync();
        Assert.Equal(destino == "Otorgada" ? "PostulacionOtorgada" : tipo, auditoria.Evento);
        Assert.DoesNotContain("puntaje", auditoria.DatosJson);
        var json = await titular.GetStringAsync(detalleRuta);
        Assert.DoesNotContain("Privado", json);
        Assert.DoesNotContain("puntaje", json);
        var detalle = await titular.GetFromJsonAsync<PostulacionDto>(detalleRuta);
        Assert.Equal(destino, detalle!.EstadoVisible);
        Assert.Equal(ocurrido, detalle.UltimoCambio);
        Assert.Equal(ocurrido, Assert.Single(detalle.Etapas!, e => e.EstadoVisible == destino).Fecha);
        Assert.Equal(destino == "Otorgada" ? $"/programas/mi-oferta/{oferta}" : null, detalle.EnlaceOferta);
    }

    [Fact]
    public async Task Retirar_PostulacionPropia_PermiteOtraEnCicloAbierto()
    {
        using var api = new ApiDePrueba(bd);
        using var servidor = Preparar(api, acumula: true);
        var ciclo = await PublicarAsync(servidor);
        var cuenta = Guid.NewGuid();
        using var titular = Cliente(servidor, cuenta, "Postulante");
        using var ajeno = Cliente(servidor, Guid.NewGuid(), "Postulante");
        var perfil = await RegistrarPerfilAsync(titular);
        var id = await IniciarAsync(titular, ciclo.Id);
        var ruta = $"/mis-postulaciones/{id}/retiro";
        var desdeRecibida = new { estadoEsperado = "Recibida", motivo = "Cambié de universidad" };
        Assert.Equal(HttpStatusCode.NotFound, (await ajeno.PostAsJsonAsync(ruta, desdeRecibida)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await titular.PostAsJsonAsync(ruta,
            new { estadoEsperado = "EnPreparacion" })).StatusCode);
        await EnviarParaRetiroAsync(titular, id);
        Assert.Equal(HttpStatusCode.BadRequest, (await titular.PostAsJsonAsync(ruta, new { estadoEsperado = "1" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await titular.PostAsJsonAsync(ruta,
            desdeRecibida with { motivo = new string('x', 501) })).StatusCode);
        _reloj.AhoraUtc = _reloj.AhoraUtc.AddMinutes(5);
        var envios = await Task.WhenAll(titular.PostAsJsonAsync(ruta, desdeRecibida), titular.PostAsJsonAsync(ruta, desdeRecibida));
        var confirmado = Assert.Single(envios, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(envios, r => r.StatusCode == HttpStatusCode.Conflict);
        var retiro = (await confirmado.Content.ReadFromJsonAsync<RetiroConfirmado>())!;
        Assert.Equal("Retirada", retiro.Estado);
        Assert.Equal(_reloj.AhoraUtc, retiro.UltimoCambio);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await titular.PostAsJsonAsync(ruta, new { estadoEsperado = "Retirada" })).StatusCode);
        var nueva = await IniciarAsync(titular, ciclo.Id);
        Assert.NotEqual(id, nueva);
        var historial = (await titular.GetFromJsonAsync<PostulacionResumenDto[]>("/mis-postulaciones"))!;
        Assert.Equal("Retirada", Assert.Single(historial, p => p.Id == id).EstadoVisible);
        Assert.True(Assert.Single(historial, p => p.Id == nueva).PuedeContinuar);
        var detalle = (await titular.GetFromJsonAsync<PostulacionDto>($"/mis-postulaciones/{id}"))!;
        Assert.Equal(new[] { "Recibida", "Retirada" }, detalle.Etapas!.Select(e => e.EstadoVisible));

        await using var scope = servidor.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var auditoria = await db.Bitacora.SingleAsync(b => b.EntidadId == id && b.Evento == "PostulacionRetirada");
        Assert.Equal(cuenta.ToString(), auditoria.Actor);
        Assert.Equal(_reloj.AhoraUtc, auditoria.OcurridoEn);
        var evento = await db.Outbox.SingleAsync(o => o.EventoId == auditoria.Id);
        Assert.Equal(perfil, evento.PersonaId);
        using var json = JsonDocument.Parse(evento.DatosJson);
        Assert.Equal("Recibida", json.RootElement.GetProperty("estadoPrevio").GetString());
        Assert.Equal("Cambié de universidad", json.RootElement.GetProperty("motivo").GetString());
        Assert.False(json.RootElement.GetProperty("avisarCoordinador").GetBoolean());
        Assert.Equal(ciclo.Id, json.RootElement.GetProperty("cicloId").GetGuid());
        _reloj.AhoraUtc = ciclo.Cierre;
        await db.Ciclos.Where(c => c.Id == ciclo.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Estado, EstadoCiclo.Cerrado));
        await scope.ServiceProvider.GetRequiredService<ProcesarCierreDeCicloJob>().EjecutarAsync(ciclo.Id, default);
        var resumen = await db.Outbox.SingleAsync(o => o.ProgramaId == _programa && o.Nombre == "CicloDePostulacionCerrado");
        using var reporte = JsonDocument.Parse(resumen.DatosJson);
        Assert.Equal(1, reporte.RootElement.GetProperty("totalRetiradas").GetInt32());
    }

    [Fact]
    public async Task Retirar_CierreTrasConfirmacion_InvalidaYAvisaConNuevoRetiro()
    {
        using var api = new ApiDePrueba(bd);
        using var servidor = Preparar(api, acumula: true);
        var ciclo = await PublicarAsync(servidor);
        using var titular = Cliente(servidor, Guid.NewGuid(), "Postulante");
        await RegistrarPerfilAsync(titular);
        var id = await IniciarAsync(titular, ciclo.Id);
        await EnviarParaRetiroAsync(titular, id);
        var ruta = $"/mis-postulaciones/{id}/retiro";
        _reloj.AhoraUtc = ciclo.Cierre;
        await using var scope = servidor.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        await db.Ciclos.Where(c => c.Id == ciclo.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Estado, EstadoCiclo.Cerrado));
        await scope.ServiceProvider.GetRequiredService<ProcesarCierreDeCicloJob>().EjecutarAsync(ciclo.Id, default);
        using var desactualizada = await titular.PostAsJsonAsync(ruta, new { estadoEsperado = "Recibida" });
        Assert.Equal(HttpStatusCode.Conflict, desactualizada.StatusCode);
        var problema = await desactualizada.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("EnVerificacion", problema.GetProperty("errores").GetProperty("estadoActual")[0].GetString());
        Assert.False(await db.Outbox.AnyAsync(o => o.ProgramaId == _programa && o.Nombre == "PostulacionRetirada"));
        _reloj.AhoraUtc = ciclo.Cierre.AddMinutes(1);
        Assert.Equal(HttpStatusCode.OK, (await titular.PostAsJsonAsync(ruta, new { estadoEsperado = "EnVerificacion" })).StatusCode);
        var evento = await db.Outbox.SingleAsync(o => o.ProgramaId == _programa && o.Nombre == "PostulacionRetirada");
        using var json = JsonDocument.Parse(evento.DatosJson);
        Assert.Equal("EnVerificacion", json.RootElement.GetProperty("estadoPrevio").GetString());
        Assert.True(json.RootElement.GetProperty("avisarCoordinador").GetBoolean());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("motivo").ValueKind);
        _reloj.AhoraUtc = ciclo.LimiteSubsanacion;
        await using (var proceso = servidor.Services.CreateAsyncScope())
            await proceso.ServiceProvider.GetRequiredService<ResolverCompletitudVencidaJob>().EjecutarAsync(default);
        Assert.Equal(EstadoPostulacion.Retirada, await db.Postulaciones.Where(p => p.Id == id).Select(p => p.Estado).SingleAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RetirarYResolverCompletitud_Concurrencia_ImpideResultadosIncompatibles(bool completitudPrimero)
    {
        using var api = new ApiDePrueba(bd);
        using var servidor = Preparar(api, acumula: true);
        var ciclo = await PublicarAsync(servidor);
        using var titular = Cliente(servidor, Guid.NewGuid(), "Postulante");
        await RegistrarPerfilAsync(titular);
        var id = await IniciarAsync(titular, ciclo.Id);
        await EnviarParaRetiroAsync(titular, id);
        _reloj.AhoraUtc = ciclo.Cierre;
        await using var scope = servidor.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        await db.Ciclos.Where(c => c.Id == ciclo.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Estado, EstadoCiclo.Cerrado));
        await scope.ServiceProvider.GetRequiredService<ProcesarCierreDeCicloJob>().EjecutarAsync(ciclo.Id, default);
        _reloj.AhoraUtc = ciclo.LimiteSubsanacion;
        await using var proceso = servidor.Services.CreateAsyncScope();
        var completitud = proceso.ServiceProvider.GetRequiredService<ResolverCompletitudVencidaJob>().EjecutarAsync(default);
        if (completitudPrimero) await completitud;
        var ruta = $"/mis-postulaciones/{id}/retiro";
        var retiro = titular.PostAsJsonAsync(ruta, new { estadoEsperado = "EnVerificacion" });
        await Task.WhenAll(completitud, retiro);
        var final = await db.Postulaciones.Where(p => p.Id == id).Select(p => p.Estado).SingleAsync();
        if ((await retiro).StatusCode == HttpStatusCode.OK)
            Assert.Equal(EstadoPostulacion.Retirada, final);
        else
        {
            Assert.Equal(HttpStatusCode.Conflict, (await retiro).StatusCode);
            Assert.Equal(EstadoPostulacion.EnEvaluacion, final);
            using var bloqueada = await titular.PostAsJsonAsync(ruta, new { estadoEsperado = "EnEvaluacion" });
            Assert.Equal(HttpStatusCode.UnprocessableEntity, bloqueada.StatusCode);
            var problema = await bloqueada.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Contains("evaluación ya comenzó", problema.GetProperty("mensaje").GetString());
        }
        Assert.Single(await db.Outbox.Where(o => o.ProgramaId == _programa &&
            (o.Nombre == "PostulacionRetirada" || o.Nombre == "PostulacionEnEvaluacion")).ToListAsync());
    }

    private static async Task EnviarParaRetiroAsync(HttpClient titular, Guid id)
    {
        Assert.Equal(HttpStatusCode.Created, (await SubirAsync(titular, $"/postulaciones/{id}/documentos/ConstanciaAcademica")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await titular.PostAsync($"/postulaciones/{id}/envio", null)).StatusCode);
    }

    private WebApplicationFactory<Program> Preparar(ApiDePrueba api, bool acumula, IAlmacenDeArchivos? almacen = null,
        TipoCobertura cobertura = TipoCobertura.Parcial, BecaExistente? becaAnterior = null) =>
        api.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("POSTULACIONES_EVALUACION_CLIENT_ID", "ascenso-evaluacion-prueba");
            builder.UseSetting("POSTULACIONES_PROGRAMAS_CLIENT_ID", "ascenso-programas-prueba");
            builder.ConfigureTestServices(s =>
            {
                s.AddSingleton<IReloj>(_reloj);
                s.AddSingleton<IProgramasParaCiclos>(new ProgramaDeCiclo(_programa, _coordinador, cobertura));
                s.AddSingleton<IProgramas>(new ProgramaDobleBeneficio(acumula, cobertura));
                s.AddSingleton<IHistorialDeBecas>(new Historial(becaAnterior ?? new BecaExistente(_beca, Guid.NewGuid(),
                    "Otra beca", "2026-1", TipoCobertura.Parcial, EstadoBeca.Activa, PeriodosParaCiclosSimulado.PeriodoId)));
                if (almacen is not null) s.AddSingleton(almacen);
            });
        });

    private async Task<CicloDetalleDto> PublicarAsync(WebApplicationFactory<Program> api, bool inmediata = true)
    {
        using var coordinador = Cliente(api, _coordinador, "Coordinador de programa");
        var respuesta = await coordinador.PostAsJsonAsync($"/programas/{_programa}/ciclos", new DatosDeCiclo(
            PeriodosParaCiclosSimulado.PeriodoId, _reloj.AhoraUtc.AddHours(1), _reloj.AhoraUtc.AddDays(1),
            _reloj.AhoraUtc.AddDays(2), 3, null, null, [new("ConstanciaAcademica", true), new("Referencia", false)], inmediata));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<CicloDetalleDto>())!;
    }

    private HttpClient Cliente(WebApplicationFactory<Program> api, Guid cuenta, string rol)
    {
        var cliente = api.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token(cuenta.ToString(), [rol], programas: [_programa], segundoFactor: true));
        return cliente;
    }

    private static async Task<Guid> RegistrarPerfilAsync(HttpClient cliente)
    {
        var registro = await cliente.PostAsJsonAsync("/perfil", new
        {
            tipoIdentificacion = "V", numeroIdentificacion = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray()).ToString(),
            correo = "hu05@correo.com", telefono = "04121234567", direccion = "Dirección de prueba",
            universidadId = Universidad, carreraId = Carrera, condicionAcademica = "Matriculado", ingresoFamiliar = 609.25m, integrantes = 2
        });
        Assert.Equal(HttpStatusCode.Created, registro.StatusCode);
        return (await registro.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private sealed class Reloj : IReloj
    {
        public DateTimeOffset AhoraUtc { get; set; } = new(2038, 4, 1, 12, 0, 0, TimeSpan.Zero);
    }

    private sealed class ProgramaDeCiclo(Guid programa, Guid coordinador, TipoCobertura cobertura) : IProgramasParaCiclos
    {
        public Task<ProgramaParaCiclo?> ObtenerAsync(Guid id, CancellationToken ct) => Task.FromResult<ProgramaParaCiclo?>(
            id == programa ? new(id, coordinador, "Vigente", 6, 6, 0, 0,
                new([Universidad], [Carrera], cobertura.ToString(), "4 periodos", [new(Universidad, [Carrera])], NombrePrograma: "Beca HU-05")) : null);
    }

    private sealed class ProgramaDobleBeneficio(bool acumula, TipoCobertura cobertura) : IProgramas
    {
        public Task<ProgramaResumenDto?> ObtenerProgramaAsync(Guid programaId, CancellationToken cancellationToken = default) =>
            Task.FromResult<ProgramaResumenDto?>(new(programaId, "Beca HU-05", cobertura, acumula, "Vigente"));
    }

    private sealed class Historial(BecaExistente beca) : IHistorialDeBecas
    {
        public Task<IReadOnlyList<BecaExistente>> BecasPorIdentificacionAsync(Identificacion identificacion,
            CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<BecaExistente>>(
            [beca]);
    }

    private sealed class AlmacenControlado(IReloj reloj) : IAlmacenDeArchivos
    {
        private readonly AlmacenEnMemoria _memoria = new(reloj);
        public bool Fallar { get; set; }
        public Action? DespuesDeGuardar { get; set; }
        public Func<CancellationToken, Task>? EsperarConfirmacion { get; set; }
        public List<string> Eliminados { get; } = [];

        public async Task GuardarAsync(string ruta, ArchivoValidado archivo, Stream contenido, CancellationToken ct)
        {
            if (Fallar) throw new AlmacenDeArchivosNoDisponible();
            await _memoria.GuardarAsync(ruta, archivo, contenido, ct);
            DespuesDeGuardar?.Invoke();
            if (EsperarConfirmacion is not null) await EsperarConfirmacion(ct);
        }

        public Task<EnlaceDeDocumento> FirmarDescargaAsync(string ruta, DateTimeOffset venceEn, CancellationToken ct) =>
            _memoria.FirmarDescargaAsync(ruta, venceEn, ct);

        public Task EliminarAsync(string ruta, CancellationToken ct)
        {
            Eliminados.Add(ruta);
            return _memoria.EliminarAsync(ruta, ct);
        }
    }
}
