using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using MediatR;

namespace Ascenso.Desembolsos.Application.DatosDePago;

public sealed class RegistrarDatosDePagoHandler : IRequestHandler<RegistrarDatosDePago, Result<DatosDePagoDto>>
{
    private readonly IUsuarioActual _usuario;
    private readonly IDatosDePagoRepository _repositorio;
    private readonly IConsultaEstadoBeca _becas;
    private readonly IReglasDeCuentaPorBanco _reglas;
    private readonly IReloj _reloj;

    public RegistrarDatosDePagoHandler(
        IUsuarioActual usuario,
        IDatosDePagoRepository repositorio,
        IConsultaEstadoBeca becas,
        IReglasDeCuentaPorBanco reglas,
        IReloj reloj)
    {
        _usuario = usuario;
        _repositorio = repositorio;
        _becas = becas;
        _reglas = reglas;
        _reloj = reloj;
    }

    public async Task<Result<DatosDePagoDto>> Handle(RegistrarDatosDePago cmd, CancellationToken ct)
    {
        // 1. La identidad sale del token, nunca del body.
        if (_usuario.BecarioId is not { } becarioId)
            return Result.Fallo<DatosDePagoDto>(Error.AccesoDenegado);

        if (cmd.BecaId == Guid.Empty)
            return Result.Fallo<DatosDePagoDto>(Error.Validacion("Falta el campo obligatorio: beca."));

        // 2. Registro único (CA-40.3). La PK de becario_id cubre la carrera entre dos solicitudes.
        if (await _repositorio.ExisteParaBecarioAsync(becarioId, ct))
            return Result.Fallo<DatosDePagoDto>(DatosDePagoErrors.YaRegistrados());

        // 3-5. La beca existe, es del becario y su estado lo permite.
        var beca = await _becas.ObtenerAsync(new BecaId(cmd.BecaId), ct);
        if (beca is null)
            return Result.Fallo<DatosDePagoDto>(Error.NoEncontrado("La beca indicada no existe."));
        if (beca.BecarioId != becarioId)
            return Result.Fallo<DatosDePagoDto>(Error.AccesoDenegado);
        if (!beca.PermiteRegistrarDatosDePago)
            return Result.Fallo<DatosDePagoDto>(RegistroDeDatosDePagoErrors.BecaNoPermiteRegistro(beca.Estado.ToString()));

        // 6. Regla de cuenta del banco.
        var banco = cmd.Banco.Trim();
        var regla = await _reglas.ObtenerAsync(banco, ct);
        if (regla is null)
            return Result.Fallo<DatosDePagoDto>(
                Error.Validacion($"No hay reglas de cuenta configuradas para el banco {banco}."));

        // 7. Tipo de cuenta (solo por nombre; se rechazan valores numéricos como "1").
        var nombreTipo = Enum.GetNames<TipoDeCuenta>().FirstOrDefault(
            n => string.Equals(n, cmd.TipoDeCuenta?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (nombreTipo is null)
            return Result.Fallo<DatosDePagoDto>(
                Error.Validacion("El tipo de cuenta debe ser Corriente o Ahorro."));
        var tipo = Enum.Parse<TipoDeCuenta>(nombreTipo);

        // 8. Reglas del dominio.
        var titular = TitularDeLaCuenta.Crear(cmd.Titular?.Nombre, cmd.Titular?.Identificacion);
        if (titular.EsFallo)
            return Result.Fallo<DatosDePagoDto>(titular.Error);

        var datos = DatosBancarios.Crear(banco, tipo, cmd.NumeroDeCuenta, titular.Valor, regla);
        if (datos.EsFallo)
            return Result.Fallo<DatosDePagoDto>(datos.Error);

        var agregado = DatosDePagoDelBecario.Registrar(
            becarioId, _usuario.Identificacion, datos.Valor, cmd.ConfirmaTitularTercero, _reloj.Ahora);
        if (agregado.EsFallo)
            return Result.Fallo<DatosDePagoDto>(agregado.Error);

        // 9. Guardar. La unidad de trabajo (TransaccionBehavior) confirma y escribe bitácora y outbox.
        await _repositorio.AgregarAsync(agregado.Valor, ct);
        return Result.Exito(DatosDePagoMapeo.ADto(agregado.Valor));
    }
}
