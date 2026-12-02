using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

public sealed class DatosDePagoRepository : IDatosDePagoRepository
{
    private readonly DesembolsosDbContext _db;
    private readonly IProtectorDeDatos _protector;
    private readonly RegistroDeAgregados _registro;

    public DatosDePagoRepository(DesembolsosDbContext db, IProtectorDeDatos protector, RegistroDeAgregados registro)
    {
        _db = db;
        _protector = protector;
        _registro = registro;
    }

    public Task<bool> ExisteParaBecarioAsync(BecarioId becarioId, CancellationToken ct) =>
        _db.DatosDePago.AsNoTracking().AnyAsync(x => x.BecarioId == becarioId.Valor, ct);

    /// <summary>Lectura sin tracking (p. ej. Solicitar).</summary>
    public async Task<DatosDePagoDelBecario?> ObtenerPorBecarioAsync(BecarioId becarioId, CancellationToken ct)
    {
        var fila = await _db.DatosDePago.AsNoTracking()
            .SingleOrDefaultAsync(x => x.BecarioId == becarioId.Valor, ct);
        return fila is null ? null : await ReconstituirAsync(fila, ct);
    }

    /// <summary>
    /// Con tracking, en el mismo DbContext scoped de la unidad de trabajo: EF conserva el valor
    /// original de xmin y el UPDATE falla con DbUpdateConcurrencyException (409) si otro cambió la fila.
    /// </summary>
    public async Task<DatosDePagoDelBecario?> ObtenerParaActualizarAsync(BecarioId becarioId, CancellationToken ct)
    {
        var fila = await _db.DatosDePago
            .SingleOrDefaultAsync(x => x.BecarioId == becarioId.Valor, ct);
        return fila is null ? null : await ReconstituirAsync(fila, ct);
    }

    /// <summary>Solo agrega al contexto. El guardado y la transacción son de la unidad de trabajo.</summary>
    public Task AgregarAsync(DatosDePagoDelBecario datos, CancellationToken ct)
    {
        _db.DatosDePago.Add(new DatosDePagoFila
        {
            BecarioId = datos.BecarioId.Valor,
            Banco = datos.Datos.Banco,
            TipoDeCuenta = datos.Datos.TipoDeCuenta.ToString(),
            NumeroCifrado = _protector.Proteger(datos.Datos.Numero),
            UltimosCuatro = datos.Datos.UltimosCuatro(),
            TitularNombre = datos.Datos.Titular.Nombre,
            TitularIdentificacion = datos.Datos.Titular.Identificacion,
            TitularTerceroConfirmado = datos.TitularTerceroConfirmado,
            IdentificacionDelBecario = datos.IdentificacionDelBecario,
            RegistradoEn = datos.RegistradoEn,
            ActualizadoEn = datos.ActualizadoEn
        });
        _registro.Anotar(datos);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Solo modifica el contexto; guarda la unidad de trabajo. La fila debe haberse cargado con
    /// ObtenerParaActualizarAsync. El historial es append-only: inserta solo las entradas nuevas.
    /// </summary>
    public async Task ActualizarAsync(DatosDePagoDelBecario datos, CancellationToken ct)
    {
        var fila = _db.DatosDePago.Local.SingleOrDefault(x => x.BecarioId == datos.BecarioId.Valor)
            ?? throw new InvalidOperationException(
                "La fila no está en seguimiento: cárguela con ObtenerParaActualizarAsync antes de actualizar.");

        fila.Banco = datos.Datos.Banco;
        fila.TipoDeCuenta = datos.Datos.TipoDeCuenta.ToString();
        fila.NumeroCifrado = _protector.Proteger(datos.Datos.Numero);
        fila.UltimosCuatro = datos.Datos.UltimosCuatro();
        fila.TitularNombre = datos.Datos.Titular.Nombre;
        fila.TitularIdentificacion = datos.Datos.Titular.Identificacion;
        fila.TitularTerceroConfirmado = datos.TitularTerceroConfirmado;
        fila.IdentificacionDelBecario = datos.IdentificacionDelBecario;
        fila.ActualizadoEn = datos.ActualizadoEn;

        var existentes = await _db.DatosDePagoHistorial
            .CountAsync(h => h.BecarioId == fila.BecarioId, ct);

        foreach (var h in datos.Historial.Skip(existentes))
        {
            _db.DatosDePagoHistorial.Add(new DatosDePagoHistorialFila
            {
                Id = Guid.NewGuid(),
                BecarioId = fila.BecarioId,
                Banco = h.Datos.Banco,
                TipoDeCuenta = h.Datos.TipoDeCuenta.ToString(),
                NumeroCifrado = _protector.Proteger(h.Datos.Numero),
                UltimosCuatro = h.Datos.UltimosCuatro(),
                TitularNombre = h.Datos.Titular.Nombre,
                TitularIdentificacion = h.Datos.Titular.Identificacion,
                TitularTerceroConfirmado = h.TitularTerceroConfirmado,
                VigenteDesde = h.VigenteDesde,
                VigenteHasta = h.VigenteHasta
            });
        }

        _registro.Anotar(datos);
    }

    private async Task<DatosDePagoDelBecario> ReconstituirAsync(DatosDePagoFila fila, CancellationToken ct)
    {
        var titular = TitularDeLaCuenta.Crear(fila.TitularNombre, fila.TitularIdentificacion).Valor;
        var datos = DatosBancarios.Reconstituir(
            fila.Banco,
            Enum.Parse<TipoDeCuenta>(fila.TipoDeCuenta),
            _protector.Desproteger(fila.NumeroCifrado),
            titular);

        var anteriores = await _db.DatosDePagoHistorial.AsNoTracking()
            .Where(h => h.BecarioId == fila.BecarioId)
            .OrderBy(h => h.VigenteHasta)
            .ToListAsync(ct);

        var historial = anteriores.Select(h => new RegistroHistoricoDePago(
            DatosBancarios.Reconstituir(
                h.Banco,
                Enum.Parse<TipoDeCuenta>(h.TipoDeCuenta),
                _protector.Desproteger(h.NumeroCifrado),
                TitularDeLaCuenta.Crear(h.TitularNombre, h.TitularIdentificacion).Valor),
            h.TitularTerceroConfirmado,
            h.VigenteDesde,
            h.VigenteHasta)).ToList();

        return DatosDePagoDelBecario.Reconstituir(
            new BecarioId(fila.BecarioId),
            datos,
            fila.TitularTerceroConfirmado,
            fila.RegistradoEn,
            actualizadoEn: fila.ActualizadoEn,
            historial: historial,
            identificacionDelBecario: fila.IdentificacionDelBecario);
    }
}
