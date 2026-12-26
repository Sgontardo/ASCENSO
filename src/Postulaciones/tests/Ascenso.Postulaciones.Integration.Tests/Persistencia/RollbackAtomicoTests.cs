using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Integration.Tests.Persistencia;

/// <summary>
/// Atomicidad del cambio con su bitácora (RN-03): perfil, bitácora y outbox se confirman o se revierten juntos.
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class RollbackAtomicoTests
{
    private readonly BaseDeDatosFixture _bd;

    public RollbackAtomicoTests(BaseDeDatosFixture bd) => _bd = bd;

    [Fact]
    public async Task Registrar_GuardadoFallido_NoQuedaPerfilNiBitacoraNiOutbox()
    {
        await using var servicios = _bd.CrearServicios();
        var numero = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0).ToString();
        var cuentaValida = $"sub-rollback-ok-{Guid.NewGuid():N}";
        var cuentaDuplicada = $"sub-rollback-falla-{Guid.NewGuid():N}";
        var primero = DatosDePrueba.NuevoPerfil(cuentaValida, numero);
        var segundo = DatosDePrueba.NuevoPerfil(cuentaDuplicada, numero);

        await using (var alcance = servicios.ComoPostulante(cuentaValida))
        {
            var repositorio = alcance.ServiceProvider.GetRequiredService<IRepositorioDePostulantes>();
            await repositorio.AgregarAsync(primero);
            await repositorio.AgregarAsync(segundo);

            var accion = async () => await alcance.ServiceProvider
                .GetRequiredService<IUnidadDeTrabajo>().GuardarCambiosAsync();

            await accion.Should().ThrowAsync<ExcepcionDeReglaDeNegocioEnPersistencia>();
        }

        await using var verificacion = servicios.CreateAsyncScope();
        var db = verificacion.ServiceProvider.GetRequiredService<PostulacionesDbContext>();

        (await db.Postulantes.AsNoTracking()
                .AnyAsync(p => p.Id == primero.Id.Valor || p.Id == segundo.Id.Valor))
            .Should().BeFalse("la transacción completa se revierte cuando una fila viola la unicidad");

        (await db.Bitacora.AsNoTracking()
                .AnyAsync(b => b.EntidadId == primero.Id.Valor || b.EntidadId == segundo.Id.Valor))
            .Should().BeFalse("la bitácora se escribe en la misma transacción que el cambio (RN-03)");

        (await db.Outbox.AsNoTracking()
                .AnyAsync(o => o.PersonaId == primero.Id.Valor || o.PersonaId == segundo.Id.Valor))
            .Should().BeFalse();
    }
}
