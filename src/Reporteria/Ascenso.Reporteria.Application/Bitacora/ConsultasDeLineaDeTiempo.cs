using System.Text.Json;
using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Domain.Comun;
using MediatR;

namespace Ascenso.Reporteria.Application.Bitacora;

/// <summary>Consulta CQRS del contrato D8 (HU-61): línea de tiempo consolidada de una beca sin campos sensibles.</summary>
public sealed record ConsultarLineaDeTiempoDeBeca(Guid BecaId) : IRequest<Result<LineaDeTiempoDeBecaDto>>, IConsulta;

/// <summary>DTO exacto que consume <c>LineaDeTiempoHttp</c> de Gestión de Becas.</summary>
public sealed record LineaDeTiempoDeBecaDto(Guid BecaId, bool Completa, IReadOnlyList<RegistroDeLineaDeTiempoDto> Registros);

public sealed record RegistroDeLineaDeTiempoDto(
    Guid RegistroId, Guid EventoId, Guid BecaId, string Accion, string Tipo, DateTimeOffset OcurridoEn,
    string? Periodo, Guid? ActorUsuarioId, string? ActorRol);

internal sealed class ConsultaDeLineaDeTiempoDeBecaHandler
    : IRequestHandler<ConsultarLineaDeTiempoDeBeca, Result<LineaDeTiempoDeBecaDto>>
{
    public static readonly Error BecaIdInvalido = new("Validacion.BecaIdInvalido",
        "El identificador de la beca es obligatorio.");

    private readonly ILecturaDeLineaDeTiempoDeBeca _lectura;

    public ConsultaDeLineaDeTiempoDeBecaHandler(ILecturaDeLineaDeTiempoDeBeca lectura) => _lectura = lectura;

    public async Task<Result<LineaDeTiempoDeBecaDto>> Handle(ConsultarLineaDeTiempoDeBeca consulta, CancellationToken ct)
    {
        if (consulta.BecaId == Guid.Empty) return BecaIdInvalido;
        var registros = await _lectura.DeBecaAsync(consulta.BecaId, ct);
        var proyecciones = registros.Select(r => new RegistroDeLineaDeTiempoDto(
            r.ClaveDeIdempotencia, r.ClaveDeIdempotencia, consulta.BecaId, r.Accion, r.Accion, r.OcurridoEn,
            Periodo(r.Datos), r.ActorUsuarioId, r.ActorRol)).ToList();
        return new LineaDeTiempoDeBecaDto(consulta.BecaId, true, proyecciones);
    }

    private static string? Periodo(string datos)
    {
        try
        {
            using var documento = JsonDocument.Parse(datos);
            if (documento.RootElement.ValueKind != JsonValueKind.Object) return null;
            foreach (var propiedad in documento.RootElement.EnumerateObject())
            {
                if (!string.Equals(propiedad.Name, "periodo", StringComparison.OrdinalIgnoreCase)) continue;
                if (propiedad.Value.ValueKind != JsonValueKind.String) return null;
                var texto = propiedad.Value.GetString();
                return string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
            }
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
