using Ascenso.Desembolsos.Application.Desembolsos;

namespace Ascenso.Desembolsos.Api.Http;

/// <summary>Datos para marcar como Fallido un desembolso Programado (HU-44 FA-1).</summary>
public sealed record RegistroDeFallaDeDesembolsoHttp(
    DateOnly? Fecha,
    string? Motivo)
{
    public override string ToString() => nameof(RegistroDeFallaDeDesembolsoHttp);

    public RegistrarFallaDeDesembolso AComando(Guid desembolsoId) =>
        new(desembolsoId, Fecha, Motivo);
}

/// <summary>Datos para registrar la devolución bancaria de un desembolso Pagado (HU-44).</summary>
public sealed record RegistroDeDevolucionHttp(
    DateOnly? Fecha,
    decimal? MontoDevuelto,
    string? Moneda,
    string? Motivo,
    string? Referencia)
{
    public override string ToString() => nameof(RegistroDeDevolucionHttp);

    public RegistrarDevolucion AComando(Guid desembolsoId) =>
        new(desembolsoId, Fecha, MontoDevuelto, Moneda, Motivo, Referencia);
}

/// <summary>Datos para reprogramar o resolver un desembolso Fallido o Devuelto (HU-44).</summary>
public sealed record ReprogramacionDeDesembolsoHttp(
    DateOnly? NuevaFecha = null,
    string? DestinatarioTipo = null,
    Guid? DestinatarioId = null)
{
    public override string ToString() => nameof(ReprogramacionDeDesembolsoHttp);

    public ReprogramarDesembolso AComando(Guid desembolsoId) =>
        new(desembolsoId, NuevaFecha, DestinatarioTipo, DestinatarioId);
}
