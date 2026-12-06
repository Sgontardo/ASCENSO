using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.Desembolsos.Application.Desembolsos;

/// <summary>HU-44 FA-1: marca un desembolso Programado como Fallido, sin modificar el desembolsado ni el comprometido.</summary>
public sealed record RegistrarFallaDeDesembolso(
    Guid DesembolsoId,
    DateOnly? Fecha,
    string? Motivo) : IComando<DesembolsoDto>
{
    public override string ToString() => nameof(RegistrarFallaDeDesembolso);
}

public sealed class RegistrarFallaDeDesembolsoValidator : AbstractValidator<RegistrarFallaDeDesembolso>
{
    public RegistrarFallaDeDesembolsoValidator() =>
        RuleFor(x => x.DesembolsoId).NotEmpty().WithMessage("Falta el campo obligatorio: desembolso.");
}

public sealed class RegistrarFallaDeDesembolsoHandler
    : IRequestHandler<RegistrarFallaDeDesembolso, Result<DesembolsoDto>>
{
    private readonly IUsuarioActual _usuario;
    private readonly ICalendarioPorDesembolsoRepository _porDesembolso;
    private readonly ICalendarioDesembolsosRepository _calendarios;
    private readonly IReloj _reloj;

    public RegistrarFallaDeDesembolsoHandler(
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

    public async Task<Result<DesembolsoDto>> Handle(RegistrarFallaDeDesembolso cmd, CancellationToken ct)
    {
        var acceso = ConfirmacionMapeo.AutorizarAdministradorFinanciero(_usuario);
        if (acceso.EsFallo)
            return Result.Fallo<DesembolsoDto>(acceso.Error);

        var desembolsoId = new DesembolsoId(cmd.DesembolsoId);
        var calendario = await _porDesembolso.ObtenerPorDesembolsoConBloqueoAsync(desembolsoId, ct);
        if (calendario is null)
            return Result.Fallo<DesembolsoDto>(Error.NoEncontrado("El desembolso no existe."));

        var motivo = MotivoDeFalla.Crear(cmd.Motivo);
        var resultado = calendario.RegistrarFalla(
            desembolsoId, motivo.EsExito ? motivo.Valor : null, cmd.Fecha ?? default, _reloj.Ahora);
        if (resultado.EsFallo)
            return Result.Fallo<DesembolsoDto>(resultado.Error);

        await _calendarios.ActualizarAsync(calendario, ct);
        return Result.Exito(ConfirmacionMapeo.ADto(resultado.Valor));
    }
}
