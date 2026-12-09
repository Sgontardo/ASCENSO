using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Consentimientos;
using MediatR;

namespace Ascenso.Reporteria.Application.Consentimientos;

// Consentimiento de presentación al donante (HU-67). Solo el propio becario ve, otorga o retira el de su beca.

public interface IConsentimientosRepository
{
    void Agregar(ConsentimientoDePresentacion consentimiento);
    Task<ConsentimientoDePresentacion?> ObtenerAsync(Guid becaId, CancellationToken ct = default);

    /// <summary>Los consentimientos de esas becas (HU-68), por beca.</summary>
    Task<IReadOnlyDictionary<Guid, ConsentimientoDePresentacion>> DeBecasAsync(IReadOnlyCollection<Guid> becas,
        CancellationToken ct = default);
}

/// <summary>Becas, becarios y donantes proyectados de los eventos de Programas y del Área 5.</summary>
public interface IBecasDeReporteria
{
    Task<BecaDelConsentimiento?> BecaAsync(Guid becaId, CancellationToken ct = default);
    Task<IReadOnlyList<BecaDelConsentimiento>> BecasDelBecarioAsync(IReadOnlyCollection<Guid> becarios, CancellationToken ct = default);

    /// <summary>Los becarios del usuario (BecarioHabilitado trae el usuario de Keycloak).</summary>
    Task<IReadOnlyList<Guid>> BecariosDelUsuarioAsync(UsuarioId usuario, CancellationToken ct = default);

    /// <summary>Donantes que aportaron al programa; el nombre solo si Programas lo publica.</summary>
    Task<IReadOnlyList<DonanteDto>> DonantesDelProgramaAsync(Guid programaId, CancellationToken ct = default);
}

public sealed record DonanteDto(Guid Id, string? Nombre);

public sealed record VerMiConsentimiento(Guid BecaId) : IRequest<Result<PrivacidadDeLaBecaDto>>, IConsulta;

/// <summary>Mi beca › Privacidad para todas las becas del becario.</summary>
public sealed record VerMisConsentimientos : IRequest<Result<IReadOnlyList<PrivacidadDeLaBecaDto>>>, IConsulta;

public sealed record OtorgarConsentimiento(Guid BecaId, IReadOnlyList<string> Datos, string? Testimonio)
    : IRequest<Result<PrivacidadDeLaBecaDto>>, IComando;

public sealed record RetirarConsentimiento(Guid BecaId) : IRequest<Result<PrivacidadDeLaBecaDto>>, IComando;

/// <summary>Pasos 1 y 2: los donantes del programa, lo que se compartiría y lo que nunca, y el estado actual.</summary>
public sealed record PrivacidadDeLaBecaDto(
    Guid BecaId, Guid ProgramaId, string EstadoDeLaBeca, string Estado, IReadOnlyList<string> DatosAutorizados, string? Testimonio,
    DateTimeOffset? Desde, IReadOnlyList<DonanteDto> Donantes, IReadOnlyList<string> DatosQueSePuedenCompartir,
    IReadOnlyList<string> DatosQueNuncaSeComparten, IReadOnlyList<CambioDeConsentimientoDto> Historial);

public sealed record CambioDeConsentimientoDto(string Estado, IReadOnlyList<string> Datos, DateTimeOffset Fecha);

