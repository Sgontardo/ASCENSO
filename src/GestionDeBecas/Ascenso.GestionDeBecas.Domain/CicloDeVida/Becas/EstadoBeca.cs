namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

/// <summary>
/// Estados del ciclo de vida de la beca (docs/ddd/area-5/06 y 08). Se persiste y se expone siempre como texto.
/// </summary>
public enum EstadoBeca
{
    Otorgada = 1,
    Activa = 2,
    Renovada = 3,
    Suspendida = 4,
    Concluida = 5,
    Revocada = 6,
}

/// <summary>Reglas de <see cref="EstadoBeca"/>: tabla de transiciones permitidas (RN-26, RD-15, RD-16).</summary>
public static class EstadoBecaReglas
{
    /// <summary>Verdadero mientras la beca no está en un estado final (INV-BEC-02).</summary>
    public static bool EsActivo(this EstadoBeca estado) => !estado.EsFinal();

    /// <summary><c>Concluida</c> y <c>Revocada</c> son finales e inmodificables.</summary>
    public static bool EsFinal(this EstadoBeca estado) =>
        estado is EstadoBeca.Concluida or EstadoBeca.Revocada;

    /// <summary>
    /// Desde \ Hacia: Otorgada → Activa | Revocada; Activa → Suspendida | Renovada | Concluida | Revocada;
    /// Suspendida → Activa | Revocada; Renovada → Suspendida | Renovada | Concluida | Revocada;
    /// Concluida y Revocada → ninguno. Ningún estado vuelve a Otorgada.
    /// </summary>
    public static bool PuedePasarA(this EstadoBeca desde, EstadoBeca hacia) => (desde, hacia) switch
    {
        (EstadoBeca.Otorgada, EstadoBeca.Activa or EstadoBeca.Revocada) => true,
        (EstadoBeca.Activa, EstadoBeca.Suspendida or EstadoBeca.Renovada or EstadoBeca.Concluida or EstadoBeca.Revocada) => true,
        (EstadoBeca.Suspendida, EstadoBeca.Activa or EstadoBeca.Revocada) => true,
        (EstadoBeca.Renovada, EstadoBeca.Suspendida or EstadoBeca.Renovada or EstadoBeca.Concluida or EstadoBeca.Revocada) => true,
        _ => false,
    };
}
