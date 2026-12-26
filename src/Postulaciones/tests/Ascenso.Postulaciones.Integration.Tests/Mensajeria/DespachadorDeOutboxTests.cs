using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Postulantes;
using Ascenso.Postulaciones.Infrastructure.Mensajeria;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.Integration.Tests.Mensajeria;

/// <summary>
/// El outbox transaccional (D-A1-05): el evento nace con la misma transacción que el perfil y el trabajo
/// de Hangfire lo publica y lo marca como procesado; si la publicación falla, queda pendiente para reintentar.
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class DespachadorDeOutboxTests
{
    private readonly BaseDeDatosFixture _bd;
    private readonly IPublicadorDeIntegracion _publicador = Substitute.For<IPublicadorDeIntegracion>();

    public DespachadorDeOutboxTests(BaseDeDatosFixture bd) => _bd = bd;

    private ServiceProvider Servicios() => _bd.CrearServicios(s =>
    {
        s.RemoveAll<IPublicadorDeIntegracion>();
        s.AddSingleton(_publicador);
    });

    private async Task<Guid> RegistrarPerfilAsync(ServiceProvider servicios, string cuenta)
    {
        await using var alcance = servicios.ComoPostulante(cuenta);
        var postulante = DatosDePrueba.NuevoPerfil(cuenta);
        await alcance.ServiceProvider.GetRequiredService<IRepositorioDePostulantes>()
            .AgregarAsync(postulante);
        await alcance.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>()
            .GuardarCambiosAsync();

        return postulante.Id.Valor;
    }

    [Fact]
    public async Task ElRegistroDejaUnMensajePendienteYElDespachoLoPublicaYLoMarca()
    {
        await using var servicios = Servicios();
        var cuenta = $"sub-outbox-{Guid.NewGuid():N}";
        var postulanteId = await RegistrarPerfilAsync(servicios, cuenta);

        Guid eventoId;
        await using (var consulta = servicios.CreateAsyncScope())
        {
            var mensaje = await consulta.ServiceProvider.GetRequiredService<PostulacionesDbContext>()
                .Outbox.AsNoTracking().SingleAsync(o => o.PersonaId == postulanteId);

            eventoId = mensaje.EventoId;
            mensaje.Nombre.Should().Be(nameof(PerfilDePostulanteRegistrado));
            mensaje.ProcesadoEn.Should().BeNull();
        }

        var procesados = await servicios.GetRequiredService<DespachadorDeOutbox>()
            .ProcesarPendientesAsync(lote: 1_000);

        procesados.Should().BeGreaterThan(0);
        await _publicador.Received().Publicar(
            Arg.Is<OutboxRegistro>(m => m.EventoId == eventoId),
            Arg.Any<CancellationToken>());

        await using var verificacion = servicios.CreateAsyncScope();
        var mensajeProcesado = await verificacion.ServiceProvider.GetRequiredService<PostulacionesDbContext>()
            .Outbox.AsNoTracking().SingleAsync(o => o.EventoId == eventoId);
        mensajeProcesado.ProcesadoEn.Should().NotBeNull();
    }

    [Fact]
    public async Task SiLaPublicacionFalla_ElMensajeQuedaPendiente()
    {
        _publicador.Publicar(default!, default)
            .ThrowsAsyncForAnyArgs(new HttpRequestException("El destino no responde"));

        await using var servicios = Servicios();
        var cuenta = $"sub-outbox-falla-{Guid.NewGuid():N}";
        var postulanteId = await RegistrarPerfilAsync(servicios, cuenta);

        await servicios.GetRequiredService<DespachadorDeOutbox>().ProcesarPendientesAsync(lote: 1_000);

        await using var verificacion = servicios.CreateAsyncScope();
        var mensaje = await verificacion.ServiceProvider.GetRequiredService<PostulacionesDbContext>()
            .Outbox.AsNoTracking().SingleAsync(o => o.PersonaId == postulanteId);
        mensaje.ProcesadoEn.Should().BeNull();
    }

    [Fact]
    public void ElTrabajoDeHangfireEstaRegistradoConSuIdentificador()
    {
        TrabajoDespacharOutbox.Id.Should().Be("postulaciones-despachar-outbox");
    }
}
