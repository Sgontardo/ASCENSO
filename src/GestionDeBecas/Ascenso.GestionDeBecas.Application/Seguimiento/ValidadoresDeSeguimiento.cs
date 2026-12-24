using FluentValidation;
using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Application.Seguimiento;

public sealed class ProcesarPeriodoDeReporteAbiertoValidator : AbstractValidator<ProcesarPeriodoDeReporteAbierto>
{
    public ProcesarPeriodoDeReporteAbiertoValidator()
    {
        RuleFor(x => x).Must(x => x.EventoId != Guid.Empty && x.PeriodoAcademicoId != Guid.Empty &&
                x.ProgramaId != Guid.Empty && x.FechaLimiteDeEntrega != default && PeriodoAcademico.Crear(x.Periodo).EsExito)
            .WithMessage("Apertura inválida.");
    }
}

public sealed class ObtenerFormularioValidator : AbstractValidator<ObtenerFormulario>
{
    public ObtenerFormularioValidator(IUsuarioActual usuario)
    {
        RuleFor(x => x).Must(x => usuario.PersonaId == Guid.Empty || PeriodoAcademico.Crear(x.Periodo).EsExito)
            .WithMessage("Periodo inválido.");
    }
}

public sealed class ObtenerMiPermanenciaValidator : AbstractValidator<ObtenerMiPermanencia>
{
    public ObtenerMiPermanenciaValidator(IUsuarioActual usuario)
    {
        RuleFor(x => x).Must(x => usuario.PersonaId == Guid.Empty || PeriodoAcademico.Crear(x.Periodo).EsExito)
            .WithMessage("Periodo inválido.");
    }
}

public sealed class EntregarReporteAcademicoValidator : AbstractValidator<EntregarReporteAcademico>
{
    public EntregarReporteAcademicoValidator(IUsuarioActual usuario)
    {
        RuleFor(x => x).Must(x => usuario.PersonaId == Guid.Empty || PeriodoAcademico.Crear(x.Periodo).EsExito)
            .WithMessage("Periodo inválido.");
    }
}

public sealed class AjustarConsecuenciaValidator : AbstractValidator<AjustarConsecuencia>
{
    public AjustarConsecuenciaValidator()
    {
        RuleFor(x => x).Must(x => x.Datos.Nueva != null)
            .WithMessage("Indique la nueva consecuencia.");
    }
}
