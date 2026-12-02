using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Application.Documentos;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Integration.Tests.Api;

[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class VerificacionApiTests(BaseDeDatosFixture bd)
{
    private readonly Guid _coordinador = Guid.NewGuid();
    private readonly Guid _programa = Guid.NewGuid();
    private readonly Reloj _reloj = new();

    [Fact]
    public async Task RevisaLaVersionVigenteYPublicaUnaSolaDecisionConPlazoPropio()
    {
        using var api = new ApiDePrueba(bd);
        using var host = api.WithWebHostBuilder(Configurar);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var (ciclo, postulacion) = await SembrarAsync(db);
        using var cliente = host.CreateClient();
        Token(cliente, _coordinador, "Coordinador", segundoFactor: true);

        var bandeja = await cliente.GetFromJsonAsync<FilaDeVerificacion[]>($"/ciclos/{ciclo}/verificacion");
        Assert.Equal(2, Assert.Single(bandeja!).Cargados);
        var detalleRuta = $"/postulaciones/{postulacion.Id}/verificacion";
        var detalle = (await cliente.GetFromJsonAsync<DetalleDeVerificacion>(detalleRuta))!;
        Assert.Equal("Admitido", detalle.CondicionAcademica);
        Assert.Equal(postulacion.FechaLimitePropia, detalle.FechaLimite);
        Assert.False(detalle.DocumentacionVerificada);

        var documentos = $"/postulaciones/{postulacion.Id}/documentos";
        Assert.Equal(HttpStatusCode.Conflict, (await cliente.PostAsJsonAsync(
            $"{documentos}/ConstanciaAcademica/versiones/1/aprobacion", new { acreditaCondicion = true })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await cliente.PostAsync(
            $"{documentos}/ConstanciaAcademica/versiones/2/aprobacion", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await cliente.PostAsJsonAsync(
            $"{documentos}/Referencia/versiones/1/rechazo", new { motivo = "  " })).StatusCode);
        var decisiones = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
            cliente.PostAsJsonAsync($"{documentos}/ConstanciaAcademica/versiones/2/aprobacion", new { acreditaCondicion = true })));
        Assert.Single(decisiones, d => d.StatusCode == HttpStatusCode.OK);
        Assert.Single(decisiones, d => d.StatusCode == HttpStatusCode.UnprocessableEntity);

        var rechazo = await cliente.PostAsJsonAsync($"{documentos}/Referencia/versiones/1/rechazo",
            new { motivo = "  Falta el sello  " });
        Assert.Equal(HttpStatusCode.OK, rechazo.StatusCode);
        detalle = (await rechazo.Content.ReadFromJsonAsync<DetalleDeVerificacion>())!;
        Assert.True(detalle.DocumentacionVerificada);
        Assert.Contains(detalle.Documentos.Single(d => d.Obligatorio).Versiones, v => !v.Vigente && v.MotivoRechazo == "No acredita la admisión.");
        Assert.Equal(EstadoPostulacion.EnVerificacion,
            await db.Postulaciones.Where(p => p.Id == postulacion.Id).Select(p => p.Estado).SingleAsync());
        Assert.Equal(1, await db.Outbox.CountAsync(o => o.ProgramaId == _programa && o.Nombre == "DocumentoAprobado"));
        var mensaje = await db.Outbox.SingleAsync(o => o.ProgramaId == _programa && o.Nombre == "DocumentoRechazado");
        using var datos = JsonDocument.Parse(mensaje.DatosJson);
        Assert.Equal("Falta el sello", datos.RootElement.GetProperty("motivo").GetString());
        Assert.Equal(detalle.FechaLimite, datos.RootElement.GetProperty("fechaLimiteSubsanacion").GetDateTimeOffset());
        _reloj.AhoraUtc = detalle.FechaLimite;
        var vencida = await cliente.PostAsync($"{documentos}/Referencia/versiones/1/aprobacion", null);
        Assert.Contains("Verificacion.PlazoVencido", await vencida.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task RechazaUnaDecisionMientrasSeConfirmaElReemplazoBajoElMismoBloqueo()
    {
        using var api = new ApiDePrueba(bd);
        using var host = api.WithWebHostBuilder(Configurar);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var (_, postulacion) = await SembrarAsync(db);
        using var cliente = host.CreateClient();
        Token(cliente, _coordinador, "Coordinador", segundoFactor: true);
        var documento = postulacion.Documentos.Single(d => d.Obligatorio);

        // Representa el reemplazo de HU-09 con el bloqueo compartido por las operaciones documentales.
        await using var transaccion = await db.Database.BeginTransactionAsync();
        Assert.True(await PostulacionesPersistencia.BloquearFilaAsync(db, postulacion.Id, null, default));
        var decision = cliente.PostAsJsonAsync($"/postulaciones/{postulacion.Id}/documentos/{documento.Id}/versiones/2/aprobacion",
            new { acreditaCondicion = true });
        await db.VersionesDeDocumento.Where(v => v.DocumentoId == documento.Id && v.Vigente)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.Vigente, false));
        db.VersionesDeDocumento.Add(new VersionDeDocumentoRegistro
        {
            Id = Guid.NewGuid(), DocumentoId = documento.Id, Numero = 3, Vigente = true, CargadaEn = _reloj.AhoraUtc
        });
        await db.SaveChangesAsync();
        await transaccion.CommitAsync();

        using var respuesta = await decision;
        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Contains("versionVigente", await respuesta.Content.ReadAsStringAsync());
        Assert.False(await db.Outbox.AnyAsync(o => o.ProgramaId == _programa && o.Nombre == "DocumentoAprobado"));
    }

    [Fact]
    public async Task ElConflictoFiltraLaBandejaYBloqueaElAccesoDirecto()
    {
        using var api = new ApiDePrueba(bd);
        using var host = api.WithWebHostBuilder(Configurar);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var (ciclo, postulacion) = await SembrarAsync(db);
        using var cliente = host.CreateClient();
        var ruta = $"/ciclos/{ciclo}/verificacion";
        Token(cliente, _coordinador, "MiembroDelComite", segundoFactor: true);
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(ruta)).StatusCode);
        Token(cliente, _coordinador, "Coordinador de programa");
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(ruta)).StatusCode);
        Token(cliente, Guid.NewGuid(), "Coordinador", segundoFactor: true);
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(ruta)).StatusCode);

        var evento = new { eventoId = Guid.NewGuid(), nombre = "ConflictoDeInteresDeclarado", version = 1,
            ocurridoEn = _reloj.AhoraUtc, datos = new { evaluadorId = _coordinador, postulanteId = postulacion.PostulanteId } };
        const string eventos = "/integracion/eventos/conflictos-de-interes";
        Token(cliente, Guid.NewGuid(), "ServicioInterno", servicio: "otro-cliente");
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.PostAsJsonAsync(eventos, evento)).StatusCode);
        Token(cliente, Guid.NewGuid(), "ServicioInterno", servicio: "evaluacion-prueba");
        Assert.Equal(HttpStatusCode.NoContent, (await cliente.PostAsJsonAsync(eventos, evento)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await cliente.PostAsJsonAsync(eventos, evento)).StatusCode);
        Assert.Equal(1, await db.ConflictosDeInteres.CountAsync(c => c.DeclaranteId == _coordinador));
        Token(cliente, _coordinador, "Coordinador", segundoFactor: true);
        Assert.Empty((await cliente.GetFromJsonAsync<FilaDeVerificacion[]>(ruta))!);
        var bloqueo = await cliente.GetAsync($"/postulaciones/{postulacion.Id}/verificacion");
        Assert.Equal(HttpStatusCode.Forbidden, bloqueo.StatusCode);
        Assert.Contains("Verificacion.ConflictoDeInteres", await bloqueo.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(
            $"/postulaciones/{postulacion.Id}/documentos/ConstanciaAcademica/versiones/2/enlace")).StatusCode);
    }

    private void Configurar(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?> { ["POSTULACIONES_CONFLICTOS_CLIENTES"] = "evaluacion-prueba" }));
        builder.ConfigureTestServices(s =>
        {
            s.AddSingleton<IReloj>(_reloj);
            s.AddSingleton<IProgramasParaCiclos>(new Programas(_programa, _coordinador));
        });
    }

    private async Task<(Guid, PostulacionRegistro)> SembrarAsync(PostulacionesDbContext db)
    {
        var ahora = _reloj.AhoraUtc;
        var ciclo = new CicloRegistro { Id = Guid.NewGuid(), ProgramaId = _programa, Estado = EstadoCiclo.Cerrado,
            PeriodoAcademico = "2038-1", Apertura = ahora.AddDays(-4), Cierre = ahora.AddDays(-3),
            LimiteSubsanacion = ahora.AddDays(-1), Documentos = "[]", Elegibilidad = "{}", Cupo = 2 };
        var perfil = new PostulanteRegistro { Id = Guid.NewGuid(), CuentaId = Guid.NewGuid().ToString(),
            TipoIdentificacion = "V", NumeroIdentificacion = Guid.NewGuid().ToString("N") };
        var postulacion = new PostulacionRegistro { Id = Guid.NewGuid(), ProgramaId = _programa, CicloId = ciclo.Id,
            PostulanteId = perfil.Id, Estado = EstadoPostulacion.EnVerificacion, RecibidaEn = ahora.AddDays(-4),
            Numero = $"T-{Guid.NewGuid():N}"[..15], FechaLimitePropia = ahora.AddDays(1),
            Documentos = [
                new() { Id = Guid.NewGuid(), Tipo = "ConstanciaAcademica", Obligatorio = true, Versiones = [
                    new() { Id = Guid.NewGuid(), Numero = 1, Estado = EstadoDocumento.Rechazado,
                        MotivoRechazo = "No acredita la admisión.", CargadaEn = ahora },
                    new() { Id = Guid.NewGuid(), Numero = 2, Vigente = true, CargadaEn = ahora }] },
                new() { Id = Guid.NewGuid(), Tipo = "Referencia", Versiones = [
                    new() { Id = Guid.NewGuid(), Numero = 1, Vigente = true, CargadaEn = ahora }] }] };
        db.AddRange(ciclo, perfil, postulacion);
        var cifrador = CifradorAesGcm.DesdeConfiguracion(bd.Configuracion(), false);
        db.CopiasDePerfil.Add(new() { PostulacionId = postulacion.Id,
            CopiaCifrada = cifrador.Cifrar("""{"condicionAcademica":"Admitido"}""") });
        await db.SaveChangesAsync();
        return (ciclo.Id, postulacion);
    }

    private static void Token(HttpClient cliente, Guid cuenta, string rol, bool segundoFactor = false, string? servicio = null) =>
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token(cuenta.ToString(), [rol],
            segundoFactor: segundoFactor, clienteAutorizado: servicio));

    private sealed class Reloj : IReloj
    {
        public DateTimeOffset AhoraUtc { get; set; } = new(2038, 4, 1, 12, 0, 0, TimeSpan.Zero);
    }

    private sealed class Programas(Guid programa, Guid coordinador) : IProgramasParaCiclos
    {
        public Task<ProgramaParaCiclo?> ObtenerAsync(Guid id, CancellationToken ct) =>
            Task.FromResult<ProgramaParaCiclo?>(id == programa
                ? new(id, coordinador, "Vigente", 4, 4, 0, 0, new([], [], "Total", "4 periodos")) : null);
    }
}
