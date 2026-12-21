using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Application.Consentimientos;
using Ascenso.Reporteria.Application.Exportaciones;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Consentimientos;
using Ascenso.Reporteria.Domain.Impacto;
using MediatR;

namespace Ascenso.Reporteria.Application.Impacto;

// Reporte de impacto para un donante (HU-68). Solo con el permiso GenerarReporteDeImpacto del Área 7 (por defecto, la
// Dirección con verificación en dos pasos). El donante no entra a la plataforma: recibe el PDF por un enlace de descarga.

public interface IReportesDeImpactoRepository
{
    void Agregar(ReporteDeImpacto reporte);
    Task<ReporteDeImpacto?> ObtenerAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ReporteDeImpacto>> ListarAsync(Guid? donanteId, int maximo, CancellationToken ct = default);
}

public interface IProgramacionesDeImpactoRepository
{
    void Agregar(ProgramacionDeReporteDeImpacto programacion);
    Task<ProgramacionDeReporteDeImpacto?> ObtenerAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ProgramacionDeReporteDeImpacto>> ActivasAsync(Guid? donanteId, CancellationToken ct = default);
}

/// <summary>Lo que el donante financia en el periodo, leído solo de las proyecciones (RN-23).</summary>
public sealed record DatosDeImpacto(string? NombreDelDonante, IReadOnlyList<ProgramaParaElReporte> Programas);

public interface IDatosDeImpacto
{
    /// <summary>Programas en los que el donante tiene o tuvo aportes.</summary>
    Task<IReadOnlyList<Guid>> ProgramasDelDonanteAsync(Guid donanteId, CancellationToken ct = default);

    /// <summary>Programas (todos los del donante si la lista viene vacía) con aporte o becarios en el periodo.</summary>
    Task<DatosDeImpacto> LeerAsync(Guid donanteId, IReadOnlyList<Guid> programas, RangoDelPeriodo periodo, CancellationToken ct = default);
}

public sealed record ContactoDelDonante(string? Nombre, string? Correo);

/// <summary>Contacto registrado del donante en Programas (Área 3).</summary>
public interface IContactoDeDonantes
{
    Task<Result<ContactoDelDonante>> ObtenerAsync(Guid donanteId, CancellationToken ct = default);
}

public interface IGeneradorDePdfDeImpacto
{
    byte[] Generar(ReporteDeImpacto reporte);
}

/// <summary>El PDF de cada reporte y los enlaces de descarga que recibe el donante.</summary>
public interface IArchivosDeImpacto
{
    Task<Result> GuardarAsync(Guid reporteId, byte[] pdf, CancellationToken ct = default);
    Task<Result<byte[]?>> LeerAsync(Guid reporteId, CancellationToken ct = default);

    /// <summary>Un enlace opaco que vence; devuelve el token que va en la URL.</summary>
    string CrearEnlace(Guid reporteId, DateTimeOffset venceEn);

    Task<Guid?> ReporteDelEnlaceAsync(string token, DateTimeOffset ahora, CancellationToken ct = default);
}

public interface IPoliticaDeImpacto
{
    /// <summary>Grupos con menos becarios se suman en "Otras" (5 por defecto, CA-68.4).</summary>
    int Umbral { get; }

    TimeSpan VigenciaDelEnlace { get; }

    /// <summary>Dirección pública con la que el donante abre el enlace del correo.</summary>
    string UrlPublica { get; }
}

public sealed record GenerarReporteDeImpacto(Guid DonanteId, IReadOnlyList<Guid>? Programas, string? Periodo)
    : IRequest<Result<ReporteDeImpactoDto>>, IComando;

public sealed record ObtenerReporteDeImpacto(Guid ReporteId) : IRequest<Result<ReporteDeImpactoDto>>, IConsulta;

public sealed record ListarReportesDeImpacto(Guid? DonanteId) : IRequest<Result<IReadOnlyList<ReporteDeImpactoDto>>>, IConsulta;

