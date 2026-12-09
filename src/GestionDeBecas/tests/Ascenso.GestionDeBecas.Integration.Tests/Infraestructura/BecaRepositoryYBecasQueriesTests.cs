using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;

[Collection(ColeccionPostgres.Nombre)]
public class BecaRepositoryYBecasQueriesTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset Instante = new(2026, 12, 7, 16, 0, 0, TimeSpan.Zero);

    private static Beca NuevaBeca(bool exigeCompromiso = true, OfertaId? ofertaId = null)
    {
        var decision = ContextoDeDecision.Crear(Guid.NewGuid(), "Integracion", Instante, "Oferta aceptada").Valor;
        return Beca.Otorgar(
            new DatosDeOtorgamiento(
                BecaId.Nuevo(),
                ofertaId ?? OfertaId.Nuevo(),
                BecarioId.Nuevo(),
                PersonaId.Nuevo(),
                ProgramaId.Nuevo(),
                UniversidadId.Nuevo(),
                PeriodoAcademico.Crear("2026-1").Valor,
                Guid.NewGuid(),
                Dinero.Crear(1650.75m, "USD").Valor,
                8,
                exigeCompromiso),
            decision).Valor;
    }

    [Fact]
    public async Task BecaRepository_persiste_rehidrata_y_consulta_con_estado_como_texto()
    {
        await using var baseDatos = await postgres.CrearBaseMigradaAsync();
        var original = NuevaBeca(exigeCompromiso: true);

        await using (var scope = baseDatos.CrearScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IBecaRepository>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>();
            await uow.IniciarTransaccionAsync();
            await repo.GuardarAsync(original);
            await uow.ConfirmarAsync();
        }

        // Verificar que en PostgreSQL el estado se almacena como texto ("Otorgada")
        await using (var conn = new NpgsqlConnection(baseDatos.CadenaDeConexion))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT estado FROM becas WHERE id = @id;";
            cmd.Parameters.AddWithValue("id", original.Id.Valor);
            var estadoSql = (string)(await cmd.ExecuteScalarAsync())!;
            estadoSql.Should().Be("Otorgada");
        }

        await using (var scope = baseDatos.CrearScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IBecaRepository>();
            var queries = scope.ServiceProvider.GetRequiredService<IBecasQueries>();

            var porId = await repo.ObtenerPorIdAsync(original.Id);
            porId.Should().NotBeNull();
            porId!.Id.Should().Be(original.Id);
            porId.OfertaId.Should().Be(original.OfertaId);
            porId.BecarioId.Should().Be(original.BecarioId);
            porId.PersonaId.Should().Be(original.PersonaId);
            porId.ProgramaId.Should().Be(original.ProgramaId);
            porId.UniversidadId.Should().Be(original.UniversidadId);
            porId.PeriodoActual.Should().Be(original.PeriodoActual);
            porId.PeriodoAcademicoId.Should().Be(original.PeriodoAcademicoId);
            porId.MontoAprobadoDelPeriodo.Should().Be(original.MontoAprobadoDelPeriodo);
            porId.DuracionEnPeriodos.Should().Be(8);
            porId.CompromisoExigido.Should().BeTrue();
            porId.CompromisoAprobado.Should().BeFalse();
            porId.Estado.Should().Be(EstadoBeca.Otorgada);
            porId.VersionDeEstado.Should().Be(1);
            porId.EventosPendientes.Should().BeEmpty();

            var porOferta = await repo.ObtenerPorOfertaIdAsync(original.OfertaId);
            porOferta.Should().NotBeNull();
            porOferta!.Id.Should().Be(original.Id);

            var estadoPagos = await queries.ObtenerEstadoParaPagosAsync(original.Id);
            estadoPagos.Should().NotBeNull();
            estadoPagos!.BecarioId.Should().Be(original.BecarioId.Valor);
            estadoPagos.Estado.Should().Be("Otorgada");

            var detalle = await queries.ObtenerDetalleAsync(original.Id);
            detalle.Should().NotBeNull();
            detalle!.BecarioId.Should().Be(original.BecarioId.Valor);
            detalle.ProgramaId.Should().Be(original.ProgramaId.Valor);
            detalle.UniversidadId.Should().Be(original.UniversidadId.Valor);
            detalle.Estado.Should().Be("Otorgada");
            detalle.Periodo.Should().Be("2026-1");
            detalle.MontoAprobadoDelPeriodo.Should().Be(1650.75m);
            detalle.CompromisoExigido.Should().BeTrue();
            detalle.CompromisoAprobado.Should().BeFalse();
            detalle.VersionDeEstado.Should().Be(1);

            (await queries.ObtenerEstadoParaPagosAsync(BecaId.Nuevo())).Should().BeNull();
            (await queries.ObtenerDetalleAsync(BecaId.Nuevo())).Should().BeNull();
        }
    }

    [Fact]
    public async Task ObtenerPorIdConBloqueoAsync_adquiere_FOR_UPDATE_y_actualiza_estado()
    {
        await using var baseDatos = await postgres.CrearBaseMigradaAsync();
        var beca = NuevaBeca(exigeCompromiso: true);

        await using (var scope = baseDatos.CrearScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IBecaRepository>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>();
            await uow.IniciarTransaccionAsync();
            await repo.GuardarAsync(beca);
            await uow.ConfirmarAsync();
        }

        await using (var scope1 = baseDatos.CrearScope())
        {
            var repo1 = scope1.ServiceProvider.GetRequiredService<IBecaRepository>();
            var uow1 = scope1.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>();
            await uow1.IniciarTransaccionAsync();

            var bloqueada = await repo1.ObtenerPorIdConBloqueoAsync(beca.Id);
            bloqueada.Should().NotBeNull();

            // Otra conexión con FOR UPDATE NOWAIT no puede tomar la fila bloqueada mientras uow1 está abierta
            await using (var otraConn = new NpgsqlConnection(baseDatos.CadenaDeConexion))
            {
                await otraConn.OpenAsync();
                var intentarBloquear = async () =>
                {
                    await using var cmd = otraConn.CreateCommand();
                    cmd.CommandText = "SELECT id FROM becas WHERE id = @id FOR UPDATE NOWAIT;";
                    cmd.Parameters.AddWithValue("id", beca.Id.Valor);
                    await cmd.ExecuteScalarAsync();
                };

                var ex = await intentarBloquear.Should().ThrowAsync<PostgresException>();
                ex.Which.SqlState.Should().Be("55P03"); // lock_not_available
            }

            var decision = ContextoDeDecision.Crear(Guid.NewGuid(), "Coordinador", Instante.AddHours(1), "Compromiso aprobado").Valor;
            bloqueada!.Activar(decision).EsExito.Should().BeTrue();
            await repo1.GuardarAsync(bloqueada);
            await uow1.ConfirmarAsync();
        }

        await using (var scopeLectura = baseDatos.CrearScope())
        {
            var queries = scopeLectura.ServiceProvider.GetRequiredService<IBecasQueries>();
            var detalle = await queries.ObtenerDetalleAsync(beca.Id);
            detalle!.Estado.Should().Be("Activa");
            detalle.CompromisoAprobado.Should().BeTrue();
            detalle.VersionDeEstado.Should().Be(2);
        }
    }

    [Fact]
    public async Task Indice_unico_en_oferta_id_rechaza_dos_becas_para_la_misma_oferta()
    {
        await using var baseDatos = await postgres.CrearBaseMigradaAsync();
        var ofertaCompartida = OfertaId.Nuevo();
        var primera = NuevaBeca(ofertaId: ofertaCompartida);
        var duplicada = NuevaBeca(ofertaId: ofertaCompartida);

        await using (var scope1 = baseDatos.CrearScope())
        {
            var repo = scope1.ServiceProvider.GetRequiredService<IBecaRepository>();
            var uow = scope1.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>();
            await uow.IniciarTransaccionAsync();
            await repo.GuardarAsync(primera);
            await uow.ConfirmarAsync();
        }

        await using var scope2 = baseDatos.CrearScope();
        var repo2 = scope2.ServiceProvider.GetRequiredService<IBecaRepository>();
        var uow2 = scope2.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>();
        await uow2.IniciarTransaccionAsync();
        await repo2.GuardarAsync(duplicada);

        var confirmarDuplicada = () => uow2.ConfirmarAsync();
        var ex = await confirmarDuplicada.Should().ThrowAsync<DbUpdateException>();
        ex.Which.InnerException.Should().BeOfType<PostgresException>()
            .Which.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
    }
}
