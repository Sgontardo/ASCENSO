using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Postulaciones;

namespace Ascenso.Postulaciones.Domain.Tests.Postulaciones;

public sealed class RetiroDePostulacionTests
{
    private static readonly DateTimeOffset Ahora = DateTimeOffset.Parse("2026-12-02T18:00:00Z");

    [Theory]
    [InlineData(EstadoPostulacion.Recibida, false)]
    [InlineData(EstadoPostulacion.EnVerificacion, true)]
    public void Retirar_EstadoPermitido_RegistraRetiroTerminal(EstadoPostulacion anterior, bool avisarCoordinador)
    {
        var post = Crear(anterior);
        var resultado = post.Retirar("  Cambié de universidad  ", "cuenta-autenticada", Ahora);
        Assert.Equal(EstadoPostulacion.Retirada, post.Estado);
        Assert.Equal("Cambié de universidad", resultado.Valor.Motivo);
        Assert.Equal(avisarCoordinador, resultado.Valor.AvisarCoordinador);
        Assert.Equal(new CambioDeEstado(anterior, EstadoPostulacion.Retirada, Ahora, "cuenta-autenticada"), post.UltimoCambio);
        Assert.False(post.PasarAVerificacion(EstadoCiclo.Cerrado, Ahora));
        Assert.False(post.ResolverCompletitud(new(null, []), Ahora, Ahora));
        Assert.All(Enum.GetValues<EstadoPostulacion>(), siguiente =>
            Assert.False(TransicionesDePostulacion.Permite(EstadoPostulacion.Retirada, siguiente)));
    }

    [Theory]
    [InlineData(EstadoPostulacion.EnPreparacion)]
    [InlineData(EstadoPostulacion.EnEvaluacion)]
    [InlineData(EstadoPostulacion.Rechazada)]
    [InlineData(EstadoPostulacion.Otorgada)]
    [InlineData(EstadoPostulacion.NoElegible)]
    [InlineData(EstadoPostulacion.SinEfecto)]
    [InlineData(EstadoPostulacion.Retirada)]
    public void Retirar_EstadoNoPermitido_Rechaza(EstadoPostulacion estado)
    {
        var post = Crear(estado);
        Assert.True(post.Retirar(null, "cuenta-autenticada", Ahora).EsFallido);
        Assert.Equal(estado, post.Estado);
        Assert.Null(post.UltimoCambio);
    }

    [Fact]
    public void Retirar_MotivoOpcionalOLargo_RespetaLimite()
    {
        var post = Crear(EstadoPostulacion.Recibida);
        Assert.True(post.Retirar(new string('x', 501), "cuenta-autenticada", Ahora).EsFallido);
        Assert.Equal(EstadoPostulacion.Recibida, post.Estado);
        Assert.Null(post.Retirar("   ", "cuenta-autenticada", Ahora).Valor.Motivo);
        Assert.Equal(500, Crear(EstadoPostulacion.Recibida).Retirar(new string('x', 500), "cuenta-autenticada", Ahora).Valor.Motivo!.Length);
    }

    private static Postulacion Crear(EstadoPostulacion estado) => Postulacion.Restaurar(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, estado, "POS-1", Ahora.AddDays(-1), []);
}
