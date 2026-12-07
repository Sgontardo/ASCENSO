using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using static Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.EstadoBeca;

namespace Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas;

/// <summary>Tabla de transiciones de docs/ddd/area-5/06-agregado-beca.md (RN-26, RD-15, RD-16), celda por celda.</summary>
public class EstadoBecaTests
{
    private static readonly EstadoBeca[] Todos = Enum.GetValues<EstadoBeca>();

    /// <summary>Transiciones permitidas; cualquier otro par (incluido volver a Otorgada) está prohibido.</summary>
    private static readonly HashSet<(EstadoBeca Desde, EstadoBeca Hacia)> Permitidas = new()
    {
        (Otorgada, Activa), (Otorgada, Revocada),
        (Activa, Suspendida), (Activa, Renovada), (Activa, Concluida), (Activa, Revocada),
        (Suspendida, Activa), (Suspendida, Revocada),
        (Renovada, Suspendida), (Renovada, Renovada), (Renovada, Concluida), (Renovada, Revocada),
    };

    public static IEnumerable<object[]> TodasLasCeldas() =>
        from desde in Todos
        from hacia in Todos
        select new object[] { desde, hacia, Permitidas.Contains((desde, hacia)) };

    [Fact]
    public void Existen_exactamente_los_seis_estados_del_DDD()
        => Todos.Select(e => e.ToString()).Should().BeEquivalentTo(
            "Otorgada", "Activa", "Renovada", "Suspendida", "Concluida", "Revocada");

    [Theory]
    [MemberData(nameof(TodasLasCeldas))]
    public void PuedePasarA_respeta_la_tabla_de_transiciones(EstadoBeca desde, EstadoBeca hacia, bool permitida)
        => desde.PuedePasarA(hacia).Should().Be(permitida, $"{desde} → {hacia} debe ser {(permitida ? "permitida" : "prohibida")}");

    [Theory]
    [InlineData(Otorgada, true)]
    [InlineData(Activa, true)]
    [InlineData(Suspendida, true)]
    [InlineData(Renovada, true)]
    [InlineData(Concluida, false)]
    [InlineData(Revocada, false)]
    public void EsActivo_es_verdadero_solo_en_estados_no_finales(EstadoBeca estado, bool esperado)
        => estado.EsActivo().Should().Be(esperado);

    [Theory]
    [InlineData(Concluida)]
    [InlineData(Revocada)]
    public void Los_estados_finales_no_pasan_a_ningun_otro(EstadoBeca final)
    {
        final.EsFinal().Should().BeTrue();
        Todos.Should().OnlyContain(hacia => !final.PuedePasarA(hacia));
    }

    [Fact]
    public void Ningun_estado_vuelve_a_Otorgada()
        => Todos.Should().OnlyContain(desde => !desde.PuedePasarA(Otorgada));

    [Fact]
    public void Renovada_solo_vuelve_a_Activa_via_Suspendida()
    {
        Renovada.PuedePasarA(Activa).Should().BeFalse();
        Renovada.PuedePasarA(Suspendida).Should().BeTrue();
        Suspendida.PuedePasarA(Activa).Should().BeTrue();
    }
}
