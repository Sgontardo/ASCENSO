using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Postulantes;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Ascenso.Postulaciones.Integration.Tests.Persistencia;

/// <summary>La bitácora es de solo inserción (RN-03): cualquier UPDATE, DELETE o TRUNCATE se rechaza.</summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class BitacoraInmutableTests
{
    private readonly BaseDeDatosFixture _bd;

    public BitacoraInmutableTests(BaseDeDatosFixture bd) => _bd = bd;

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
    public async Task Registrar_OperacionAuditada_BitacoraConActorYHoraDelServidor_RN03()
    {
        await using var servicios = _bd.CrearServicios();
        var cuenta = $"sub-bitacora-registro-{Guid.NewGuid():N}";
        var postulanteId = await RegistrarPerfilAsync(servicios, cuenta);

        await using var alcance = servicios.CreateAsyncScope();
        var entrada = await alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>()
            .Bitacora.AsNoTracking()
            .SingleAsync(b => b.EntidadId == postulanteId &&
                              b.Evento == nameof(PerfilDePostulanteRegistrado));

        entrada.Actor.Should().Be(cuenta);
        entrada.Entidad.Should().Be(nameof(Postulante));
        entrada.OcurridoEn.Should().Be(DatosDePrueba.Ahora);
    }

    [Fact]
    public async Task ActualizarBitacora_EntradaExistente_RechazaMutacion()
    {
        await using var servicios = _bd.CrearServicios();
        var postulanteId = await RegistrarPerfilAsync(servicios, $"sub-bitacora-update-{Guid.NewGuid():N}");

        await using var alcance = servicios.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();

        var accion = async () => await db.Database.ExecuteSqlRawAsync(
            "UPDATE postulaciones.bitacora SET evento = 'Alterado' WHERE entidad_id = {0}", postulanteId);

        var excepcion = await accion.Should().ThrowAsync<PostgresException>();
        excepcion.Which.SqlState.Should().Be(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Fact]
    public async Task EliminarBitacora_EntradaExistente_RechazaMutacion()
    {
        await using var servicios = _bd.CrearServicios();
        var postulanteId = await RegistrarPerfilAsync(servicios, $"sub-bitacora-delete-{Guid.NewGuid():N}");

        await using var alcance = servicios.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();

        var accion = async () => await db.Database.ExecuteSqlRawAsync(
            "DELETE FROM postulaciones.bitacora WHERE entidad_id = {0}", postulanteId);

        var excepcion = await accion.Should().ThrowAsync<PostgresException>();
        excepcion.Which.SqlState.Should().Be(PostgresErrorCodes.InsufficientPrivilege);
    }
}
