using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades;
using FluentValidation;
using MediatR;

namespace Ascenso.Programas.Application.Universidades;

// ── Registrar (HU-30 pasos 1–7, CA-30.1, CA-30.2, CA-30.3, CA-30.5, FA-1, FA-2) ──

[RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RegistrarConvenios)]
public sealed record RegistrarUniversidadAliadaCommand(
    string Nombre,
    string Identificacion,
    ConvenioDto Convenio,
    DocumentoDto Documento,
    IReadOnlyList<CarreraConCostoDto> Carreras,
    ContactoDesignadoDto Contacto,
    DatosBancariosDto DatosBancarios,
    IntegracionAcademicaDto? Integracion) : IRequest<Result<UniversidadDetalleDto>>, ICommand;

public sealed class RegistrarUniversidadAliadaHandler : IRequestHandler<RegistrarUniversidadAliadaCommand, Result<UniversidadDetalleDto>>
{
    private readonly IUniversidadAliadaRepository _universidades;
    private readonly IAlmacenDeDocumentos _almacen;
    private readonly IPeriodoAcademicoReader _periodos;
    private readonly ICompensaciones _compensaciones;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public RegistrarUniversidadAliadaHandler(IUniversidadAliadaRepository universidades, IAlmacenDeDocumentos almacen,
        IPeriodoAcademicoReader periodos, ICompensaciones compensaciones, IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _universidades = universidades;
        _almacen = almacen;
        _periodos = periodos;
        _compensaciones = compensaciones;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result<UniversidadDetalleDto>> Handle(RegistrarUniversidadAliadaCommand cmd, CancellationToken ct)
    {
        // 1. Todo lo que se puede validar sin efectos (FA-2), antes de guardar el documento.
        var nombre = NombreDeUniversidad.Crear(cmd.Nombre);
        if (nombre.EsFallo) return Fallo(nombre.Error);
        var identificacion = IdentificacionLegal.Crear(cmd.Identificacion);
        if (identificacion.EsFallo) return Fallo(identificacion.Error);
        var convenio = MapeoDeUniversidad.AConvenio(cmd.Convenio);
        if (convenio.EsFallo) return Fallo(convenio.Error);
        var documentoValido = MapeoDeUniversidad.ValidarDocumento(cmd.Documento);
        if (documentoValido.EsFallo) return Fallo(documentoValido.Error);
        if (cmd.Carreras is not { Count: > 0 }) return Fallo(ConvenioErrors.SinCarreras);                 // CA-30.3

        var carreras = new List<CarreraConCosto>();
        foreach (var dto in cmd.Carreras)
        {
            var carrera = MapeoDeUniversidad.ACarrera(dto);
            if (carrera.EsFallo) return Fallo(carrera.Error);
            carreras.Add(carrera.Valor);
        }

        var contacto = MapeoDeUniversidad.AContacto(cmd.Contacto);
        if (contacto.EsFallo) return Fallo(contacto.Error);
        var banco = MapeoDeUniversidad.ADatosBancarios(cmd.DatosBancarios);
        if (banco.EsFallo) return Fallo(banco.Error);
        var integracion = MapeoDeUniversidad.AIntegracion(cmd.Integracion);
        if (integracion.EsFallo) return Fallo(integracion.Error);

        // 2. Precondición: existe el periodo académico de cada costo.
        foreach (var periodo in carreras.Select(c => c.PeriodoAcademicoId).Distinct())
            if (!await _periodos.ExisteAsync(periodo, ct))
                return Fallo(ProgramaErrors.PeriodoInexistente);

        // 3. CA-30.2 / FA-1: identificación única; se ofrece abrir la existente.
        var existente = await _universidades.ObtenerPorIdentificacionAsync(identificacion.Valor.Normalizada, ct);
        if (existente is not null)
            return Fallo(UniversidadErrors.IdentificacionDuplicada(existente.Id));

        // 4. CA-30.5: el documento se guarda en Firebase antes de registrar.
        var documento = await _almacen.GuardarAsync(cmd.Documento.Contenido,
            $"convenios/{identificacion.Valor.Normalizada}/{Guid.NewGuid():N}.pdf", cmd.Documento.TipoMime, ct);

        var universidad = UniversidadAliada.Registrar(new NuevaUniversidad(
            nombre.Valor, identificacion.Valor,
            new NuevoConvenio(convenio.Valor.Resumen, documento, convenio.Valor.Vigencia),
            carreras, contacto.Valor, banco.Valor, integracion.Valor), _reloj.Ahora);
        if (universidad.EsFallo)
        {
            await _almacen.EliminarAsync(documento.Ruta, ct);
            return Fallo(universidad.Error);
        }

        // Si la transacción no se confirma (RIF repetido en paralelo, concurrencia), el documento se borra.
        _compensaciones.Agregar(token => _almacen.EliminarAsync(documento.Ruta, token));

        await _universidades.AgregarAsync(universidad.Valor, ct);
        var detalle = UniversidadDetalleDto.Desde(universidad.Valor, FechaDeCaracas.De(_reloj.Ahora));
        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, universidad.Valor,
            "Registro de universidad aliada y su convenio (HU-30).", ct);
        return Result.Success(detalle);
    }

