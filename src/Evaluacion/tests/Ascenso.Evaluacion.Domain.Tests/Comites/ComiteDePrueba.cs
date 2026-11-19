using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Tests.Comites;

/// <summary>Datos y atajos compartidos por las pruebas del agregado ComiteEvaluador.</summary>
internal static class ComiteDePrueba
{
    public static readonly DateTimeOffset Ahora = new(2026, 11, 18, 10, 0, 0, TimeSpan.Zero);

    public static MiembroCandidato Interno(string nombre = "Ana Pérez") =>
        new(UsuarioId.Nuevo(), nombre, TipoDeMiembro.Interno);

    public static MiembroCandidato Externo(string nombre = "Luis Gómez") =>
        new(UsuarioId.Nuevo(), nombre, TipoDeMiembro.Externo);

    /// <summary>Comité con los candidatos dados ya agregados y sin eventos pendientes.</summary>
    public static ComiteEvaluador Con(params MiembroCandidato[] candidatos)
    {
        var comite = ComiteEvaluador.Conformar(ProgramaId.Nuevo());
        foreach (var candidato in candidatos)
            comite.AgregarMiembro(candidato, Ahora);
        comite.LimpiarEventos();
        return comite;
    }
}