public sealed record DescargarReporteDeImpacto(Guid ReporteId) : IRequest<Result<PdfDeImpacto>>, IConsulta;

/// <summary>Paso 6: exportar y enviar al contacto registrado del donante.</summary>
public sealed record EnviarReporteDeImpacto(Guid ReporteId) : IRequest<Result<ReporteDeImpactoDto>>, IComando;

/// <summary>El donante abre el enlace del correo (sin cuenta en la plataforma).</summary>
public sealed record DescargarReporteDeImpactoPorEnlace(string Token) : IRequest<Result<PdfDeImpacto>>, IConsulta;

public sealed record ProgramarReporteDeImpacto(Guid DonanteId, IReadOnlyList<Guid>? Programas)
    : IRequest<Result<ProgramacionDeImpactoDto>>, IComando;

public sealed record CancelarProgramacionDeImpacto(Guid ProgramacionId) : IRequest<Result>, IComando;

public sealed record ListarProgramacionesDeImpacto(Guid? DonanteId) : IRequest<Result<IReadOnlyList<ProgramacionDeImpactoDto>>>, IConsulta;

/// <summary>Segundo plano (FA-5): genera y envía el reporte del periodo que cerró, con las mismas reglas.</summary>
public sealed record GenerarReporteProgramado(Guid ProgramacionId, string Periodo) : IRequest<Result>, IComando;

public sealed record ReporteDeImpactoDto(
    Guid Id, Guid DonanteId, string? NombreDelDonante, IReadOnlyList<Guid> Programas, string Periodo, DateOnly Desde, DateOnly Hasta,
    DateTimeOffset FechaDeCorte, string Estado, ContenidoDelReporte Contenido, string? AvisoDePerfiles, string? EnviadoA,
    DateTimeOffset? EnviadoEn, string? Aviso, bool Programado);

public sealed record ProgramacionDeImpactoDto(
    Guid Id, Guid DonanteId, string? NombreDelDonante, IReadOnlyList<Guid> Programas, bool TieneCorreo, bool Activa, DateTimeOffset CreadaEn);

public sealed record PdfDeImpacto(string Nombre, byte[] Contenido);

