using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.Desembolsos.Application.Desembolsos;

/// <summary>HU-44: marca un desembolso Pagado como Devuelto y publica <see cref="DesembolsoDevuelto"/> por outbox.</summary>
public sealed record RegistrarDevolucion(
    Guid DesembolsoId,
    DateOnly? Fecha,
    decimal? MontoDevuelto,
    string? Moneda,
    string? Motivo,
    string? Referencia) : IComando<DesembolsoDto>
{
    public override string ToString() => nameof(RegistrarDevolucion);
}

public sealed class RegistrarDevolucionValidator : AbstractValidator<RegistrarDevolucion>
{
    public RegistrarDevolucionValidator() =>
        RuleFor(x => x.DesembolsoId).NotEmpty().WithMessage("Falta el campo obligatorio: desembolso.");
}

public sealed class RegistrarDevolucionHandler
    : IRequestHandler<RegistrarDevolucion, Result<DesembolsoDto>>
{
    private readonly IUsuarioActual _usuario;
    private readonly ICalendarioPorDesembolsoRepository _porDesembolso;
    private readonly ICalendarioDesembolsosRepository _calendarios;
    private readonly IReloj _reloj;

    public RegistrarDevolucionHandler(
        IUsuarioActual usuario,
        ICalendarioPorDesembolsoRepository porDesembolso,
        ICalendarioDesembolsosRepository calendarios,
        IReloj reloj)
    {
        _usuario = usuario;
        _porDesembolso = porDesembolso;
        _calendarios = calendarios;
        _reloj = reloj;
    }

    public async Task<Result<DesembolsoDto>> Handle(RegistrarDevolucion cmd, CancellationToken ct)
    {
        var acceso = ConfirmacionMapeo.AutorizarAdministradorFinanciero(_usuario);
        if (acceso.EsFallo)
            return Result.Fallo<DesembolsoDto>(acceso.Error);

        var desembolsoId = new DesembolsoId(cmd.DesembolsoId);
        var calendario = await _porDesembolso.ObtenerPorDesembolsoConBloqueoAsync(desembolsoId, ct);
        if (calendario is null)
            return Result.Fallo<DesembolsoDto>(Error.NoEncontrado("El desembolso no existe."));

        var moneda = string.IsNullOrWhiteSpace(cmd.Moneda)
            ? calendario.MontoAprobadoDelPeriodo.Moneda
            : cmd.Moneda;

        var importe = cmd.MontoDevuelto is > 0m ? cmd.MontoDevuelto.Value : 0m;
        var dinero = Dinero.Crear(importe, moneda);
        if (dinero.EsFallo)
            return Result.Fallo<DesembolsoDto>(dinero.Error);

        var motivo = MotivoDeDevolucion.Crear(cmd.Motivo);
        var resultado = calendario.RegistrarDevolucion(
            desembolsoId,
            dinero.Valor,
            motivo.EsExito ? motivo.Valor : null,
            cmd.Referencia,
            cmd.Fecha ?? default,
            _reloj.Ahora);
        if (resultado.EsFallo)
            return Result.Fallo<DesembolsoDto>(resultado.Error);

        await _calendarios.ActualizarAsync(calendario, ct);
        return Result.Exito(ConfirmacionMapeo.ADto(resultado.Valor));
    }
}
