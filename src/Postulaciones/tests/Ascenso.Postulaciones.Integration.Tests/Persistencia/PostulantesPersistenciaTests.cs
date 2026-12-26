using System.Globalization;
using System.Text;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Integration.Tests.Persistencia;

/// <summary>
/// Persistencia real sobre PostgreSQL (D-A1-04 y D-A1-05): migración aplicada, cifrado en reposo de los
/// datos socioeconómicos y unicidad de la identificación ante registros simultáneos (CA-01.4).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class PostulantesPersistenciaTests
{
    private readonly BaseDeDatosFixture _bd;

    public PostulantesPersistenciaTests(BaseDeDatosFixture bd) => _bd = bd;

    [Fact]
    public async Task LaMigracionInicialEstaAplicadaConSusIndicesYElTriggerDeBitacora()
    {
        await using var servicios = _bd.CrearServicios();
        await using var alcance = servicios.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();

        (await db.Database.GetPendingMigrationsAsync()).Should().BeEmpty();
        (await db.Database.GetAppliedMigrationsAsync()).Should().ContainSingle(m => m.EndsWith("_Inicial"));

        var indices = await db.Database
            .SqlQuery<string>($"SELECT indexname AS \"Value\" FROM pg_indexes WHERE schemaname = 'postulaciones'")
            .ToListAsync();
        indices.Should().Contain(new[] { "ux_postulantes_cuenta_id", "ux_postulantes_identificacion" });

        var triggers = await db.Database
            .SqlQuery<string>($"SELECT tgname AS \"Value\" FROM pg_trigger WHERE NOT tgisinternal")
            .ToListAsync();
        triggers.Should().Contain(new[] { "bitacora_sin_modificaciones", "bitacora_sin_truncate" });
    }

    [Fact]
    public async Task LosDatosSocioeconomicosSeGuardanCifradosSinTextoPlanoNiBase64Simple()
    {
        await using var servicios = _bd.CrearServicios();
        var cuenta = $"sub-cifrado-{Guid.NewGuid():N}";
        var postulante = DatosDePrueba.NuevoPerfil(cuenta);

        await using (var alcance = servicios.ComoPostulante(cuenta))
        {
            await alcance.ServiceProvider.GetRequiredService<IRepositorioDePostulantes>().AgregarAsync(postulante);
            await alcance.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>().GuardarCambiosAsync();
        }

        await using var consulta = servicios.CreateAsyncScope();
        var reg = await consulta.ServiceProvider.GetRequiredService<PostulacionesDbContext>()
            .Postulantes.AsNoTracking().SingleAsync(p => p.Id == postulante.Id.Valor);

        reg.IngresoFamiliarCifrado.Should().StartWith("v1.");
        reg.IntegrantesCifrado.Should().StartWith("v1.");

        var ingresoPlano = postulante.Socioeconomicos.IngresoFamiliar.ToString(CultureInfo.InvariantCulture);
        var integrantesPlano = postulante.Socioeconomicos.Integrantes.ToString(CultureInfo.InvariantCulture);
        var base64Ingreso = Convert.ToBase64String(Encoding.UTF8.GetBytes(ingresoPlano));
        var base64Integrantes = Convert.ToBase64String(Encoding.UTF8.GetBytes(integrantesPlano));

        reg.IngresoFamiliarCifrado.Should().NotBe(ingresoPlano).And.NotBe(base64Ingreso);
        reg.IntegrantesCifrado.Should().NotBe(integrantesPlano).And.NotBe(base64Integrantes);

        var cifrador = new CifradorAesGcm(Convert.FromBase64String(BaseDeDatosFixture.ClaveDeCifradoDePrueba));
        cifrador.Descifrar(reg.IngresoFamiliarCifrado).Should().Be(ingresoPlano);
        cifrador.Descifrar(reg.IntegrantesCifrado).Should().Be(integrantesPlano);

        (await consulta.ServiceProvider.GetRequiredService<PostulacionesDbContext>()
                .Postulantes.AsNoTracking()
                .CountAsync(p => p.IngresoFamiliarCifrado == ingresoPlano || p.IntegrantesCifrado == integrantesPlano))
            .Should().Be(0, "en la base solo puede quedar el valor cifrado");
    }

    [Fact]
    public async Task DosRegistrosSimultaneosConLaMismaIdentificacionDejanSoloUno_CA014()
    {
        await using var servicios = _bd.CrearServicios();
        var numero = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0).ToString(CultureInfo.InvariantCulture);
        var cuenta1 = $"sub-concurrente-1-{Guid.NewGuid():N}";
        var cuenta2 = $"sub-concurrente-2-{Guid.NewGuid():N}";
        var postulante1 = DatosDePrueba.NuevoPerfil(cuenta1, numero);
        var postulante2 = DatosDePrueba.NuevoPerfil(cuenta2, numero);

        await using var alcance1 = servicios.ComoPostulante(cuenta1);
        await using var alcance2 = servicios.ComoPostulante(cuenta2);

        await alcance1.ServiceProvider.GetRequiredService<IRepositorioDePostulantes>().AgregarAsync(postulante1);
        await alcance2.ServiceProvider.GetRequiredService<IRepositorioDePostulantes>().AgregarAsync(postulante2);

        async Task<Exception?> Guardar(AsyncServiceScope alcance)
        {
            try
            {
                await alcance.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>().GuardarCambiosAsync();
                return null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        }

        var resultados = await Task.WhenAll(Guardar(alcance1), Guardar(alcance2));

        resultados.Count(r => r is null).Should().Be(1, "solo una de las dos solicitudes puede quedar registrada");
        var fallo = resultados.Single(r => r is not null).Should().BeOfType<ExcepcionDeReglaDeNegocioEnPersistencia>().Subject;
        fallo.Error.Should().Be(Domain.Postulantes.PostulanteErrors.IdentificacionDuplicada);

        await using var verificacion = servicios.CreateAsyncScope();
        var db = verificacion.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        (await db.Postulantes.AsNoTracking()
                .CountAsync(p => p.TipoIdentificacion == "V" && p.NumeroIdentificacion == numero))
            .Should().Be(1);
    }
}