internal sealed class CasosDeConsentimiento :
    IRequestHandler<VerMiConsentimiento, Result<PrivacidadDeLaBecaDto>>,
    IRequestHandler<VerMisConsentimientos, Result<IReadOnlyList<PrivacidadDeLaBecaDto>>>,
    IRequestHandler<OtorgarConsentimiento, Result<PrivacidadDeLaBecaDto>>,
    IRequestHandler<RetirarConsentimiento, Result<PrivacidadDeLaBecaDto>>
{
    /// <summary>Sin decisión explícita el becario no consiente (CA-67.1).</summary>
    public const string SinDecision = "SinDecision";

    private static readonly IReadOnlyList<string> QueSePuedenCompartir = Enum.GetNames<DatoAutorizado>();

    private readonly IConsentimientosRepository _consentimientos;
    private readonly IBecasDeReporteria _becas;
    private readonly IUsuarioActual _usuario;
    private readonly IBecarioDelToken _token;
    private readonly IReloj _reloj;

    public CasosDeConsentimiento(IConsentimientosRepository consentimientos, IBecasDeReporteria becas, IUsuarioActual usuario,
        IBecarioDelToken token, IReloj reloj)
    {
        _consentimientos = consentimientos;
        _becas = becas;
        _usuario = usuario;
        _token = token;
        _reloj = reloj;
    }

    public async Task<Result<PrivacidadDeLaBecaDto>> Handle(VerMiConsentimiento consulta, CancellationToken ct)
    {
        var propia = await BecaPropia(consulta.BecaId, ct);
        if (propia.EsFallo) return propia.Error;
        return await Vista(propia.Valor.Beca, await _consentimientos.ObtenerAsync(consulta.BecaId, ct), ct);
    }

    public async Task<Result<IReadOnlyList<PrivacidadDeLaBecaDto>>> Handle(VerMisConsentimientos consulta, CancellationToken ct)
    {
        var becas = await _becas.BecasDelBecarioAsync(await MisBecarios(ct), ct);
        var vistas = new List<PrivacidadDeLaBecaDto>();
        foreach (var beca in becas)
            vistas.Add(await Vista(beca, await _consentimientos.ObtenerAsync(beca.BecaId, ct), ct));
        return vistas;
    }

    public async Task<Result<PrivacidadDeLaBecaDto>> Handle(OtorgarConsentimiento comando, CancellationToken ct)
    {
        var propia = await BecaPropia(comando.BecaId, ct);
        if (propia.EsFallo) return propia.Error;
        var (beca, becario) = propia.Valor;

        var actual = await _consentimientos.ObtenerAsync(beca.BecaId, ct);
        var otorgado = ConsentimientoDePresentacion.Otorgar(actual, beca, becario, comando.Datos ?? Array.Empty<string>(),
            comando.Testimonio, _reloj.Ahora);
        if (otorgado.EsFallo) return otorgado.Error;
        if (actual is null) _consentimientos.Agregar(otorgado.Valor);
        return await Vista(beca, otorgado.Valor, ct);
    }

    public async Task<Result<PrivacidadDeLaBecaDto>> Handle(RetirarConsentimiento comando, CancellationToken ct)
    {
        var propia = await BecaPropia(comando.BecaId, ct);
        if (propia.EsFallo) return propia.Error;
        var (beca, becario) = propia.Valor;

        if (await _consentimientos.ObtenerAsync(beca.BecaId, ct) is not { } consentimiento) return ConsentimientoErrors.NoOtorgado;
        var retiro = consentimiento.Retirar(becario, _reloj.Ahora);
        return retiro.EsFallo ? retiro.Error : await Vista(beca, consentimiento, ct);
    }

    /// <summary>Un Coordinador o cualquier otra persona recibe 403 (I-CO3).</summary>
    private async Task<Result<(BecaDelConsentimiento Beca, Guid Becario)>> BecaPropia(Guid becaId, CancellationToken ct)
    {
        if (await _becas.BecaAsync(becaId, ct) is not { } beca) return ConsentimientoErrors.BecaNoEncontrada;
        return (await MisBecarios(ct)).Contains(beca.BecarioId) ? (beca, beca.BecarioId) : ConsentimientoErrors.AccesoDenegado;
    }

    private async Task<IReadOnlyCollection<Guid>> MisBecarios(CancellationToken ct)
    {
        var becarios = (await _becas.BecariosDelUsuarioAsync(_usuario.Id, ct)).ToHashSet();
        if (_token.BecarioId is { } delToken) becarios.Add(delToken);
        return becarios;
    }

    private async Task<PrivacidadDeLaBecaDto> Vista(BecaDelConsentimiento beca, ConsentimientoDePresentacion? c, CancellationToken ct) => new(
        beca.BecaId, beca.ProgramaId, beca.Estado, c?.Estado.ToString() ?? SinDecision,
        c is { Estado: EstadoDeConsentimiento.Otorgado } ? c.Vigente.Datos.Select(d => d.ToString()).ToList() : Array.Empty<string>(),
        c is { Estado: EstadoDeConsentimiento.Otorgado } ? c.Vigente.Testimonio : null, c?.Vigente.Fecha,
        await _becas.DonantesDelProgramaAsync(beca.ProgramaId, ct), QueSePuedenCompartir,
        ConsentimientoDePresentacion.DatosQueNuncaSeComparten,
        c?.Historial.Select(h => new CambioDeConsentimientoDto(h.Estado.ToString(), h.Datos.Select(d => d.ToString()).ToList(), h.Fecha))
            .ToList() ?? new List<CambioDeConsentimientoDto>());
}
