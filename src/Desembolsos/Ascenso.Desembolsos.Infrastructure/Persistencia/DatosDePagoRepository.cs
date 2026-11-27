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

    public async Task<DatosDePagoDelBecario?> ObtenerPorBecarioAsync(BecarioId becarioId, CancellationToken ct)
    {
        var fila = await _db.DatosDePago.AsNoTracking()
            .SingleOrDefaultAsync(x => x.BecarioId == becarioId.Valor, ct);
        if (fila is null)
            return null;

        var titular = TitularDeLaCuenta.Crear(fila.TitularNombre, fila.TitularIdentificacion).Valor;
        var datos = DatosBancarios.Reconstituir(
            fila.Banco,
            Enum.Parse<TipoDeCuenta>(fila.TipoDeCuenta),
            _protector.Desproteger(fila.NumeroCifrado),
            titular);

        return DatosDePagoDelBecario.Reconstituir(
            becarioId, datos, fila.TitularTerceroConfirmado, fila.RegistradoEn);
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
            RegistradoEn = datos.RegistradoEn
        });
        _registro.Anotar(datos);
        return Task.CompletedTask;
    }
}