    private static Result<UniversidadDetalleDto> Fallo(Error error) => Result.Failure<UniversidadDetalleDto>(error);
}

public sealed class RegistrarUniversidadAliadaValidator : AbstractValidator<RegistrarUniversidadAliadaCommand>
{
    public RegistrarUniversidadAliadaValidator()
    {
        RuleFor(c => c.Nombre).NotEmpty().WithMessage("El nombre de la universidad es obligatorio.");
        RuleFor(c => c.Identificacion).NotEmpty().WithMessage("La identificación legal (RIF) es obligatoria.");
        RuleFor(c => c.Convenio).NotNull().WithMessage("Los términos y las fechas del convenio son obligatorios.");
        RuleFor(c => c.Documento).NotNull().WithMessage("El documento del convenio en PDF es obligatorio.");
        RuleFor(c => c.Contacto).NotNull().WithMessage("El contacto designado es obligatorio.");
        RuleFor(c => c.DatosBancarios).NotNull().WithMessage("Los datos bancarios de la universidad son obligatorios.");
    }
}

// ── Renovar convenio (FA-3) ─────────────────────────────────────────────────────

[RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RegistrarConvenios)]
public sealed record RenovarConvenioCommand(Guid UniversidadId, ConvenioDto Convenio, DocumentoDto Documento)
    : IRequest<Result<UniversidadDetalleDto>>, ICommand;

public sealed class RenovarConvenioHandler : IRequestHandler<RenovarConvenioCommand, Result<UniversidadDetalleDto>>
{
    private readonly IUniversidadAliadaRepository _universidades;
    private readonly IAlmacenDeDocumentos _almacen;
    private readonly ICompensaciones _compensaciones;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public RenovarConvenioHandler(IUniversidadAliadaRepository universidades, IAlmacenDeDocumentos almacen,
        ICompensaciones compensaciones, IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _universidades = universidades;
        _almacen = almacen;
        _compensaciones = compensaciones;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result<UniversidadDetalleDto>> Handle(RenovarConvenioCommand cmd, CancellationToken ct)
    {
        var convenio = MapeoDeUniversidad.AConvenio(cmd.Convenio);
        if (convenio.EsFallo) return Result.Failure<UniversidadDetalleDto>(convenio.Error);
        var documentoValido = MapeoDeUniversidad.ValidarDocumento(cmd.Documento);
        if (documentoValido.EsFallo) return Result.Failure<UniversidadDetalleDto>(documentoValido.Error);

        var universidad = await _universidades.ObtenerPorIdAsync(cmd.UniversidadId, ct);
        if (universidad is null) return Result.Failure<UniversidadDetalleDto>(UniversidadErrors.NoEncontrada);

        var documento = await _almacen.GuardarAsync(cmd.Documento.Contenido,
            $"convenios/{universidad.Identificacion.Normalizada}/{Guid.NewGuid():N}.pdf", cmd.Documento.TipoMime, ct);

        var renovado = universidad.RenovarConvenio(new NuevoConvenio(convenio.Valor.Resumen, documento, convenio.Valor.Vigencia), _reloj.Ahora);
        if (renovado.EsFallo)
        {
            await _almacen.EliminarAsync(documento.Ruta, ct);
            return Result.Failure<UniversidadDetalleDto>(renovado.Error);
        }

        _compensaciones.Agregar(token => _almacen.EliminarAsync(documento.Ruta, token));
        var detalle = UniversidadDetalleDto.Desde(universidad, FechaDeCaracas.De(_reloj.Ahora));
        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, universidad, "Renovación del convenio (HU-30 FA-3).", ct);
        return Result.Success(detalle);
    }
}

