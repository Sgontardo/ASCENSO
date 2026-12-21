using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.Programas.Application.Aperturas;
using Ascenso.Programas.Application.Periodos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Ascenso.Programas.Infrastructure.Adapters;

/// <summary>Resuelve códigos AAAA-N en Calendario reutilizando <see cref="PeriodosParaDesembolsosHttp"/>.</summary>
public sealed class ResolutorDePeriodoPorCodigoHttp(PeriodosParaDesembolsosHttp periodos) : IResolutorDePeriodoPorCodigo
{
    public Task<Guid?> ResolverAsync(string codigo, CancellationToken ct = default) => periodos.ObtenerIdAsync(codigo, ct);
}

/// <summary>
/// Resolutor simulado de Development/Testing: id determinista por código, únicamente cuando no hay
/// AREA7_CALENDARIO_URL configurada.
/// </summary>
public sealed class ResolutorDePeriodoPorCodigoSimulado : IResolutorDePeriodoPorCodigo
{
    public Task<Guid?> ResolverAsync(string codigo, CancellationToken ct = default)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"periodo:{codigo}"));
        return Task.FromResult<Guid?>(new Guid(hash.AsSpan(0, 16)));
    }
}

/// <summary>
/// Lectura de solo lectura del uso de un periodo en las tablas de Programas (CA-78.6), siempre con
/// <c>AsNoTracking()</c>.
/// </summary>
public sealed class ConsultaUsoDePeriodoProgramas : IConsultaUsoDePeriodoProgramas
{
    private readonly Persistence.BecasDbContext _db;

    public ConsultaUsoDePeriodoProgramas(Persistence.BecasDbContext db) => _db = db;

    public async Task<string?> MotivoDeUsoAsync(Guid periodoAcademicoId, CancellationToken ct = default)
    {
        if (await _db.Programas.AsNoTracking().AnyAsync(p => p.PeriodoInicioId == periodoAcademicoId, ct))
            return "El periodo tiene programas ligados";
        if (await _db.Aportes.AsNoTracking().AnyAsync(a => a.PeriodoAcademicoId == periodoAcademicoId, ct))
            return "El periodo tiene aportes ligados";
        if (await _db.Set<Domain.Programas.Reservas.ReservaDePresupuesto>().AsNoTracking()
                .AnyAsync(r => r.PeriodoAcademicoId == periodoAcademicoId, ct))
            return "El periodo tiene reservas ligadas";
        if (await _db.Ofertas.AsNoTracking().AnyAsync(o => o.PeriodoAcademicoId == periodoAcademicoId, ct))
            return "El periodo tiene ofertas ligadas";
        if (await _db.Set<Domain.Universidades.CostoDeMatriculaDeReferencia>().AsNoTracking()
                .AnyAsync(c => c.PeriodoAcademicoId == periodoAcademicoId, ct))
            return "El periodo tiene costos de matrícula ligados";
        if (await _db.PostulacionesSeleccionadas.AsNoTracking()
                .AnyAsync(p => p.PeriodoAcademicoId == periodoAcademicoId, ct))
            return "El periodo tiene postulaciones seleccionadas ligadas";
        if (await _db.HistorialBecas.AsNoTracking().AnyAsync(h => h.PeriodoAcademicoId == periodoAcademicoId, ct))
            return "El periodo tiene historial de becas ligado";
        return null;
    }
}

/// <summary>Adaptador HTTP de <c>GET {AREA7_CALENDARIO_URL}/api/calendario/periodo-actual</c>.</summary>
public sealed class CalendarioParaAperturasHttp : ICalendarioParaAperturas
{
    public const string NombreCliente = "CalendarioParaAperturas";

    private readonly HttpClient _http;
    private readonly IConfiguration _configuracion;
    private readonly ILogger<CalendarioParaAperturasHttp>? _logger;

    public CalendarioParaAperturasHttp(HttpClient http, IConfiguration configuracion,
        ILogger<CalendarioParaAperturasHttp>? logger = null)
    {
        _http = http;
        _configuracion = configuracion;
        _logger = logger;
    }

    public async Task<PeriodoActualParaAperturas?> ObtenerPeriodoActualAsync(CancellationToken ct = default)
    {
        var urlBase = _configuracion["AREA7_CALENDARIO_URL"]?.Trim();
        if (string.IsNullOrWhiteSpace(urlBase) || !Uri.TryCreate(urlBase.TrimEnd('/') + "/", UriKind.Absolute, out var baseUri)
            || baseUri.Scheme is not ("http" or "https") || baseUri.UserInfo.Length != 0)
            throw new HttpRequestException("Falta AREA7_CALENDARIO_URL para consultar el periodo actual.");

        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(TimeSpan.FromSeconds(5));
        using var respuesta = await _http.GetAsync(new Uri(baseUri, "api/calendario/periodo-actual"), limite.Token);
        if (respuesta.StatusCode == HttpStatusCode.NotFound) return null;
        respuesta.EnsureSuccessStatusCode();

        var remoto = await respuesta.Content.ReadFromJsonAsync<PeriodoRemoto>(cancellationToken: limite.Token);
        if (remoto is null || remoto.Id == Guid.Empty || string.IsNullOrWhiteSpace(remoto.Codigo)
            || remoto.FechaFin == default)
        {
            _logger?.LogWarning("Calendario devolvió un periodo actual incompleto.");
            return null;
        }

        return new PeriodoActualParaAperturas(remoto.Id, remoto.Codigo.Trim(), remoto.FechaInicio, remoto.FechaFin);
    }

    private sealed record PeriodoRemoto(Guid Id, string? Codigo, DateOnly FechaInicio, DateOnly FechaFin);
}
