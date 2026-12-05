using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Calendario;

public enum TipoDeDestinatario
{
    Becario = 1,
    UniversidadAliada
}

/// <summary>A quién se paga un desembolso. Solo guarda la identidad: los datos bancarios se resuelven al confirmar (CA-41.6).</summary>
public sealed record Destinatario
{
    public TipoDeDestinatario Tipo { get; }
    public Guid Id { get; }

    private Destinatario(TipoDeDestinatario tipo, Guid id)
    {
        Tipo = tipo;
        Id = id;
    }

    public bool EsUniversidadAliada => Tipo == TipoDeDestinatario.UniversidadAliada;

    public static Destinatario ParaBecario(BecarioId becarioId) => new(TipoDeDestinatario.Becario, becarioId.Valor);

    public static Destinatario ParaUniversidad(UniversidadId universidadId) =>
        new(TipoDeDestinatario.UniversidadAliada, universidadId.Valor);
}
