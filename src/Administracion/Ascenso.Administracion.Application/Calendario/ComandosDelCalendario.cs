using Ascenso.Administracion.Application.Autorizacion;
using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Domain.Calendario;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Usuarios;
using FluentValidation;
using MediatR;

namespace Ascenso.Administracion.Application.Calendario;

// Comandos de la HU-78 (docs/ddd/area-7/10-agregado-calendario-academico.md §5). Los de la Dirección llegan por la
// API; CambiarPeriodoSegunFecha y VerificarPeriodoSiguiente los lanza Hangfire cada día.

[RequierePermiso(Domain.Usuarios.Permisos.GestionarCalendario)]
public sealed record CrearPeriodoAcademico(string Codigo, DateOnly FechaInicio, DateOnly FechaFin)
    : IRequest<Result<PeriodoDto>>, IComando;

[RequierePermiso(Domain.Usuarios.Permisos.GestionarCalendario)]
public sealed record EditarPeriodoAcademico(string Codigo, DateOnly FechaInicio, DateOnly FechaFin)
    : IRequest<Result<PeriodoDto>>, IComando;

[RequierePermiso(Domain.Usuarios.Permisos.GestionarCalendario)]
public sealed record EliminarPeriodoAcademico(string Codigo) : IRequest<Result>, IComando;

/// <summary>Cambio anticipado (FA-2): exige justificación y confirmación explícita.</summary>
[RequierePermiso(Domain.Usuarios.Permisos.GestionarCalendario)]
public sealed record ActivarPeriodoAnticipadamente(string Codigo, string? Justificacion, bool Confirmado)
    : IRequest<Result<PeriodoDto>>, IComando;

public sealed record CambiarPeriodoSegunFecha : IRequest<Result<bool>>, IComando;

public sealed record VerificarPeriodoSiguiente : IRequest<Result<bool>>, IComando;

internal sealed class ValidadorDeConfirmacion : AbstractValidator<ActivarPeriodoAnticipadamente>
{
    public ValidadorDeConfirmacion()
    {
        RuleFor(c => c.Confirmado).Equal(true)
            .WithMessage("Confirme que desea marcar el periodo como actual antes de su fecha de inicio.");
        RuleFor(c => c.Justificacion).MaximumLength(500)
            .WithMessage("La justificación admite hasta 500 caracteres.");
    }
}

internal sealed class ManejadoresDelCalendario :
    IRequestHandler<CrearPeriodoAcademico, Result<PeriodoDto>>,
    IRequestHandler<EditarPeriodoAcademico, Result<PeriodoDto>>,
    IRequestHandler<EliminarPeriodoAcademico, Result>,
    IRequestHandler<ActivarPeriodoAnticipadamente, Result<PeriodoDto>>,
    IRequestHandler<CambiarPeriodoSegunFecha, Result<bool>>,
    IRequestHandler<VerificarPeriodoSiguiente, Result<bool>>
{
    private readonly ICalendarioAcademicoRepository _calendarios;
    private readonly IConsultaDeUsoDePeriodo _uso;
    private readonly IFechaDeLaFundacion _fecha;
    private readonly IReloj _reloj;

    public ManejadoresDelCalendario(
        ICalendarioAcademicoRepository calendarios, IConsultaDeUsoDePeriodo uso, IFechaDeLaFundacion fecha, IReloj reloj)
    {
        _calendarios = calendarios;
        _uso = uso;
        _fecha = fecha;
        _reloj = reloj;
    }

    public async Task<Result<PeriodoDto>> Handle(CrearPeriodoAcademico comando, CancellationToken ct)
    {
        var codigo = CodigoDePeriodo.Crear(comando.Codigo);
        if (codigo.EsFallo) return codigo.Error;
        var rango = RangoDeFechas.Crear(comando.FechaInicio, comando.FechaFin);
        if (rango.EsFallo) return rango.Error;

        var calendario = await _calendarios.ObtenerAsync(ct);
        var periodo = calendario.CrearPeriodo(codigo.Valor, rango.Valor, _fecha.Hoy, _reloj.Ahora);
        return periodo.EsExito ? PeriodoDto.Desde(periodo.Valor) : periodo.Error;
    }

    public async Task<Result<PeriodoDto>> Handle(EditarPeriodoAcademico comando, CancellationToken ct)
    {
        var codigo = CodigoDePeriodo.Crear(comando.Codigo);
        if (codigo.EsFallo) return codigo.Error;
        var rango = RangoDeFechas.Crear(comando.FechaInicio, comando.FechaFin);
        if (rango.EsFallo) return rango.Error;

        var calendario = await _calendarios.ObtenerAsync(ct);
        var resultado = calendario.EditarFechas(codigo.Valor, rango.Valor, _reloj.Ahora);
        return resultado.EsExito ? PeriodoDto.Desde(calendario.Buscar(codigo.Valor)!) : resultado.Error;
    }

    public async Task<Result> Handle(EliminarPeriodoAcademico comando, CancellationToken ct)
    {
        var codigo = CodigoDePeriodo.Crear(comando.Codigo);
        if (codigo.EsFallo) return codigo.Error;

        var calendario = await _calendarios.ObtenerAsync(ct);
        if (calendario.Buscar(codigo.Valor) is not { Estado: EstadoDePeriodo.Futuro })
            return calendario.EliminarPeriodo(codigo.Valor, estaLigado: false, _reloj.Ahora); // no existe o no es Futuro

        var ligado = await _uso.EstaLigadoAsync(codigo.Valor, ct);
        if (ligado is null)
            return ErroresDeIntegracion.UsoDePeriodoNoVerificable;

        return calendario.EliminarPeriodo(codigo.Valor, ligado.Value, _reloj.Ahora);
    }

    public async Task<Result<PeriodoDto>> Handle(ActivarPeriodoAnticipadamente comando, CancellationToken ct)
    {
        var codigo = CodigoDePeriodo.Crear(comando.Codigo);
        if (codigo.EsFallo) return codigo.Error;

        var calendario = await _calendarios.ObtenerAsync(ct);
        var resultado = calendario.ActivarAnticipadamente(codigo.Valor, comando.Justificacion, _reloj.Ahora);
        return resultado.EsExito ? PeriodoDto.Desde(calendario.Actual!) : resultado.Error;
    }

    public async Task<Result<bool>> Handle(CambiarPeriodoSegunFecha comando, CancellationToken ct)
    {
        var calendario = await _calendarios.ObtenerAsync(ct);
        return calendario.ActivarPeriodosQueInician(_fecha.Hoy, _reloj.Ahora);
    }

    public async Task<Result<bool>> Handle(VerificarPeriodoSiguiente comando, CancellationToken ct)
    {
        var calendario = await _calendarios.ObtenerAsync(ct);
        return calendario.VerificarPeriodoSiguiente(_fecha.Hoy, _reloj.Ahora);
    }
}

/// <summary>Errores de integración con otras áreas.</summary>
public static class ErroresDeIntegracion
{
    public static readonly Error UsoDePeriodoNoVerificable = new("Integracion.UsoDePeriodoNoVerificable",
        "No se pudo verificar con las otras áreas si el periodo está en uso; inténtelo más tarde.");
}
