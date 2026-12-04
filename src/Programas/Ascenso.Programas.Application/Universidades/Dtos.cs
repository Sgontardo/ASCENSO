using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades;

namespace Ascenso.Programas.Application.Universidades;

// ── Entrada ─────────────────────────────────────────────────────────────────────

public sealed record ConvenioDto(string Resumen, DateOnly Inicio, DateOnly Fin);
public sealed record DocumentoDto(byte[] Contenido, string NombreArchivo, string TipoMime);
public sealed record CarreraConCostoDto(string Nombre, Guid PeriodoAcademicoId, decimal Costo);
public sealed record ContactoDesignadoDto(string Nombre, string Cargo, string Correo, string Telefono);
public sealed record DatosBancariosDto(string Banco, TipoDeCuenta TipoDeCuenta, string NumeroDeCuenta, string Titular);
public sealed record IntegracionAcademicaDto(string UrlDeLaApi, FormatoDeNotas Formato, decimal? EscalaMinima, decimal? EscalaMaxima);

// ── Salida (sin el número de cuenta completo) ───────────────────────────────────

public sealed record DatosBancariosVistaDto(string Banco, TipoDeCuenta TipoDeCuenta, string CuentaEnmascarada, string Titular);
public sealed record ConvenioVistaDto(Guid Id, string Resumen, DateOnly Inicio, DateOnly Fin, string Estado, string Documento);
public sealed record CarreraVistaDto(Guid Id, string Nombre, bool Activa, DateTimeOffset? RetiradaEn);
public sealed record CostoVistaDto(Guid CarreraId, Guid PeriodoAcademicoId, decimal Monto);

public sealed record UniversidadDetalleDto(
    Guid Id,
    string Nombre,
    string Identificacion,
    bool Disponible,
    ContactoDesignadoDto Contacto,
    DatosBancariosVistaDto DatosBancarios,
    IntegracionAcademicaDto? Integracion,
    IReadOnlyList<ConvenioVistaDto> Convenios,
    IReadOnlyList<CarreraVistaDto> Carreras,
    IReadOnlyList<CostoVistaDto> Costos)
{
    public static UniversidadDetalleDto Desde(UniversidadAliada u, DateOnly hoy) => new(
        u.Id,
        u.Nombre.Valor,
        u.Identificacion.Valor,
        u.EstaDisponibleEn(hoy),
        new ContactoDesignadoDto(u.Contacto.Nombre, u.Contacto.Cargo, u.Contacto.Correo, u.Contacto.Telefono),
        new DatosBancariosVistaDto(u.DatosBancarios.Banco, u.DatosBancarios.TipoDeCuenta, u.DatosBancarios.CuentaEnmascarada, u.DatosBancarios.Titular),
        u.Integracion is { } i ? new IntegracionAcademicaDto(i.UrlDeLaApi, i.FormatoDeNotas, i.EscalaMinima, i.EscalaMaxima) : null,
        u.Convenios.OrderBy(c => c.RegistradoEn)
            .Select(c => new ConvenioVistaDto(c.Id, c.Resumen.Valor, c.Vigencia.Inicio, c.Vigencia.Fin, c.Estado.ToString(), c.Documento.Ruta)).ToList(),
        u.Carreras.Select(c => new CarreraVistaDto(c.Id, c.Nombre.Valor, c.EstaActiva, c.RetiradaEn)).ToList(),
        u.Costos.Select(c => new CostoVistaDto(c.CarreraId, c.PeriodoAcademicoId, c.Monto.Valor)).ToList());
}

public sealed record UniversidadResumenDto(Guid Id, string Nombre, string Identificacion, string? EstadoConvenio, bool Disponible);

/// <summary>Contrato que ya usa el Área 1 (<c>UniversidadConvenioDto</c>): id, nombre y estado del convenio.</summary>
public sealed record UniversidadConConvenioVigenteDto(Guid Id, string Nombre, string EstadoConvenio);

