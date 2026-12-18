using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;

namespace Ascenso.GestionDeBecas.Infrastructure.Mensajeria;

internal sealed class NotificadorDeAlertasDeReporte(GestionDeBecasDbContext db) : INotificador
{
    public Guid Encolar(string tipo, string correlacion, DateTimeOffset ahora, object contenido)
    {
        var id = Guid.NewGuid();
        db.Add(new OutboxMensajeFila { Id = id, Tipo = tipo, Origen = TraductorDeEventosDeOutbox.OrigenDelServicio,
            OcurridoEn = ahora, CreadoEn = ahora, Correlacion = correlacion,
            Contenido = JsonSerializer.Serialize(contenido, new JsonSerializerOptions(JsonSerializerDefaults.Web)) });
        return id;
    }
}
