using Ascenso.Desembolsos.Domain.Revisiones;

namespace Ascenso.Desembolsos.Domain.Tests;

public sealed class RevisionDeSuspensionTests
{
    private static readonly DateOnly Vence = new(2027, 1, 15);
    private static readonly DateTimeOffset Inicio = new(2026, 12, 26, 10, 0, 0, TimeSpan.FromHours(-4));

    private static RevisionDeSuspension Registrar(DateOnly? fecha) =>
        RevisionDeSuspension.Registrar(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "PausaSolicitada", "Pausa académica", fecha, Inicio, 3).Valor;

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(3, true)]
    public void PrimerAvisoPuedeGenerarseDesdeLaFechaDeRevision(int atraso, bool seAvisa)
    {
        var revision = Registrar(Vence);
        var decision = revision.RegistrarAvisoSiCorresponde(Vence.AddDays(atraso), new(), Inicio).Valor;

        Assert.Equal(seAvisa, decision == DecisionDeAviso.Avisar);
        Assert.Equal(seAvisa ? 1 : 0, revision.AvisosEnviados);
        if (seAvisa)
        {
            var aviso = Assert.IsType<RevisionDeSuspensionVencida>(Assert.Single(revision.EventosPendientes));
            Assert.Equal(20 + atraso, aviso.DiasSuspendida);
            Assert.Equal("PausaSolicitada", aviso.Tipo);
            Assert.False(aviso.InformarADireccion);
        }
    }

    [Fact]
    public void UnaSuspensionIndefinidaNoAvisa()
    {
        var revision = Registrar(null);

        Assert.Equal(DecisionDeAviso.NoAvisar, revision.RegistrarAvisoSiCorresponde(Vence, new(), Inicio).Valor);
        Assert.Empty(revision.EventosPendientes);
    }

    [Fact]
    public void PosponerReiniciaElContadorYPreservaLaUnicidadDiaria()
    {
        var revision = Registrar(Vence);
        revision.RegistrarAvisoSiCorresponde(Vence, new(), Inicio);
        Assert.True(revision.PosponerRevision(Vence, 4).EsExito);
        Assert.Equal(0, revision.AvisosEnviados);
        Assert.Null(revision.UltimoAvisoEn);
        Assert.Equal(DecisionDeAviso.NoAvisar, revision.RegistrarAvisoSiCorresponde(Vence, new(), Inicio).Valor);
        Assert.Equal(DecisionDeAviso.Avisar, revision.RegistrarAvisoSiCorresponde(Vence.AddDays(1), new(), Inicio).Valor);
        Assert.Equal(1, revision.AvisosEnviados);
    }

    [Fact]
    public void PuedeFecharUnaIndefinidaEIgnoraUnaPosposicionObsoleta()
    {
        var revision = Registrar(null);
        Assert.True(revision.PosponerRevision(Vence.AddDays(2), 5).EsExito);
        Assert.True(revision.PosponerRevision(Vence, 4).EsExito);
        Assert.Equal(DecisionDeAviso.NoAvisar, revision.RegistrarAvisoSiCorresponde(Vence, new(), Inicio).Valor);
        Assert.Equal(DecisionDeAviso.Avisar, revision.RegistrarAvisoSiCorresponde(Vence.AddDays(2), new(), Inicio).Valor);
    }

    [Fact]
    public void ResolverEsIdempotenteYUnaResueltaNoSePosponeNiAvisa()
    {
        var revision = Registrar(Vence);
        Assert.True(revision.Resolver(4).EsExito);
        Assert.True(revision.Resolver(4).EsExito);
        Assert.Equal("RevisionDeSuspension.YaResuelta", revision.PosponerRevision(Vence.AddDays(1), 5).Error.Codigo);
        Assert.Equal(DecisionDeAviso.NoAvisar, revision.RegistrarAvisoSiCorresponde(Vence, new(), Inicio).Valor);
        Assert.Empty(revision.EventosPendientes);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(3)]
    public void RepiteAlCumplirElIntervaloYEscalaDesdeElTercero(int intervalo)
    {
        var revision = Registrar(Vence);
        var politica = new PoliticaDeAvisos(intervalo);

        for (var numero = 1; numero <= 4; numero++)
        {
            var hoy = Vence.AddDays((numero - 1) * intervalo);
            Assert.Equal(DecisionDeAviso.Avisar, revision.RegistrarAvisoSiCorresponde(hoy, politica, Inicio).Valor);
            Assert.Equal(DecisionDeAviso.NoAvisar, revision.RegistrarAvisoSiCorresponde(hoy, politica, Inicio).Valor);
            Assert.Equal(DecisionDeAviso.NoAvisar, revision.RegistrarAvisoSiCorresponde(hoy.AddDays(intervalo - 1), politica, Inicio).Valor);
        }

        var avisos = revision.EventosPendientes.Cast<RevisionDeSuspensionVencida>().ToArray();
        Assert.Equal(new[] { 1, 2, 3, 4 }, avisos.Select(aviso => aviso.NumeroDeAviso));
        Assert.Equal(new[] { false, false, true, true }, avisos.Select(aviso => aviso.InformarADireccion));
    }
}
