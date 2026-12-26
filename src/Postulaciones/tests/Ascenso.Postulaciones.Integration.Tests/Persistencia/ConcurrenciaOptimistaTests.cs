using Ascenso.Postulaciones.Api.Http;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulantes;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Integration.Tests.Persistencia;

/// <summary>
/// Concurrencia optimista con <c>xmin</c> (D-A1-04): si el perfil cambió entre la lectura y el guardado,
/// la unidad de trabajo lo traduce a un conflicto que la API responde como <c>409</c> (decisión 5).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class ConcurrenciaOptimistaTests
{
    private readonly BaseDeDatosFixture _bd;

    public ConcurrenciaOptimistaTests(BaseDeDatosFixture bd) => _bd = bd;

    [Fact]
    public async Task SiOtraSolicitudModificoElPerfil_ElGuardadoSeTraduceEn409()
    {
        await using var servicios = _bd.CrearServicios();
        var cuenta = $"sub-concurrencia-{Guid.NewGuid():N}";

        Guid postulanteId;
        await using (var alta = servicios.ComoPostulante(cuenta))
        {
            var postulante = DatosDePrueba.NuevoPerfil(cuenta);
            await alta.ServiceProvider.GetRequiredService<IRepositorioDePostulantes>().AgregarAsync(postulante);
            await alta.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>().GuardarCambiosAsync();
            postulanteId = postulante.Id.Valor;
        }

        await using var sesion1 = servicios.CreateAsyncScope();
        await using var sesion2 = servicios.CreateAsyncScope();
        var db1 = sesion1.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var db2 = sesion2.ServiceProvider.GetRequiredService<PostulacionesDbContext>();

        var fila1 = await db1.Postulantes.SingleAsync(p => p.Id == postulanteId);
        var fila2 = await db2.Postulantes.SingleAsync(p => p.Id == postulanteId);

        // La segunda sesión gana la carrera y cambia el xmin de la fila.
        fila2.Telefono = "04140000000";
        await db2.SaveChangesAsync();

        fila1.Direccion = "Calle 2";

        var accion = async () => await new UnidadDeTrabajo(db1).GuardarCambiosAsync();

        var excepcion = await accion.Should().ThrowAsync<ExcepcionDeReglaDeNegocioEnPersistencia>();
        excepcion.Which.Error.Tipo.Should().Be(TipoDeError.Conflicto);
        excepcion.Which.Error.Codigo.Should().Be("Perfil.Concurrencia");

        var respuesta = ResultadoHttp.MapearError(excepcion.Which.Error);
        (respuesta as ObjectResult)!.StatusCode.Should().Be(409);
    }

    /// <summary>
    /// Reproduce el flujo real de <c>ActualizarPerfilCommandHandler</c>: la versión se fija al leer el
    /// agregado y debe seguir siendo la original cuando el repositorio prepara el UPDATE. Si el
    /// repositorio releyera la fila al actualizar, el cambio concurrente se pisaría en silencio.
    /// </summary>
    [Fact]
    public async Task SiElPerfilCambiaEntreLaLecturaYElGuardadoDelCasoDeUso_SeDetectaElConflicto()
    {
        await using var servicios = _bd.CrearServicios();
        var cuenta = $"sub-concurrencia-caso-de-uso-{Guid.NewGuid():N}";

        await using (var alta = servicios.ComoPostulante(cuenta))
        {
            var postulante = DatosDePrueba.NuevoPerfil(cuenta);
            await alta.ServiceProvider.GetRequiredService<IRepositorioDePostulantes>().AgregarAsync(postulante);
            await alta.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>().GuardarCambiosAsync();
        }

        var cuentaId = CuentaId.Crear(cuenta).Valor;

        // Sesión A: el caso de uso lee el perfil y con ello fija la versión (xmin) esperada.
        await using var lectura = servicios.ComoPostulante(cuenta);
        var repoA = lectura.ServiceProvider.GetRequiredService<IRepositorioDePostulantes>();
        var agregadoA = await repoA.ObtenerPorCuentaAsync(cuentaId);
        agregadoA.Should().NotBeNull();

        // Sesión B: otra solicitud guarda antes y cambia el xmin de la fila.
        await using (var escritura = servicios.ComoPostulante(cuenta))
        {
            var repoB = escritura.ServiceProvider.GetRequiredService<IRepositorioDePostulantes>();
            var agregadoB = await repoB.ObtenerPorCuentaAsync(cuentaId);
            agregadoB!.Actualizar(ConTelefono(agregadoB, "04140000000"), DatosDePrueba.Ahora.AddMinutes(1));
            await repoB.ActualizarAsync(agregadoB);
            await escritura.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>().GuardarCambiosAsync();
        }

        // Sesión A: aplica su cambio sobre la versión que leyó antes de que B guardara.
        agregadoA!.Actualizar(ConTelefono(agregadoA, "04241111111"), DatosDePrueba.Ahora.AddMinutes(2));
        await repoA.ActualizarAsync(agregadoA);

        var accion = async () => await lectura.ServiceProvider
            .GetRequiredService<IUnidadDeTrabajo>()
            .GuardarCambiosAsync();

        var excepcion = await accion.Should().ThrowAsync<ExcepcionDeReglaDeNegocioEnPersistencia>();
        excepcion.Which.Error.Tipo.Should().Be(TipoDeError.Conflicto);
        excepcion.Which.Error.Codigo.Should().Be("Perfil.Concurrencia");

        var respuesta = ResultadoHttp.MapearError(excepcion.Which.Error);
        (respuesta as ObjectResult)!.StatusCode.Should().Be(409);
    }

    private static DatosPerfilPostulante ConTelefono(Postulante postulante, string telefono) =>
        new(
            postulante.Identificacion,
            DatosDeContacto.Crear(postulante.Contacto.Correo, telefono, postulante.Contacto.Direccion).Valor,
            postulante.Academicos,
            postulante.Socioeconomicos);
}