// ── Carreras (FA-4) ─────────────────────────────────────────────────────────────

[RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RegistrarConvenios)]
public sealed record AgregarCarreraAlConvenioCommand(Guid UniversidadId, CarreraConCostoDto Carrera)
    : IRequest<Result<UniversidadDetalleDto>>, ICommand;

public sealed class AgregarCarreraAlConvenioHandler : IRequestHandler<AgregarCarreraAlConvenioCommand, Result<UniversidadDetalleDto>>
{
    private readonly IUniversidadAliadaRepository _universidades;
    private readonly IPeriodoAcademicoReader _periodos;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public AgregarCarreraAlConvenioHandler(IUniversidadAliadaRepository universidades, IPeriodoAcademicoReader periodos,
        IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _universidades = universidades;
        _periodos = periodos;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result<UniversidadDetalleDto>> Handle(AgregarCarreraAlConvenioCommand cmd, CancellationToken ct)
    {
        var carrera = MapeoDeUniversidad.ACarrera(cmd.Carrera);
        if (carrera.EsFallo) return Result.Failure<UniversidadDetalleDto>(carrera.Error);

        var universidad = await _universidades.ObtenerPorIdAsync(cmd.UniversidadId, ct);
        if (universidad is null) return Result.Failure<UniversidadDetalleDto>(UniversidadErrors.NoEncontrada);
        if (carrera.Valor.PeriodoAcademicoId != Guid.Empty && !await _periodos.ExisteAsync(carrera.Valor.PeriodoAcademicoId, ct))
            return Result.Failure<UniversidadDetalleDto>(ProgramaErrors.PeriodoInexistente);

        var agregada = universidad.AgregarCarrera(carrera.Valor, _reloj.Ahora);
        if (agregada.EsFallo) return Result.Failure<UniversidadDetalleDto>(agregada.Error);

        var detalle = UniversidadDetalleDto.Desde(universidad, FechaDeCaracas.De(_reloj.Ahora));
        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, universidad, "Carrera agregada al convenio (HU-30 FA-4).", ct);
        return Result.Success(detalle);
    }
}

[RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RegistrarConvenios)]
public sealed record RetirarCarreraDelConvenioCommand(Guid UniversidadId, Guid CarreraId) : IRequest<Result>, ICommand;

public sealed class RetirarCarreraDelConvenioHandler : IRequestHandler<RetirarCarreraDelConvenioCommand, Result>
{
    private readonly IUniversidadAliadaRepository _universidades;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public RetirarCarreraDelConvenioHandler(IUniversidadAliadaRepository universidades, IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _universidades = universidades;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result> Handle(RetirarCarreraDelConvenioCommand cmd, CancellationToken ct)
    {
        var universidad = await _universidades.ObtenerPorIdAsync(cmd.UniversidadId, ct);
        if (universidad is null) return Result.Failure(UniversidadErrors.NoEncontrada);

        var retirada = universidad.RetirarCarrera(cmd.CarreraId, _reloj.Ahora);
        if (retirada.EsFallo) return retirada;

        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, universidad,
            "Carrera retirada del convenio: no recibe nuevas postulaciones (HU-30 FA-4).", ct);
        return Result.Success();
    }
}

