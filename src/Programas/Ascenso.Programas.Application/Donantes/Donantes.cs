using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Domain.Donantes;
using Ascenso.Programas.Domain.Shared;
using FluentValidation;
using MediatR;

namespace Ascenso.Programas.Application.Donantes;

// ── Puerto (repositorio del agregado Donante) ──────────────────────────────────

/// <summary>HU-29: repositorio del agregado <see cref="Donante"/>. Métodos con nombres del negocio.</summary>
public interface IDonanteRepository
{
    Task AgregarAsync(Donante donante, CancellationToken ct = default);
    Task<Donante?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Busca por la identificación normalizada (<see cref="IdentificacionFiscal.Normalizada"/>), CA-29.1.</summary>
    Task<Donante?> ObtenerPorIdentificacionAsync(string identificacionNormalizada, CancellationToken ct = default);

    /// <summary>Busca por nombre o identificación (FA-2). Sin texto, devuelve todos.</summary>
    Task<IReadOnlyList<Donante>> BuscarAsync(string? texto, CancellationToken ct = default);
}

// ── DTO ─────────────────────────────────────────────────────────────────────────

public sealed record ContactoDto(string Persona, string Correo, string Telefono)
{
    public static ContactoDto Desde(ContactoDelDonante c) => new(c.Persona, c.Correo, c.Telefono);
}

/// <summary>Detalle completo de un donante (solo para Finanzas o Dirección).</summary>
public sealed record DonanteDetalleDto(
    Guid Id, string Nombre, TipoDeDonante Tipo, string Identificacion, ContactoDto Contacto, EstadoDonante Estado, DateTimeOffset RegistradoEn)
{
    public static DonanteDetalleDto Desde(Donante d)
        => new(d.Id, d.Nombre.Valor, d.Tipo, d.Identificacion.Valor, ContactoDto.Desde(d.Contacto), d.Estado, d.RegistradoEn);
}

/// <summary>Fila de búsqueda: la identificación va enmascarada.</summary>
public sealed record DonanteResumenDto(Guid Id, string Nombre, TipoDeDonante Tipo, string IdentificacionEnmascarada, EstadoDonante Estado);

internal static class MapeoDeContacto
{
    public static Result<ContactoDelDonante> AContacto(ContactoDto? dto)
        => ContactoDelDonante.Crear(dto?.Persona, dto?.Correo, dto?.Telefono);
}

// ── Registrar (CA-29.1, FA-1) ───────────────────────────────────────────────────

[RequiereTipoDeUsuario(TiposDeUsuario.AdministradorFinanciero, TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RegistrarDonantesYAportes)]
public sealed record RegistrarDonanteCommand(string Nombre, TipoDeDonante Tipo, string Identificacion, ContactoDto Contacto)
    : IRequest<Result<DonanteDetalleDto>>, ICommand;

public sealed class RegistrarDonanteHandler : IRequestHandler<RegistrarDonanteCommand, Result<DonanteDetalleDto>>
{
    private readonly IDonanteRepository _donantes;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public RegistrarDonanteHandler(IDonanteRepository donantes, IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _donantes = donantes;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result<DonanteDetalleDto>> Handle(RegistrarDonanteCommand cmd, CancellationToken ct)
    {
        var nombre = NombreODenominacion.Crear(cmd.Nombre);
        if (nombre.EsFallo) return Result.Failure<DonanteDetalleDto>(nombre.Error);

        var identificacion = IdentificacionFiscal.Crear(cmd.Tipo, cmd.Identificacion);
        if (identificacion.EsFallo) return Result.Failure<DonanteDetalleDto>(identificacion.Error);

        var contacto = MapeoDeContacto.AContacto(cmd.Contacto);
        if (contacto.EsFallo) return Result.Failure<DonanteDetalleDto>(contacto.Error);

        // CA-29.1 / FA-1: identificación única; se ofrece abrir el existente.
        var existente = await _donantes.ObtenerPorIdentificacionAsync(identificacion.Valor.Normalizada, ct);
        if (existente is not null)
            return Result.Failure<DonanteDetalleDto>(DonanteErrors.IdentificacionDuplicada(existente.Id));

        var donante = Donante.Registrar(nombre.Valor, cmd.Tipo, identificacion.Valor, contacto.Valor, _reloj.Ahora);
        if (donante.EsFallo) return Result.Failure<DonanteDetalleDto>(donante.Error);

        await _donantes.AgregarAsync(donante.Valor, ct);
        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, donante.Valor, "Registro de donante (HU-29).", ct);
        return Result.Success(DonanteDetalleDto.Desde(donante.Valor));
    }
}

public sealed class RegistrarDonanteValidator : AbstractValidator<RegistrarDonanteCommand>
{
    public RegistrarDonanteValidator()
    {
        RuleFor(c => c.Nombre).NotEmpty().WithMessage("El nombre o razón social es obligatorio.");
        RuleFor(c => c.Tipo).IsInEnum().WithMessage("El tipo de donante debe ser empresa, egresado o persona.");
        RuleFor(c => c.Identificacion).NotEmpty().WithMessage("La identificación fiscal es obligatoria.");
        RuleFor(c => c.Contacto).NotNull().WithMessage("El contacto es obligatorio.");
        RuleFor(c => c.Contacto).SetValidator(new ContactoValidator()).When(c => c.Contacto is not null);
    }
}

