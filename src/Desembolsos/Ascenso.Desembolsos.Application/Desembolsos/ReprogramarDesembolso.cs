using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.Desembolsos.Application.Desembolsos;

/// <summary>
/// HU-44: resuelve un desembolso Fallido o Devuelto leyendo el estado de la beca desde la réplica <c>becas_para_pagos</c>
/// (con respaldo <see cref="IBecaOtorgadaPort"/>). No consulta Seguimiento en vivo porque reprogramar no mueve dinero.
/// </summary>
public sealed record ReprogramarDesembolso(
    Guid DesembolsoId,
    DateOnly? NuevaFecha,
    string? DestinatarioTipo = null,
    Guid? DestinatarioId = null) : IComando<ReprogramacionDeDesembolsoDto>
{
    public override string ToString() => nameof(ReprogramarDesembolso);
}

public sealed class ReprogramarDesembolsoValidator : AbstractValidator<ReprogramarDesembolso>
{
    public ReprogramarDesembolsoValidator() =>
        RuleFor(x => x.DesembolsoId).NotEmpty().WithMessage("Falta el campo obligatorio: desembolso.");
}

public sealed class ReprogramarDesembolsoHandler
    : IRequestHandler<ReprogramarDesembolso, Result<ReprogramacionDeDesembolsoDto>>
{
    private readonly IUsuarioActual _usuario;
    private readonly ICalendarioPorDesembolsoRepository _porDesembolso;
    private readonly ICalendarioDesembolsosRepository _calendarios;
    private readonly IBecasParaPagosRepository _becas;
    private readonly IBecaOtorgadaPort _respaldo;
    private readonly IReloj _reloj;

    public ReprogramarDesembolsoHandler(
        IUsuarioActual usuario,
        ICalendarioPorDesembolsoRepository porDesembolso,
        ICalendarioDesembolsosRepository calendarios,
        IBecasParaPagosRepository becas,
        IBecaOtorgadaPort respaldo,
        IReloj reloj)
    {
        _usuario = usuario;
        _porDesembolso = porDesembolso;
        _calendarios = calendarios;
        _becas = becas;
        _respaldo = respaldo;
        _reloj = reloj;
    }

    public async Task<Result<ReprogramacionDeDesembolsoDto>> Handle(ReprogramarDesembolso cmd, CancellationToken ct)
    {
        var acceso = ConfirmacionMapeo.AutorizarAdministradorFinanciero(_usuario);
        if (acceso.EsFallo)
            return Fallo(acceso.Error);

        var desembolsoId = new DesembolsoId(cmd.DesembolsoId);

        // Lectura sin bloqueo antes de ir a la réplica / respaldo HTTP: nunca se retiene un FOR UPDATE en red.
        var vista = await _porDesembolso.ObtenerPorDesembolsoAsync(desembolsoId, ct);
        if (vista is null)
            return Fallo(Error.NoEncontrado("El desembolso no existe."));

        var beca = await _becas.ObtenerAsync(vista.BecaId, ct) ?? await _respaldo.ObtenerAsync(vista.BecaId, ct);
        if (beca is null)
            return Fallo(Error.NoEncontrado("La beca asociada al desembolso no existe."));

        var destinatario = ResolverDestinatarioOpcional(cmd.DestinatarioTipo, cmd.DestinatarioId, beca);
        if (destinatario.EsFallo)
            return Fallo(destinatario.Error);

        var calendario = await _porDesembolso.ObtenerPorDesembolsoConBloqueoAsync(desembolsoId, ct);
        if (calendario is null)
            return Fallo(Error.NoEncontrado("El desembolso no existe."));

        var estadoBeca = new EstadoBecaParaPagos(beca.BecaId, beca.Estado.ACalendario());
        var resultado = calendario.Reprogramar(
            desembolsoId, cmd.NuevaFecha ?? default, destinatario.Valor, estadoBeca, _reloj.Ahora);
        if (resultado.EsFallo)
            return Fallo(resultado.Error);

        await _calendarios.ActualizarAsync(calendario, ct);

        return Result.Exito(new ReprogramacionDeDesembolsoDto(
            ConfirmacionMapeo.ADto(resultado.Valor.Origen),
            resultado.Valor.Nuevo is { } nuevo ? ConfirmacionMapeo.ADto(nuevo) : null,
            resultado.Valor.FueCancelado));
    }

    private static Result<Destinatario?> ResolverDestinatarioOpcional(
        string? tipo, Guid? destinatarioId, BecaParaPagos beca)
    {
        if (string.IsNullOrWhiteSpace(tipo))
            return Result.Exito<Destinatario?>(null);

        if (!Enum.TryParse<TipoDeDestinatario>(tipo.Trim(), ignoreCase: true, out var parseado)
            || !Enum.IsDefined(parseado))
            return Result.Fallo<Destinatario?>(Error.Validacion("El tipo de destinatario no es válido."));

        if (parseado == TipoDeDestinatario.Becario)
        {
            if (destinatarioId is { } b && b != Guid.Empty && b != beca.BecarioId.Valor)
                return Result.Fallo<Destinatario?>(Error.Validacion("El destinatario becario no corresponde a la beca."));
            return Result.Exito<Destinatario?>(Destinatario.ParaBecario(beca.BecarioId));
        }

        if (beca.UniversidadId is not { } universidad)
            return Result.Fallo<Destinatario?>(PlanificacionErrors.SinUniversidadAliada);
        if (destinatarioId is { } u && u != Guid.Empty && u != universidad.Valor)
            return Result.Fallo<Destinatario?>(Error.Validacion("La universidad aliada destinataria no corresponde a la beca."));

        return Result.Exito<Destinatario?>(Destinatario.ParaUniversidad(universidad));
    }

    private static Result<ReprogramacionDeDesembolsoDto> Fallo(Error error) =>
        Result.Fallo<ReprogramacionDeDesembolsoDto>(error);
}
