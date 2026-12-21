using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using FluentValidation;
using MediatR;

namespace Ascenso.Programas.Application.Programas.Configurar;

/// <summary>
/// HU-27 FA-1: el Coordinador responsable guarda la configuración sin enviarla.
/// Solo se valida el formato y la elegibilidad; la completitud se exige al enviar.
/// </summary>
[RequiereTipoDeUsuario(TiposDeUsuario.Coordinador)]
[RequierePermiso(PermisosDeProgramas.ConfigurarProgramas)]
public sealed record GuardarConfiguracionDelProgramaCommand(
    Guid ProgramaId,
    IReadOnlyList<UniversidadElegibleDto> Universidades,
    IReadOnlyList<CondicionDePermanenciaDto> Condiciones,
    ReglasDeRenovacionDto? Renovacion,
    PlazosDelProgramaDto? Plazos,
    string? TextoDelCompromiso) : IRequest<Result>, ICommand, IOperacionDelPrograma;

/// <summary>
/// Orquesta el guardado: elegibilidad (puerto) → Value Objects → agregado → publica ConfiguracionDeProgramaGuardada
/// (la bitácora la escribe su manejador, en la misma transacción). Sin reglas de negocio propias.
/// </summary>
public sealed class GuardarConfiguracionDelProgramaHandler : IRequestHandler<GuardarConfiguracionDelProgramaCommand, Result>
{
    private readonly IProgramaRepository _programas;
    private readonly IUniversidadesElegiblesReader _universidades;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public GuardarConfiguracionDelProgramaHandler(
        IProgramaRepository programas,
        IUniversidadesElegiblesReader universidades,
        IUsuarioActual actual,
        IReloj reloj,
        IPublisher publisher)
    {
        _programas = programas;
        _universidades = universidades;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result> Handle(GuardarConfiguracionDelProgramaCommand cmd, CancellationToken ct)
    {
        var programa = await _programas.ObtenerPorIdAsync(cmd.ProgramaId, ct);
        if (programa is null)
            return Result.Failure(ProgramaErrors.NoEncontrado);

        var borrador = ConfiguracionMapper.ABorrador(cmd);
        if (borrador.EsFallo)
            return Result.Failure(borrador.Error);

        // CA-27.2 / CA-27.3: el servidor vuelve a verificar, aunque la interfaz solo ofrezca elegibles.
        var catalogo = ConfiguracionMapper.Vista(await _universidades.ObtenerAsync(ct));
        var noElegibles = ConfiguracionMapper.VerificarElegibilidad(borrador.Valor.Universidades, catalogo);
        if (noElegibles.Count > 0)
            return Result.Failure(noElegibles[0].Error);

        var configuracion = ConfiguracionDelPrograma.Crear(borrador.Valor, programa.ExigeCompromiso);
        if (configuracion.EsFallo)
            return Result.Failure(configuracion.Error);

        var guardado = programa.GuardarConfiguracion(configuracion.Valor, _actual.UsuarioId, _reloj.Ahora);
        if (guardado.EsFallo)
            return guardado;

        // RN-03: ConfiguracionDeProgramaGuardada → bitácora, dentro de TransaccionBehavior.
        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, programa,
            "Guardado de la configuración del programa por el Coordinador responsable (HU-27).", ct);

        return Result.Success();
    }
}

/// <summary>Validación de formato (FluentValidation). Acumula todos los errores en una respuesta.</summary>
public sealed class GuardarConfiguracionDelProgramaValidator : AbstractValidator<GuardarConfiguracionDelProgramaCommand>
{
    public GuardarConfiguracionDelProgramaValidator()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("El programa es obligatorio.");

        RuleFor(c => c.Universidades).NotNull().WithMessage("La lista de universidades es obligatoria (puede estar vacía).");
        RuleForEach(c => c.Universidades).ChildRules(u =>
        {
            u.RuleFor(x => x.UniversidadId).NotEmpty().WithMessage("La universidad es obligatoria.");
            u.RuleFor(x => x.CarreraIds).NotNull().WithMessage("La lista de carreras es obligatoria (puede estar vacía).");
        }).When(c => c.Universidades is not null);

        RuleFor(c => c.Condiciones).NotNull().WithMessage("La lista de condiciones es obligatoria (puede estar vacía).");
        RuleForEach(c => c.Condiciones).ChildRules(cond =>
        {
            cond.RuleFor(x => x.Nombre)
                .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length is >= 3 and <= 100)
                .WithMessage("El nombre de la condición debe tener entre 3 y 100 caracteres.");
            cond.RuleFor(x => x.TipoDeDato).IsInEnum().WithMessage("Tipo de dato no válido.");
            cond.RuleFor(x => x.Consecuencia).IsInEnum().When(x => x.Consecuencia is not null)
                .WithMessage("Consecuencia no válida.");
        }).When(c => c.Condiciones is not null);

        RuleFor(c => c.Plazos!).ChildRules(p =>
        {
            p.RuleFor(x => x.DiasParaResponderOferta).GreaterThanOrEqualTo(0).When(x => x.DiasParaResponderOferta is not null);
            p.RuleFor(x => x.DiasParaEntregarCompromiso).GreaterThanOrEqualTo(0).When(x => x.DiasParaEntregarCompromiso is not null);
            p.RuleFor(x => x.DuracionMaximaDePausaEnDias).GreaterThanOrEqualTo(0).When(x => x.DuracionMaximaDePausaEnDias is not null);
            p.RuleFor(x => x.DiasParaReporteAcademico).GreaterThanOrEqualTo(0).When(x => x.DiasParaReporteAcademico is not null);
            p.RuleFor(x => x.DiasDeAntelacionDeRecordatorios).GreaterThanOrEqualTo(0).When(x => x.DiasDeAntelacionDeRecordatorios is not null);
        }).When(c => c.Plazos is not null);

        RuleFor(c => c.TextoDelCompromiso)
            .MaximumLength(ConfiguracionDelPrograma.LargoMaximoDelTextoDelCompromiso)
            .WithMessage("El texto de las obligaciones no puede superar 10.000 caracteres.");
    }
}
