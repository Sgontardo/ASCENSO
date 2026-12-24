using FluentValidation;
using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Application.Renovaciones;

public sealed class SolicitarRenovacionValidator : AbstractValidator<SolicitarRenovacion>
{
    public SolicitarRenovacionValidator()
    {
        RuleFor(x => x).Must(x => x.BecaId != Guid.Empty && x.Titular != Guid.Empty)
            .WithMessage("La beca y el titular son obligatorios.");
    }
}

public sealed class AprobarRenovacionValidator : AbstractValidator<AprobarRenovacion>
{
    public AprobarRenovacionValidator()
    {
        RuleFor(x => x).Must(x => x.BecaId != Guid.Empty && x.RenovacionId != Guid.Empty && x.Coordinador != Guid.Empty)
            .WithMessage("Faltan datos de la decisión.");
    }
}

public sealed class RechazarRenovacionValidator : AbstractValidator<RechazarRenovacion>
{
    public RechazarRenovacionValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;
        RuleFor(x => x.Motivo).NotEmpty().WithMessage("El motivo es obligatorio.");
        RuleFor(x => x).Must(x => x.BecaId != Guid.Empty && x.RenovacionId != Guid.Empty && x.Coordinador != Guid.Empty)
            .WithMessage("Faltan datos de la decisión.");
    }
}

public sealed class RegistrarVentanaDeRenovacionValidator : AbstractValidator<RegistrarVentanaDeRenovacion>
{
    public RegistrarVentanaDeRenovacionValidator()
    {
        RuleFor(x => x).Must(x => x.EventoId != Guid.Empty && x.ProgramaId != Guid.Empty && x.PeriodoAcademicoId != Guid.Empty &&
                x.Version > 0 && x.Desde != default && x.Desde < x.Hasta && PeriodoAcademico.Crear(x.Periodo).EsExito)
            .WithMessage("Ventana de renovación inválida.");
    }
}
