namespace Ascenso.Reporteria.Domain.Bitacora;

/// <summary>Primer punto donde la cadena no cuadra.</summary>
public sealed record FallaDeIntegridad(long Secuencia, Guid? RegistroId, string Motivo);

/// <summary>
/// Recorre la cadena en orden de secuencia, por tramos, y se detiene en la primera diferencia (CA-70.5): un sello
/// que no coincide con su contenido, un sello anterior que no es el del registro previo o una secuencia que falta.
/// </summary>
public sealed class VerificadorDeIntegridad
{
    private long _secuenciaEsperada = 1;
    private string _hashEsperado = RegistroDeBitacora.HashDeOrigen;

    public long Verificados { get; private set; }
    public FallaDeIntegridad? Falla { get; private set; }

    /// <summary>Última secuencia verificada (para pedir el siguiente tramo).</summary>
    public long UltimaSecuencia => _secuenciaEsperada - 1;

    /// <summary>Verifica el siguiente tramo; devuelve false en cuanto encuentra una falla.</summary>
    public bool Verificar(IEnumerable<RegistroDeBitacora> tramo)
    {
        if (Falla is not null) return false;

        foreach (var registro in tramo)
        {
            if (registro.Secuencia != _secuenciaEsperada)
                return Fallar(new FallaDeIntegridad(_secuenciaEsperada, null,
                    $"Falta el registro {_secuenciaEsperada} (sigue el {registro.Secuencia})."));
            if (registro.HashAnterior != _hashEsperado)
                return Fallar(new FallaDeIntegridad(registro.Secuencia, registro.Id,
                    "El sello anterior no coincide con el del registro previo."));
            if (registro.CalcularHash() != registro.Hash)
                return Fallar(new FallaDeIntegridad(registro.Secuencia, registro.Id,
                    "El contenido del registro no coincide con su sello."));

            _hashEsperado = registro.Hash;
            _secuenciaEsperada++;
            Verificados++;
        }
        return true;
    }

    private bool Fallar(FallaDeIntegridad falla)
    {
        Falla = falla;
        return false;
    }
}
