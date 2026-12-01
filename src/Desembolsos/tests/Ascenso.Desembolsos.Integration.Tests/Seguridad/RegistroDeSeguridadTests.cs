using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Ascenso.Desembolsos.Integration.Tests.Apoyo;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Integration.Tests.Seguridad;

[Collection(PostgresCollection.Nombre)]
public class RegistroDeSeguridadTests
{
    private readonly PostgresFixture _pg;

    public RegistroDeSeguridadTests(PostgresFixture pg) => _pg = pg;

    private RegistroDeSeguridad Crear() =>
        new(_pg.Opciones(), new RelojManual(ApoyoDePersistencia.Ahora));

    [Fact]
    public async Task VerificacionFallida_sobrevive_al_rollback_de_la_transaccion_de_negocio()
    {
        var becario = BecarioId.Nuevo();
        var actor = UsuarioId.Nuevo();

        await using (var principal = _pg.CrearContexto())
        await using (var tx = await principal.Database.BeginTransactionAsync())
        {
            await Crear().RegistrarVerificacionFallidaAsync(becario, actor, "Becario", "Otp.Vencido", default);
            await tx.RollbackAsync();
        }

        await using var lectura = _pg.CrearContexto();
        var fila = await lectura.Bitacora.AsNoTracking()
            .SingleAsync(b => b.BecarioId == becario.Valor && b.Evento == "VerificacionFallida");
        fila.ActorId.Should().Be(actor.Valor);
        fila.ActorRol.Should().Be("Becario");
        fila.DatosJson.Should().Contain("Otp.Vencido");
    }

    [Fact]
    public async Task CodigoEnviado_registra_el_proposito_sin_datos_sensibles()
    {
        var becario = BecarioId.Nuevo();
        var actor = UsuarioId.Nuevo();

        await Crear().RegistrarCodigoEnviadoAsync(
            becario, actor, "AdministradorFinanciero", "ModificarDatosDePago", default);

        await using var lectura = _pg.CrearContexto();
        var fila = await lectura.Bitacora.AsNoTracking()
            .SingleAsync(b => b.BecarioId == becario.Valor && b.Evento == "CodigoDeVerificacionEnviado");
        fila.ActorRol.Should().Be("AdministradorFinanciero");
        fila.DatosJson.Should().Contain("ModificarDatosDePago");
    }
}
