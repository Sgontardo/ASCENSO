using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Conclusion;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

public sealed record AvanceDeConclusion(Guid BecaId, Guid PeriodoId, string Proceso, DateOnly Dia);

internal sealed class AvanceDeConclusionRepository(GestionDeBecasDbContext db) : IAvanceDeConclusion
{
    public Task<DateOnly?> Primero(Beca beca, string proceso, CancellationToken ct) =>
        db.Set<AvanceDeConclusion>().Where(x => x.BecaId == beca.Id.Valor &&
            x.PeriodoId == beca.PeriodoAcademicoId && x.Proceso == proceso)
            .MinAsync(x => (DateOnly?)x.Dia, ct);

    public void Registrar(Beca beca, string proceso, DateOnly dia, DateTimeOffset instante,
        Guid? coordinador = null, bool? excepcion = null, DateOnly? vence = null)
    {
        db.Add(new AvanceDeConclusion(beca.Id.Valor, beca.PeriodoAcademicoId, proceso, dia));
        if (proceso == "Conclusion") return;
        db.OutboxMensajes.Add(new OutboxMensajeFila
        {
            Id = Guid.NewGuid(), Tipo = "AvisoDeConclusion", Origen = TraductorDeEventosDeOutbox.OrigenDelServicio,
            OcurridoEn = instante.ToUniversalTime(), CreadoEn = instante.ToUniversalTime(),
            Correlacion = beca.Id.Valor.ToString(),
            Contenido = JsonSerializer.Serialize(new
            {
                aviso = proceso, becaId = beca.Id.Valor, programaId = beca.ProgramaId.Valor,
                periodoAcademicoId = beca.PeriodoAcademicoId, coordinadorId = coordinador,
                rol = proceso == "Gracia" ? "AdministradorFinanciero" : "Coordinador",
                excepcionAConclusionAutomatica = excepcion, dia, vence, instante
            })
        });
    }
}
