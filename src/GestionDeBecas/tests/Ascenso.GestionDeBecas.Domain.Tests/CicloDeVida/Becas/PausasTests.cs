using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using static Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas.BecaDePrueba;
namespace Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas;

public class PausasTests
{
    [Theory]
    [InlineData(EstadoSolicitudDePausa.Aprobada, EstadoBeca.Activa)]
    [InlineData(EstadoSolicitudDePausa.Rechazada, EstadoBeca.Activa)]
    [InlineData(EstadoSolicitudDePausa.Pendiente, EstadoBeca.Concluida)]
    [InlineData(EstadoSolicitudDePausa.Pendiente, EstadoBeca.Revocada)]
    public void No_retira_decididas_ni_modifica_finales(EstadoSolicitudDePausa estado, EstadoBeca estadoBeca)
    {
        var datos = Datos();
        var p = new SolicitudDePausa(Guid.NewGuid(), datos.BecaId.Valor, datos.PeriodoAcademicoId, "Licencia",
            Hoy, Hoy.AddDays(1), "becas/archivo.pdf", 30, Coordinador, false, datos.PersonaId.Valor, Ahora, estado);
        var b = Beca.Reconstituir(datos, estadoBeca, 4, 1, true, pausas: [p]);
        var decision = Ascenso.GestionDeBecas.Domain.Comun.ContextoDeDecision.Crear(datos.PersonaId.Valor,"Becario",Ahora,"Retiro").Valor;
        Assert.True(b.RetirarSolicitudDePausa(p.Id, decision).EsFallo);
        Assert.Empty(b.EventosPendientes);
    }

    static readonly DateOnly Hoy = new(2028,2,1);

    [Theory]
    [InlineData(0,28,29,true)]
    [InlineData(0,28,28,false)]
    [InlineData(-1,1,10,false)]
    [InlineData(0,0,10,false)]
    [InlineData(2,1,10,false)]
    public void PausaDeBeca_AlCalcularDuracion_CuentaDiasInclusivos(int inicio, int fin, int max, bool acepta) =>
        Assert.Equal(acepta, PoliticaDeDuracionDePausa.Validar(Hoy, Hoy.AddDays(inicio), Hoy.AddDays(fin), max, []).EsExito);

    [Theory]
    [InlineData(10,19,30,true)]
    [InlineData(10,19,29,false)]
    [InlineData(11,19,19,true)]
    [InlineData(9,19,60,false)]
    [InlineData(10,20,60,false)]
    public void Encadena_en_ambos_sentidos_sin_solapar(int desde, int hasta, int max, bool acepta)
    {
        (DateOnly, DateOnly)[] aprobadas = [(Hoy, Hoy.AddDays(4)), (Hoy.AddDays(5), Hoy.AddDays(9)), (Hoy.AddDays(20), Hoy.AddDays(29))];
        Assert.Equal(acepta, PoliticaDeDuracionDePausa.Validar(Hoy, Hoy.AddDays(desde), Hoy.AddDays(hasta), max, aprobadas).EsExito);
    }

    [Theory]
    [InlineData(EstadoBeca.Activa,true)]
    [InlineData(EstadoBeca.Renovada,true)]
    [InlineData(EstadoBeca.Suspendida,false)]
    [InlineData(EstadoBeca.Concluida,false)]
    [InlineData(EstadoBeca.Revocada,false)]
    [InlineData(EstadoBeca.Otorgada,false)]
    public void Una_pendiente_sin_cambio_financiero(EstadoBeca estado, bool acepta)
    {
        var b = Beca.Reconstituir(Datos(), estado, 4, 1, true, versionFinanciera: 3);
        var id = Guid.NewGuid();
        var decision = Ascenso.GestionDeBecas.Domain.Comun.ContextoDeDecision.Crear(b.PersonaId.Valor,"Becario",Ahora,"Solicitud").Valor;
        bool Pedir() => b.SolicitarPausa(id, "Licencia", Hoy, Hoy.AddDays(2), "pdf", 3, Hoy, Coordinador, true, decision).EsExito;
        Assert.Equal(acepta, Pedir());
        Assert.False(Pedir());
        Assert.Equal(acepta, b.RetirarSolicitudDePausa(id, decision).EsExito);
        Assert.True(b.RetirarSolicitudDePausa(id, decision).EsFallo);
        Assert.Equal(estado, b.Estado);
        Assert.Equal(4, b.VersionDeEstado);
        Assert.Equal(3, b.VersionFinanciera);
    }
}
