using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Comites;

/// <summary>Errores esperados del negocio del comité evaluador (D-A2-02).</summary>
public static class ComiteErrors
{
    public static readonly Error MiembroNoActivo = new(
        "Comite.MiembroNoActivo",
        "La jefatura debe ser un miembro activo del comité.");

    public static readonly Error MiembroNoEncontrado = new(
        "Comite.MiembroNoEncontrado",
        "La persona no es miembro del comité de este programa.");

    public static readonly Error UsuarioSinRolDeEvaluador = new(
        "Comite.UsuarioSinRolDeEvaluador",
        "Debe darse de alta primero como Miembro del comité evaluador (Área 7).");

    public static readonly Error ComiteNoEncontrado = new(
        "Comite.NoEncontrado",
        "El programa todavía no tiene comité evaluador.");
}