// ── Datos bancarios con OTP en dos pasos (nota de la HU-30, RN-11) ─────────────

[RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RegistrarConvenios)]
public sealed record SolicitarCambioDeDatosBancariosCommand(Guid UniversidadId, DatosBancariosDto DatosBancarios)
    : IRequest<Result<EmisionDeOtp>>;

public sealed class SolicitarCambioDeDatosBancariosHandler : IRequestHandler<SolicitarCambioDeDatosBancariosCommand, Result<EmisionDeOtp>>
{
    private readonly IUniversidadAliadaRepository _universidades;
    private readonly IServicioOtp _otp;
    private readonly IUsuarioActual _actual;

    public SolicitarCambioDeDatosBancariosHandler(IUniversidadAliadaRepository universidades, IServicioOtp otp, IUsuarioActual actual)
    {
        _universidades = universidades;
        _otp = otp;
        _actual = actual;
    }

    public async Task<Result<EmisionDeOtp>> Handle(SolicitarCambioDeDatosBancariosCommand cmd, CancellationToken ct)
    {
        var datos = MapeoDeUniversidad.ADatosBancarios(cmd.DatosBancarios);
        if (datos.EsFallo) return Result.Failure<EmisionDeOtp>(datos.Error);
        if (await _universidades.ObtenerPorIdAsync(cmd.UniversidadId, ct) is null)
            return Result.Failure<EmisionDeOtp>(UniversidadErrors.NoEncontrada);

        return await _otp.EmitirAsync(_actual.UsuarioId, UniversidadAliada.PropositoCambioDeDatosBancarios,
            HuellaDeDatosBancarios.De(cmd.UniversidadId, cmd.DatosBancarios), ct);
    }
}

[RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RegistrarConvenios)]
public sealed record ConfirmarCambioDeDatosBancariosCommand(Guid UniversidadId, DatosBancariosDto DatosBancarios, string Codigo)
    : IRequest<Result>, ICommand;

public sealed class ConfirmarCambioDeDatosBancariosHandler : IRequestHandler<ConfirmarCambioDeDatosBancariosCommand, Result>
{
    private readonly IUniversidadAliadaRepository _universidades;
    private readonly IServicioOtp _otp;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public ConfirmarCambioDeDatosBancariosHandler(IUniversidadAliadaRepository universidades, IServicioOtp otp,
        IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _universidades = universidades;
        _otp = otp;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result> Handle(ConfirmarCambioDeDatosBancariosCommand cmd, CancellationToken ct)
    {
        var datos = MapeoDeUniversidad.ADatosBancarios(cmd.DatosBancarios);
        if (datos.EsFallo) return Result.Failure(datos.Error);

        var universidad = await _universidades.ObtenerPorIdAsync(cmd.UniversidadId, ct);
        if (universidad is null) return Result.Failure(UniversidadErrors.NoEncontrada);

        var comprobante = await _otp.ValidarAsync(_actual.UsuarioId, UniversidadAliada.PropositoCambioDeDatosBancarios,
            HuellaDeDatosBancarios.De(cmd.UniversidadId, cmd.DatosBancarios), cmd.Codigo ?? string.Empty, ct);
        if (comprobante.EsFallo) return Result.Failure(comprobante.Error);

        var cambio = universidad.CambiarDatosBancarios(datos.Valor, comprobante.Valor, _reloj.Ahora);
        if (cambio.EsFallo) return cambio;

        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, universidad,
            "Cambio de datos bancarios con código de un solo uso (HU-30, RN-11).", ct);
        return Result.Success();
    }
}

public sealed class ConfirmarCambioDeDatosBancariosValidator : AbstractValidator<ConfirmarCambioDeDatosBancariosCommand>
{
    public ConfirmarCambioDeDatosBancariosValidator()
    {
        RuleFor(c => c.Codigo).NotEmpty().WithMessage("El código de un solo uso es obligatorio.");
        RuleFor(c => c.DatosBancarios).NotNull().WithMessage("Los datos bancarios son obligatorios.");
    }
}