internal sealed class CasosDeImpacto :
    IRequestHandler<GenerarReporteDeImpacto, Result<ReporteDeImpactoDto>>,
    IRequestHandler<ObtenerReporteDeImpacto, Result<ReporteDeImpactoDto>>,
    IRequestHandler<ListarReportesDeImpacto, Result<IReadOnlyList<ReporteDeImpactoDto>>>,
    IRequestHandler<DescargarReporteDeImpacto, Result<PdfDeImpacto>>,
    IRequestHandler<EnviarReporteDeImpacto, Result<ReporteDeImpactoDto>>,
    IRequestHandler<DescargarReporteDeImpactoPorEnlace, Result<PdfDeImpacto>>,
    IRequestHandler<ProgramarReporteDeImpacto, Result<ProgramacionDeImpactoDto>>,
    IRequestHandler<CancelarProgramacionDeImpacto, Result>,
    IRequestHandler<ListarProgramacionesDeImpacto, Result<IReadOnlyList<ProgramacionDeImpactoDto>>>,
    IRequestHandler<GenerarReporteProgramado, Result>
{
    public const string RutaDelEnlace = "api/reporteria/reportes-de-impacto/enlaces/";

    private readonly IReportesDeImpactoRepository _reportes;
    private readonly IProgramacionesDeImpactoRepository _programaciones;
    private readonly IDatosDeImpacto _datos;
    private readonly IConsentimientosRepository _consentimientos;
    private readonly IContactoDeDonantes _contactos;
    private readonly IGeneradorDePdfDeImpacto _pdf;
    private readonly IArchivosDeImpacto _archivos;
    private readonly IPoliticaDeImpacto _politica;
    private readonly ICalendarioAcademico _calendario;
    private readonly IAutorizacion _autorizacion;
    private readonly IUsuarioActual _usuario;
    private readonly IReloj _reloj;

    public CasosDeImpacto(IReportesDeImpactoRepository reportes, IProgramacionesDeImpactoRepository programaciones, IDatosDeImpacto datos,
        IConsentimientosRepository consentimientos, IContactoDeDonantes contactos, IGeneradorDePdfDeImpacto pdf, IArchivosDeImpacto archivos,
        IPoliticaDeImpacto politica, ICalendarioAcademico calendario, IAutorizacion autorizacion, IUsuarioActual usuario, IReloj reloj)
    {
        _reportes = reportes;
        _programaciones = programaciones;
        _datos = datos;
        _consentimientos = consentimientos;
        _contactos = contactos;
        _pdf = pdf;
        _archivos = archivos;
        _politica = politica;
        _calendario = calendario;
        _autorizacion = autorizacion;
        _usuario = usuario;
        _reloj = reloj;
    }

    public async Task<Result<ReporteDeImpactoDto>> Handle(GenerarReporteDeImpacto comando, CancellationToken ct)
    {
        var acceso = await Permitido(ct);
        if (acceso.EsFallo) return acceso.Error;
        if (comando.DonanteId == Guid.Empty) return ImpactoErrors.DonanteRequerido;
        if (string.IsNullOrWhiteSpace(comando.Periodo)) return ImpactoErrors.PeriodoRequerido;
        var programas = (comando.Programas ?? Array.Empty<Guid>()).Distinct().ToList();
        if (programas.Count > 0)
        {
            var financiados = await _datos.ProgramasDelDonanteAsync(comando.DonanteId, ct);
            if (programas.Except(financiados).Any()) return ImpactoErrors.ProgramaNoFinanciado;
        }

        var reporte = await Generar(comando.DonanteId, programas, comando.Periodo.Trim(), _usuario.Id, null, ct);
        return reporte.EsFallo ? reporte.Error : ADto(reporte.Valor);
    }

    public async Task<Result<ReporteDeImpactoDto>> Handle(ObtenerReporteDeImpacto consulta, CancellationToken ct)
    {
        var reporte = await Existente(consulta.ReporteId, ct);
        return reporte.EsFallo ? reporte.Error : ADto(reporte.Valor);
    }

    public async Task<Result<IReadOnlyList<ReporteDeImpactoDto>>> Handle(ListarReportesDeImpacto consulta, CancellationToken ct)
    {
        var acceso = await Permitido(ct);
        if (acceso.EsFallo) return acceso.Error;
        return (await _reportes.ListarAsync(consulta.DonanteId, 100, ct)).Select(ADto).ToList();
    }

    public async Task<Result<PdfDeImpacto>> Handle(DescargarReporteDeImpacto consulta, CancellationToken ct)
    {
        var reporte = await Existente(consulta.ReporteId, ct);
        if (reporte.EsFallo) return reporte.Error;
        var leido = await _archivos.LeerAsync(reporte.Valor.Id, ct);
        if (leido.EsFallo) return leido.Error;
        return leido.Valor is { } pdf
            ? new PdfDeImpacto(reporte.Valor.NombreDelArchivo, pdf) : ImpactoErrors.NoEncontrado;
    }

    public async Task<Result<ReporteDeImpactoDto>> Handle(EnviarReporteDeImpacto comando, CancellationToken ct)
    {
        var existente = await Existente(comando.ReporteId, ct);
        if (existente.EsFallo) return existente.Error;
        var reporte = existente.Valor;

        var contacto = await _contactos.ObtenerAsync(reporte.DonanteId, ct);
        if (contacto.EsFallo) return contacto.Error;
        foreach (var programacion in await _programaciones.ActivasAsync(reporte.DonanteId, ct))
            programacion.ActualizarContacto(contacto.Valor.Nombre, contacto.Valor.Correo);

        var enviado = Enviar(reporte, contacto.Valor.Correo, _usuario.Id);
        return enviado.EsFallo ? enviado.Error : ADto(reporte);
    }

    public async Task<Result<PdfDeImpacto>> Handle(DescargarReporteDeImpactoPorEnlace consulta, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(consulta.Token) || consulta.Token.Length > 100) return ImpactoErrors.EnlaceVencido;
        if (await _archivos.ReporteDelEnlaceAsync(consulta.Token, _reloj.Ahora, ct) is not { } id) return ImpactoErrors.EnlaceVencido;
        var reporte = await _reportes.ObtenerAsync(id, ct);
        if (reporte is null) return ImpactoErrors.EnlaceVencido;
        var leido = await _archivos.LeerAsync(id, ct);
        if (leido.EsFallo) return leido.Error;
        return leido.Valor is { } pdf
            ? new PdfDeImpacto(reporte.NombreDelArchivo, pdf) : ImpactoErrors.EnlaceVencido;
    }

    public async Task<Result<ProgramacionDeImpactoDto>> Handle(ProgramarReporteDeImpacto comando, CancellationToken ct)
    {
        var acceso = await Permitido(ct);
        if (acceso.EsFallo) return acceso.Error;
        if (comando.DonanteId == Guid.Empty) return ImpactoErrors.DonanteRequerido;
        var programas = (comando.Programas ?? Array.Empty<Guid>()).Distinct().ToList();
        if (programas.Count > 0 && programas.Except(await _datos.ProgramasDelDonanteAsync(comando.DonanteId, ct)).Any())
            return ImpactoErrors.ProgramaNoFinanciado;

        var contacto = await _contactos.ObtenerAsync(comando.DonanteId, ct);
        if (contacto.EsFallo) return contacto.Error;
        var nueva = ProgramacionDeReporteDeImpacto.Crear(comando.DonanteId, programas, contacto.Valor.Nombre, contacto.Valor.Correo,
            _usuario.Id, _reloj.Ahora);
        if (nueva.EsFallo) return nueva.Error;
        if ((await _programaciones.ActivasAsync(comando.DonanteId, ct)).Any(p => p.ClaveDeProgramas == nueva.Valor.ClaveDeProgramas))
            return ImpactoErrors.ProgramacionDuplicada;
        _programaciones.Agregar(nueva.Valor);
        return ADto(nueva.Valor);
    }

    public async Task<Result> Handle(CancelarProgramacionDeImpacto comando, CancellationToken ct)
    {
        var acceso = await Permitido(ct);
        if (acceso.EsFallo) return acceso.Error;
        return await _programaciones.ObtenerAsync(comando.ProgramacionId, ct) is { } programacion
            ? programacion.Cancelar(_usuario.Id, _reloj.Ahora)
            : ImpactoErrors.ProgramacionNoEncontrada;
    }

    public async Task<Result<IReadOnlyList<ProgramacionDeImpactoDto>>> Handle(ListarProgramacionesDeImpacto consulta, CancellationToken ct)
    {
        var acceso = await Permitido(ct);
        if (acceso.EsFallo) return acceso.Error;
        return (await _programaciones.ActivasAsync(consulta.DonanteId, ct)).Select(ADto).ToList();
    }

    public async Task<Result> Handle(GenerarReporteProgramado comando, CancellationToken ct)
    {
        if (await _programaciones.ObtenerAsync(comando.ProgramacionId, ct) is not { Activa: true } programacion)
            return Result.Exito(); // cancelada mientras esperaba: nada que hacer
        var reporte = await Generar(programacion.DonanteId, programacion.Programas, comando.Periodo, null, programacion.Id, ct);
        if (reporte.EsFallo)
            return reporte.Error == ImpactoErrors.SinDatos ? Result.Exito() : reporte.Error; // FA-3: ese periodo no tuvo nada
        return Enviar(reporte.Valor, programacion.Correo, null);
    }

    private async Task<Result<ReporteDeImpacto>> Generar(Guid donante, IReadOnlyList<Guid> programas, string codigo, UsuarioId? quien,
        Guid? programacionId, CancellationToken ct)
    {
        var periodo = await _calendario.PeriodoAsync(codigo, ct);
        if (periodo.EsFallo) return periodo.Error;
        var rango = periodo.Valor;

        var fechaDeCorte = _reloj.Ahora;
        var datos = await _datos.LeerAsync(donante, programas, rango, ct);
        var becas = datos.Programas.SelectMany(p => p.Becas.Select(b => b.BecaId)).ToList();
        var consentimientos = await _consentimientos.DeBecasAsync(becas, ct);

        var reporte = ReporteDeImpacto.Generar(donante, datos.NombreDelDonante, new PeriodoDelReporte(rango.Codigo, rango.Inicio, rango.Fin),
            datos.Programas, consentimientos, _politica.Umbral, quien, programacionId, fechaDeCorte);
        if (reporte.EsFallo) return reporte.Error;

        var guardado = await _archivos.GuardarAsync(reporte.Valor.Id, _pdf.Generar(reporte.Valor), ct);
        if (guardado.EsFallo) return guardado.Error;
        _reportes.Agregar(reporte.Valor);
        return reporte;
    }

    /// <summary>Con correo, enlace de descarga y aviso a Comunicaciones; sin correo, queda para descargar (FA-4).</summary>
    private Result Enviar(ReporteDeImpacto reporte, string? correo, UsuarioId? quien)
    {
        if (!CorreoValido(correo))
        {
            reporte.MarcarSinEnvio(ImpactoErrors.SinCorreo.Descripcion, quien, _reloj.Ahora);
            return Result.Exito();
        }
        var venceEn = _reloj.Ahora + _politica.VigenciaDelEnlace;
        var token = _archivos.CrearEnlace(reporte.Id, venceEn);
        return reporte.MarcarEnviado(correo!, $"{_politica.UrlPublica.TrimEnd('/')}/{RutaDelEnlace}{token}", venceEn, quien, _reloj.Ahora);
    }

    private static bool CorreoValido(string? correo) =>
        !string.IsNullOrWhiteSpace(correo) && System.Net.Mail.MailAddress.TryCreate(correo.Trim(), out var direccion)
        && direccion.Address == correo.Trim() && direccion.Host.Contains('.');

    private async Task<Result<ReporteDeImpacto>> Existente(Guid id, CancellationToken ct)
    {
        var acceso = await Permitido(ct);
        if (acceso.EsFallo) return acceso.Error;
        return await _reportes.ObtenerAsync(id, ct) is { } reporte ? reporte : ImpactoErrors.NoEncontrado;
    }

    private async Task<Result> Permitido(CancellationToken ct)
    {
        var contexto = await _autorizacion.ObtenerAsync(_usuario.Id, _usuario.Rol, ct);
        if (contexto.EsFallo) return contexto.Error;
        return contexto.Valor.Tiene(PermisosDeReporteria.GenerarReporteDeImpacto) ? Result.Exito() : Error.AccesoDenegado;
    }

    private static ReporteDeImpactoDto ADto(ReporteDeImpacto r) => new(
        r.Id, r.DonanteId, r.NombreDelDonante, r.Programas, r.Periodo, r.Desde, r.Hasta, r.FechaDeCorte, r.Estado.ToString(), r.Contenido,
        r.Contenido.AvisoDePerfiles, r.EnviadoA, r.EnviadoEn, r.Aviso, r.ProgramacionId is not null);

    private static ProgramacionDeImpactoDto ADto(ProgramacionDeReporteDeImpacto p) => new(
        p.Id, p.DonanteId, p.NombreDelDonante, p.Programas, CorreoValido(p.Correo), p.Activa, p.CreadaEn);
}