internal sealed class ContactoValidator : AbstractValidator<ContactoDto>
{
    public ContactoValidator()
    {
        RuleFor(c => c.Persona).NotEmpty().WithMessage("La persona de contacto es obligatoria.");
        RuleFor(c => c.Correo).NotEmpty().WithMessage("El correo de contacto es obligatorio.");
        RuleFor(c => c.Telefono).NotEmpty().WithMessage("El teléfono de contacto es obligatorio.");
    }
}

// ── Actualizar contacto (FA-6) ──────────────────────────────────────────────────

[RequiereTipoDeUsuario(TiposDeUsuario.AdministradorFinanciero, TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RegistrarDonantesYAportes)]
public sealed record ActualizarContactoDelDonanteCommand(Guid DonanteId, ContactoDto Contacto) : IRequest<Result>, ICommand;

public sealed class ActualizarContactoDelDonanteHandler : IRequestHandler<ActualizarContactoDelDonanteCommand, Result>
{
    private readonly IDonanteRepository _donantes;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public ActualizarContactoDelDonanteHandler(IDonanteRepository donantes, IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _donantes = donantes;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result> Handle(ActualizarContactoDelDonanteCommand cmd, CancellationToken ct)
    {
        var donante = await _donantes.ObtenerPorIdAsync(cmd.DonanteId, ct);
        if (donante is null) return Result.Failure(DonanteErrors.NoEncontrado);

        var contacto = MapeoDeContacto.AContacto(cmd.Contacto);
        if (contacto.EsFallo) return Result.Failure(contacto.Error);

        var r = donante.ActualizarContacto(contacto.Valor, _reloj.Ahora);
        if (r.EsFallo) return r;

        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, donante, "Actualización del contacto del donante (HU-29 FA-6).", ct);
        return Result.Success();
    }
}

public sealed class ActualizarContactoDelDonanteValidator : AbstractValidator<ActualizarContactoDelDonanteCommand>
{
    public ActualizarContactoDelDonanteValidator()
    {
        RuleFor(c => c.DonanteId).NotEmpty().WithMessage("El donante es obligatorio.");
        RuleFor(c => c.Contacto).NotNull().WithMessage("El contacto es obligatorio.");
        RuleFor(c => c.Contacto).SetValidator(new ContactoValidator()).When(c => c.Contacto is not null);
    }
}

// ── Desactivar (FA-5) ───────────────────────────────────────────────────────────

[RequiereTipoDeUsuario(TiposDeUsuario.AdministradorFinanciero, TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RegistrarDonantesYAportes)]
public sealed record DesactivarDonanteCommand(Guid DonanteId) : IRequest<Result>, ICommand;

public sealed class DesactivarDonanteHandler : IRequestHandler<DesactivarDonanteCommand, Result>
{
    private readonly IDonanteRepository _donantes;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public DesactivarDonanteHandler(IDonanteRepository donantes, IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _donantes = donantes;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result> Handle(DesactivarDonanteCommand cmd, CancellationToken ct)
    {
        var donante = await _donantes.ObtenerPorIdAsync(cmd.DonanteId, ct);
        if (donante is null) return Result.Failure(DonanteErrors.NoEncontrado);

        var r = donante.Desactivar(_reloj.Ahora);
        if (r.EsFallo) return r;

        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, donante, "Desactivación del donante (HU-29 FA-5).", ct);
        return Result.Success();
    }
}

// ── Consultas ───────────────────────────────────────────────────────────────────

[RequiereTipoDeUsuario(TiposDeUsuario.AdministradorFinanciero, TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RegistrarDonantesYAportes)]
public sealed record BuscarDonantesQuery(string? Texto) : IRequest<Result<IReadOnlyList<DonanteResumenDto>>>;

public sealed class BuscarDonantesHandler : IRequestHandler<BuscarDonantesQuery, Result<IReadOnlyList<DonanteResumenDto>>>
{
    private readonly IDonanteRepository _donantes;

    public BuscarDonantesHandler(IDonanteRepository donantes) => _donantes = donantes;

    public async Task<Result<IReadOnlyList<DonanteResumenDto>>> Handle(BuscarDonantesQuery query, CancellationToken ct)
    {
        IReadOnlyList<DonanteResumenDto> resultado = (await _donantes.BuscarAsync(query.Texto, ct))
            .Select(d => new DonanteResumenDto(d.Id, d.Nombre.Valor, d.Tipo, d.Identificacion.Enmascarada, d.Estado))
            .ToList();
        return Result.Success(resultado);
    }
}

[RequiereTipoDeUsuario(TiposDeUsuario.AdministradorFinanciero, TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RegistrarDonantesYAportes)]
public sealed record ObtenerDonanteQuery(Guid DonanteId) : IRequest<Result<DonanteDetalleDto>>;

public sealed class ObtenerDonanteHandler : IRequestHandler<ObtenerDonanteQuery, Result<DonanteDetalleDto>>
{
    private readonly IDonanteRepository _donantes;

    public ObtenerDonanteHandler(IDonanteRepository donantes) => _donantes = donantes;

    public async Task<Result<DonanteDetalleDto>> Handle(ObtenerDonanteQuery query, CancellationToken ct)
    {
        var donante = await _donantes.ObtenerPorIdAsync(query.DonanteId, ct);
        return donante is null
            ? Result.Failure<DonanteDetalleDto>(DonanteErrors.NoEncontrado)
            : Result.Success(DonanteDetalleDto.Desde(donante));
    }
}
