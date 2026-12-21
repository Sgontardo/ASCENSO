using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;
using static Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas.BecaDePrueba;
namespace Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas;

public class EvaluacionDePausasTests
{
    static readonly DateOnly Hoy = DateOnly.FromDateTime(Ahora.Date);
    static Beca Crear(int inicio, EstadoBeca estado = EstadoBeca.Activa, long? version = 3, int fin = 3)
    {
        var d = Datos();
        var p = new SolicitudDePausa(Guid.NewGuid(), d.BecaId.Valor, d.PeriodoAcademicoId, "privado",
            Hoy.AddDays(inicio), Hoy.AddDays(fin), "ruta", 30, Coordinador, false, d.PersonaId.Valor, Ahora);
        return Beca.Reconstituir(d, estado, 4, 1, true, versionFinanciera: version, pausas: [p]);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void Aplica_una_vez_sin_retroactividad(int inicio)
    {
        var b = Crear(inicio, EstadoBeca.Renovada);
        var monto = b.MontoAprobadoDelPeriodo;
        var id = b.SolicitudesDePausa.Single().Id;
        Assert.True(b.AprobarPausa(id, Hoy, Decision()).EsExito);
        Assert.Equal(inicio > 0 ? EstadoBeca.Renovada : EstadoBeca.Suspendida, b.Estado);
        Assert.True(b.AplicarPausa(id, Hoy.AddDays(1), Decision()).EsExito);
        Assert.True(b.AplicarPausa(id, Hoy.AddDays(1), Decision()).EsExito);
        Assert.True(b.RechazarPausa(id, "No", Decision()).EsFallo);
        Assert.Single(b.EventosPendientes.OfType<PausaAprobada>());
        var e = Assert.Single(b.EventosPendientes.OfType<BecaSuspendida>());
        Assert.Equal(TipoDeSuspension.PausaSolicitada, e.Tipo);
        Assert.Equal("Pausa solicitada aprobada", e.Motivo);
        Assert.False(e.RevisionIndefinida);
        Assert.Equal(Hoy.AddDays(3), e.FechaDeRevision);
        Assert.Equal(3, e.VersionFinancieraAnterior);
        Assert.Equal(5, e.VersionDeEstado);
        Assert.Equal(monto, b.MontoAprobadoDelPeriodo);
        Assert.Equal(2, b.EventosPendientes.Count());
        Assert.Equal(Beca.Regreso, e.AccionEsperada);
        var evidencia = VerificacionDeMatricula.Crear(b.Id.Valor, b.PeriodoAcademicoId, b.PeriodoActual, true);
        Assert.True(b.Reactivar(evidencia.Valor, Decision("Matrícula verificada", Ahora.AddDays(4))).EsExito);
        Assert.Equal(EstadoBeca.Activa, b.Estado);
        Assert.Single(b.EventosPendientes.OfType<BecaReactivada>());
    }

    [Theory]
    [InlineData(EstadoBeca.Revocada)]
    [InlineData(EstadoBeca.Concluida)]
    [InlineData(EstadoBeca.Suspendida)]
    public void Cambio_definitivo_avisa_una_vez(EstadoBeca estado)
    {
        var b = Crear(1);
        var id = b.SolicitudesDePausa.Single().Id;
        Assert.True(b.AprobarPausa(id, Hoy, Decision()).EsExito);
        var cambiada = Beca.Reconstituir(Datos(), estado, 5, 1, true, pausas: b.SolicitudesDePausa.ToArray());
        for (int dia = 1; dia <= 2; dia++)
            Assert.True(cambiada.AplicarPausa(id, Hoy.AddDays(dia), Decision()).EsExito);
        Assert.IsType<PausaNoAplicada>(Assert.Single(cambiada.EventosPendientes));
        Assert.NotNull(cambiada.SolicitudesDePausa.Single().NoAplicableEn);
        Assert.Equal(estado, cambiada.Estado);
    }

    [Fact]
    public void Rechazo_exige_motivo_y_no_suspende()
    {
        var b = Crear(0);
        var id = b.SolicitudesDePausa.Single().Id;
        Assert.True(b.RechazarPausa(id, " ", Decision()).EsFallo);
        Assert.True(b.RechazarPausa(id, "Incompleta", Decision()).EsExito);
        Assert.Equal(EstadoBeca.Activa, b.Estado);
        Assert.IsType<PausaRechazada>(Assert.Single(b.EventosPendientes));
    }

    [Fact]
    public void Fallo_no_deja_mutaciones()
    {
        foreach (var b in new[] { Crear(-1, fin: 0), Crear(0, version: null), Crear(0, EstadoBeca.Concluida) })
        {
            var p = b.SolicitudesDePausa.Single();
            Assert.True(b.AprobarPausa(p.Id, Hoy, Decision()).EsFallo);
            Assert.Same(p, b.SolicitudesDePausa.Single());
            Assert.Empty(b.EventosPendientes);
        }
    }
}
