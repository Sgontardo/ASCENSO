namespace Ascenso.GestionDeBecas.Application.Pausas;

public sealed class PoliticaDeUrgenciaDePausa(int umbral)
{
    private readonly int _dias = umbral >= 0 ? umbral : throw new ArgumentOutOfRangeException(nameof(umbral));
    public bool EsUrgente(DateOnly hoy, DateOnly inicio) => inicio >= hoy && inicio.DayNumber - hoy.DayNumber < _dias;
}
