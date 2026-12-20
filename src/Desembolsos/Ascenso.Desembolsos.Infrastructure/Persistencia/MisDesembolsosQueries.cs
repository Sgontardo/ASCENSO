using System.Text.Json;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

/// <summary>
/// HU-49: lado de lectura (CQRS) para el Becario autenticado. Proyecta directo a DTOs con AsNoTracking y sin acceso
/// a IProtectorDeDatos ni a columnas de cuentas bancarias.
/// </summary>
public sealed class MisDesembolsosQueries : IMisDesembolsosQueries
{
    private const string MensajeSinCalendarioDefecto = "Los desembolsos de este periodo aún no se han programado.";
    private const string AccionVerificarDatosDePago = "Verifique y actualice sus datos de pago.";
    private const string AccionContactarFinanzasUniversidad =
        "Contacte al equipo financiero de la Fundación para verificar el pago a la universidad.";

    private readonly DesembolsosDbContext _db;

    public MisDesembolsosQueries(DesembolsosDbContext db) => _db = db;

    public async Task<MisDesembolsosDto?> ObtenerMisDesembolsosAsync(
        BecarioId becarioId, PeriodoAcademico? periodo, CancellationToken ct)
    {
        var id = becarioId.Valor;

        var periodosCalendario = await _db.Calendarios.AsNoTracking()
            .Where(c => c.BecarioId == id)
            .Select(c => new { c.PeriodoAnio, c.PeriodoNumero })
            .Distinct()
            .ToListAsync(ct);

        var periodosBeca = await _db.BecasParaPagos.AsNoTracking()
            .Where(b => b.BecarioId == id)
            .Select(b => new { b.PeriodoAnio, b.PeriodoNumero })
            .Distinct()
            .ToListAsync(ct);

        var periodosOrdenados = periodosCalendario
            .Concat(periodosBeca)
            .Select(p => (p.PeriodoAnio, p.PeriodoNumero))
            .Distinct()
            .OrderByDescending(p => p.PeriodoAnio)
            .ThenByDescending(p => p.PeriodoNumero)
            .ToList();

        if (periodosOrdenados.Count == 0)
            return null;

        var periodosDisponibles = periodosOrdenados
            .Select(p => $"{p.PeriodoAnio}-{p.PeriodoNumero}")
            .ToArray();

        var (anioObjetivo, numeroObjetivo) = periodo is { } solicitado
            ? (solicitado.Anio, solicitado.Numero)
            : periodosOrdenados[0];

        var periodoCodigo = $"{anioObjetivo}-{numeroObjetivo}";

        var calendarioCandidato = await (
                from c in _db.Calendarios.AsNoTracking()
                join b in _db.BecasParaPagos.AsNoTracking() on c.BecaId equals b.BecaId into becas
                from b in becas.DefaultIfEmpty()
                where c.BecarioId == id
                      && c.PeriodoAnio == anioObjetivo
                      && c.PeriodoNumero == numeroObjetivo
                orderby b != null && b.Estado != "Concluida" && b.Estado != "Revocada" ? 0 : 1,
                    c.ActualizadoEn descending,
                    c.CalendarioId
                select new
                {
                    Calendario = c,
                    Beca = b
                })
            .FirstOrDefaultAsync(ct);

        if (calendarioCandidato is not null)
        {
            var cal = calendarioCandidato.Calendario;
            var beca = calendarioCandidato.Beca;
            var estadoDeLaBeca = beca?.Estado ?? EstadoDeLaBeca.Activa.ToString();
            var suspension = MapearSuspension(estadoDeLaBeca, beca?.Suspension);

            var filas = await _db.Desembolsos.AsNoTracking()
                .Where(d => d.CalendarioId == cal.CalendarioId)
                .OrderBy(d => d.FechaProgramada)
                .ThenBy(d => d.DesembolsoId)
                .Select(d => new
                {
                    d.DesembolsoId,
                    d.FechaProgramada,
                    d.Monto,
                    d.DestinatarioTipo,
                    d.PagoDestinatarioTipo,
                    d.Estado,
                    d.DesembolsoOrigenId,
                    d.EsRemanenteParcial,
                    d.PagoFecha,
                    d.PagoMonto,
                    d.PagoReferencia,
                    d.FallaMotivo,
                    d.DevolucionMonto,
                    d.DevolucionMotivo
                })
                .ToListAsync(ct);

            var reprogramados = filas
                .Where(d => d.DesembolsoOrigenId.HasValue && !d.EsRemanenteParcial)
                .Select(d => d.DesembolsoOrigenId!.Value)
                .ToHashSet();

            var pagado = EstadoDesembolso.Pagado.ToString();
            var programado = EstadoDesembolso.Programado.ToString();
            var detenido = EstadoDesembolso.Detenido.ToString();
            var fallido = EstadoDesembolso.Fallido.ToString();
            var devuelto = EstadoDesembolso.Devuelto.ToString();
            var cancelado = EstadoDesembolso.Cancelado.ToString();
            var universidad = TipoDeDestinatario.UniversidadAliada.ToString();

            var totalPagado = filas.Sum(f => f.Estado == pagado
                ? (f.PagoMonto ?? f.Monto)
                : (f.Estado == devuelto || f.Estado == cancelado) && f.DevolucionMonto is { } dev
                    ? (f.PagoMonto ?? f.Monto) - dev
                    : 0m);

            var pendiente = filas
                .Where(f => f.Estado == programado || f.Estado == detenido)
                .Sum(f => f.Monto);

            var desembolsos = filas.Select(d =>
            {
                var destinatarioEfectivo = d.PagoDestinatarioTipo ?? d.DestinatarioTipo;
                var destinatario = destinatarioEfectivo == universidad ? "mi universidad" : "yo";
                var esPagado = d.Estado == pagado;
                var esFallido = d.Estado == fallido;
                var esDevuelto = d.Estado == devuelto;
                var requiereAtencion = (esFallido || esDevuelto) && !reprogramados.Contains(d.DesembolsoId);
                var motivo = esFallido ? d.FallaMotivo : esDevuelto ? d.DevolucionMotivo : null;
                var accionEsperada = requiereAtencion
                    ? (destinatario == "yo" ? AccionVerificarDatosDePago : AccionContactarFinanzasUniversidad)
                    : null;

                return new MiDesembolsoDto(
                    d.DesembolsoId,
                    d.FechaProgramada,
                    d.Monto,
                    cal.Moneda,
                    destinatario,
                    d.Estado,
                    esPagado ? d.PagoFecha : null,
                    esPagado ? d.PagoReferencia : null,
                    requiereAtencion,
                    motivo,
                    accionEsperada);
            }).ToArray();

            return new MisDesembolsosDto(
                periodoCodigo,
                cal.Moneda,
                cal.MontoAprobado,
                totalPagado,
                pendiente,
                estadoDeLaBeca,
                TieneCalendario: true,
                MensajeSinCalendario: null,
                desembolsos,
                suspension,
                Array.Empty<AccionPendienteDto>(),
                periodosDisponibles);
        }

        // FA-1: no hay calendario en el periodo consultado; buscamos en la réplica de becas_para_pagos.
        var becaSinCalendario = await _db.BecasParaPagos.AsNoTracking()
            .Where(b => b.BecarioId == id
                        && b.PeriodoAnio == anioObjetivo
                        && b.PeriodoNumero == numeroObjetivo)
            .OrderBy(b => b.Estado != "Concluida" && b.Estado != "Revocada" ? 0 : 1)
            .ThenByDescending(b => b.ActualizadaEn)
            .ThenBy(b => b.BecaId)
            .FirstOrDefaultAsync(ct);

        if (becaSinCalendario is null)
            return null;

        var tieneDatosDePago = await _db.DatosDePago.AsNoTracking()
            .AnyAsync(d => d.BecarioId == id, ct);

        var acciones = new List<AccionPendienteDto>();
        if (!tieneDatosDePago)
            acciones.Add(new AccionPendienteDto(
                "RegistrarDatosDePago",
                "Debe registrar sus datos de pago para recibir los desembolsos."));
        if (becaSinCalendario.CompromisoExigido && !becaSinCalendario.CompromisoAprobado)
            acciones.Add(new AccionPendienteDto(
                "EsperarCompromisoAprobado",
                "Debe esperar la aprobación de su compromiso del becario."));

        return new MisDesembolsosDto(
            periodoCodigo,
            becaSinCalendario.Moneda,
            becaSinCalendario.MontoAprobadoDelPeriodo,
            TotalPagado: 0m,
            Pendiente: 0m,
            becaSinCalendario.Estado,
            TieneCalendario: false,
            MensajeSinCalendario: MensajeSinCalendarioDefecto,
            Array.Empty<MiDesembolsoDto>(),
            MapearSuspension(becaSinCalendario.Estado, becaSinCalendario.Suspension),
            acciones,
            periodosDisponibles);
    }

    private static SuspensionDeMiBecaDto? MapearSuspension(string estadoDeLaBeca, string? suspensionJson)
    {
        if (estadoDeLaBeca != EstadoDeLaBeca.Suspendida.ToString() || string.IsNullOrWhiteSpace(suspensionJson))
            return null;

        try
        {
            var datos = JsonSerializer.Deserialize<SuspensionParaPagos>(suspensionJson);
            return datos is null
                ? null
                : new SuspensionDeMiBecaDto(
                    datos.Motivo,
                    datos.AccionEsperada,
                    datos.FechaDeRevision,
                    datos.RevisionIndefinida);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
