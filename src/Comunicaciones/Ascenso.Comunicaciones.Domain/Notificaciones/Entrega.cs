namespace Ascenso.Comunicaciones.Domain.Notificaciones;

/// <summary>Entrega de una notificación por un canal externo (Correo, SMS), con sus reintentos.</summary>
public sealed class Entrega
{
    public const int LongitudMaximaDelError = 500;

    private Entrega() { } // EF Core

    internal Entrega(Canal canal, DateTimeOffset ahora)
    {
        Id = Guid.NewGuid();
        Canal = canal;
        Estado = EstadoDeEntrega.Pendiente;
        ProximoIntentoEn = ahora;
    }

    public Guid Id { get; private set; }
    public Canal Canal { get; private set; }
    public EstadoDeEntrega Estado { get; private set; }
    public int Intentos { get; private set; }
    public string? UltimoError { get; private set; }
    public DateTimeOffset? EnviadaEn { get; private set; }

    /// <summary>Cuándo toca el siguiente intento (espera creciente entre reintentos).</summary>
    public DateTimeOffset? ProximoIntentoEn { get; private set; }

    internal void MarcarEnviada(DateTimeOffset ahora)
    {
        Intentos++;
        Estado = EstadoDeEntrega.Enviada;
        EnviadaEn = ahora;
        ProximoIntentoEn = null;
    }

    /// <summary>Devuelve true si la falla fue la definitiva.</summary>
    internal bool RegistrarFalla(string error, int maxIntentos, DateTimeOffset ahora)
    {
        Intentos++;
        UltimoError = error.Length > LongitudMaximaDelError ? error[..LongitudMaximaDelError] : error;
        if (Intentos >= maxIntentos)
        {
            Estado = EstadoDeEntrega.Fallida;
            ProximoIntentoEn = null;
            return true;
        }

        ProximoIntentoEn = ahora.AddMinutes(Math.Pow(2, Intentos)); // 2, 4, 8… minutos
        return false;
    }
}
