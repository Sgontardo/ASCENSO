using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas;

/// <summary>
/// Catálogo de errores de dominio con códigos estables (1.5.1).
/// Los códigos son la única referencia fiable entre capas: nunca comparar por descripción.
/// </summary>
public static class ProgramaErrors
{
    // ── Nombre ───────────────────────────────────────────────────────────────
    public static readonly Error NombreRepetido = new("Programa.NombreRepetido",
        "Ya existe un programa con ese nombre en el mismo periodo académico.");

    // ── Aportes ──────────────────────────────────────────────────────────────
    public static readonly Error SinAportes = new("Programa.SinAportes",
        "El programa debe tener al menos un aporte mayor que cero.");

    // ── Cobertura ─────────────────────────────────────────────────────────────
    public static readonly Error PorcentajeInvalido = new("Programa.PorcentajeInvalido",
        "El porcentaje de cobertura parcial debe ser un entero entre 1 y 99.");

    public static readonly Error MontoFijoInvalido = new("Programa.MontoFijoInvalido",
        "El monto fijo de cobertura por periodo debe ser mayor que cero.");

    // ── Donante ──────────────────────────────────────────────────────────────
    public static readonly Error DonanteInactivo = new("Programa.DonanteInactivo",
        "No se puede agregar un aporte de un donante inactivo.");

    // ── Periodo ───────────────────────────────────────────────────────────────
    public static readonly Error PeriodoInexistente = new("Programa.PeriodoInexistente",
        "El periodo académico de inicio indicado no existe.");

    // ── Coordinador ───────────────────────────────────────────────────────────
    public static readonly Error CoordinadorInvalido = new("Programa.CoordinadorInvalido",
        "El usuario asignado como Coordinador no tiene el rol requerido.");

    // ── Acceso ────────────────────────────────────────────────────────────────
    public static readonly Error AccesoDenegado = new("Programa.AccesoDenegado",
        "El usuario no tiene el tipo de usuario, la verificación en dos pasos o el alcance requeridos para esta acción.");

    // ── Presupuesto (HU-29) ───────────────────────────────────────────────────
    public static readonly Error DisponibleInsuficiente = new("Programa.DisponibleInsuficiente",
        "La operación dejaría el presupuesto disponible del programa por debajo de cero.");

    public static readonly Error DonanteNoRegistrado = new("Programa.DonanteNoRegistrado",
        "El aporte es de un donante que no está registrado.");

    // ── Existencia (HU-27: alcance del Coordinador responsable) ──────────────
    public static readonly Error NoEncontrado = new("Programa.NoEncontrado",
        "El programa de becas indicado no existe.");

    // ── Cupo ──────────────────────────────────────────────────────────────────
    public static readonly Error CupoNoAumenta = new("Programa.CupoNoAumenta",
        "El nuevo cupo debe ser mayor al cupo actual del programa.");

    // ── Estado ────────────────────────────────────────────────────────────────
    /// <summary>HU-33 (INV-PRG-06): solo un programa Vigente compromete presupuesto.</summary>
    public static readonly Error NoVigente = new("Programa.NoVigente",
        "Solo un programa Vigente puede reservar presupuesto y cupo.");

    public static readonly Error ModificacionNoPermitida = new("Programa.ModificacionNoPermitida",
        "Solo se pueden modificar los datos de un programa en estado EnConfiguracion.");
}