/// <summary>Contrato que ya usa el Área 1 (<c>CarreraElegibleDto</c>).</summary>
public sealed record CarreraElegibleDto(Guid Id, string Nombre);

// ── Traducción de DTO a value objects ───────────────────────────────────────────

internal static class MapeoDeUniversidad
{
    public static Result<ContactoDesignado> AContacto(ContactoDesignadoDto? dto)
        => dto is null
            ? Result.Failure<ContactoDesignado>(UniversidadErrors.ContactoInvalido)
            : ContactoDesignado.Crear(dto.Nombre, dto.Cargo, dto.Correo, dto.Telefono);

    public static Result<DatosBancariosDeLaUniversidad> ADatosBancarios(DatosBancariosDto? dto)
        => dto is null
            ? Result.Failure<DatosBancariosDeLaUniversidad>(UniversidadErrors.DatosBancariosInvalidos)
            : DatosBancariosDeLaUniversidad.Crear(dto.Banco, dto.TipoDeCuenta, dto.NumeroDeCuenta, dto.Titular);

    public static Result<IntegracionAcademica?> AIntegracion(IntegracionAcademicaDto? dto)
    {
        if (dto is null) return Result.Success<IntegracionAcademica?>(null);
        var integracion = IntegracionAcademica.Crear(dto.UrlDeLaApi, dto.Formato, dto.EscalaMinima, dto.EscalaMaxima);
        return integracion.EsFallo ? Result.Failure<IntegracionAcademica?>(integracion.Error) : Result.Success<IntegracionAcademica?>(integracion.Valor);
    }

    public static Result<CarreraConCosto> ACarrera(CarreraConCostoDto? dto)
    {
        if (dto is null) return Result.Failure<CarreraConCosto>(CarreraErrors.NombreInvalido);
        var nombre = NombreDeCarrera.Crear(dto.Nombre);
        if (nombre.EsFallo) return Result.Failure<CarreraConCosto>(nombre.Error);
        var costo = Dinero.Crear(dto.Costo);
        if (costo.EsFallo) return Result.Failure<CarreraConCosto>(CostoErrors.MontoInvalido);
        return Result.Success(new CarreraConCosto(nombre.Valor, dto.PeriodoAcademicoId, costo.Valor));
    }

    /// <summary>Resumen y vigencia del convenio (el documento se valida y guarda aparte).</summary>
    public static Result<(ResumenDelConvenio Resumen, VigenciaDelConvenio Vigencia)> AConvenio(ConvenioDto? dto)
    {
        if (dto is null) return Result.Failure<(ResumenDelConvenio, VigenciaDelConvenio)>(ConvenioErrors.ResumenInvalido);
        var resumen = ResumenDelConvenio.Crear(dto.Resumen);
        if (resumen.EsFallo) return Result.Failure<(ResumenDelConvenio, VigenciaDelConvenio)>(resumen.Error);
        var vigencia = VigenciaDelConvenio.Crear(dto.Inicio, dto.Fin);
        if (vigencia.EsFallo) return Result.Failure<(ResumenDelConvenio, VigenciaDelConvenio)>(vigencia.Error);
        return Result.Success((resumen.Valor, vigencia.Valor));
    }

    /// <summary>CA-30.5: PDF de verdad (firma %PDF), tipo application/pdf y tamaño permitido, antes de guardarlo.</summary>
    public static Result ValidarDocumento(DocumentoDto? documento)
    {
        if (documento?.Contenido is not { Length: > 4 } contenido
            || contenido[0] != (byte)'%' || contenido[1] != (byte)'P' || contenido[2] != (byte)'D' || contenido[3] != (byte)'F')
            return Result.Failure(ConvenioErrors.DocumentoInvalido);

        var referencia = ReferenciaDeArchivo.Crear("validacion", documento.TipoMime, contenido.LongLength);
        return referencia.EsFallo ? Result.Failure(referencia.Error) : Result.Success();
    }
}
