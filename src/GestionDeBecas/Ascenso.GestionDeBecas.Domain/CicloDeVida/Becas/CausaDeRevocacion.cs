namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

public enum CausaDeRevocacion
{
    RetiroDeLaUniversidad = 1,
    InformacionFalsa,
    IncumplimientoGrave,
    CompromisoNoEntregado,
    Otra
}

public static class Operacion
{
    public const string RevocarBeca = nameof(RevocarBeca);
}
