using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas;

/// <summary>Datos de prueba para el agregado Beca (equivalentes al contenido de OfertaAceptada de Programas).</summary>
internal static class BecaDePrueba
{
    public static readonly DateTimeOffset Ahora = new(2026, 12, 7, 15, 0, 0, TimeSpan.Zero);
    public static readonly Guid Coordinador = Guid.NewGuid();

    public static DatosDeOtorgamiento Datos(
        bool compromisoExigido = true,
        Guid? becaId = null,
        Guid? periodoAcademicoId = null,
        decimal monto = 1500m,
        int duracion = 8) => new(
            new BecaId(becaId ?? Guid.NewGuid()),
            OfertaId.Nuevo(),
            BecarioId.Nuevo(),
            PersonaId.Nuevo(),
            ProgramaId.Nuevo(),
            UniversidadId.Nuevo(),
            PeriodoAcademico.Crear("2026-1").Valor,
            periodoAcademicoId ?? Guid.NewGuid(),
            Dinero.Crear(monto, "USD").Valor,
            duracion,
            compromisoExigido);

    public static ContextoDeDecision Decision(string justificacion = "Oferta aceptada", DateTimeOffset? instante = null)
        => ContextoDeDecision.Crear(Coordinador, "Integracion", instante ?? Ahora, justificacion).Valor;

    public static Beca Otorgada(bool compromisoExigido = true)
    {
        var beca = Beca.Otorgar(Datos(compromisoExigido), Decision()).Valor;
        beca.LimpiarEventos();
        return beca;
    }
}
