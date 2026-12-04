using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulaciones;
using MediatR;

namespace Ascenso.Postulaciones.Application.Documentos;

public sealed record LimitesDeArchivos(int MaximoMb)
{
    public long MaximoBytes => MaximoMb * 1024L * 1024L;
    public long MaximoSolicitud => MaximoBytes + 64 * 1024;
}

public sealed record VersionAlmacenada(VersionDocumento Version, string Ruta);
public sealed record DocumentoAlmacenado(Guid Id, string Tipo, bool Obligatorio, IReadOnlyList<VersionAlmacenada> Versiones)
{
    public bool Cargado => Versiones.Any(v => v.Version.Vigente);
}
public sealed record ExpedienteDocumental(Guid Id, Guid ProgramaId, Guid PostulanteId, string CuentaId, EstadoPostulacion Estado,
    bool DentroDeVentana, IReadOnlyList<DocumentoAlmacenado> Documentos, DateTimeOffset LimiteSubsanacion,
    DateTimeOffset? FechaLimitePropia)
{
    public DateTimeOffset FechaLimiteVigente => FechaLimitePropia ?? LimiteSubsanacion;

    public Result ValidarCarga(DocumentoAlmacenado documento, bool subsanacion, DateTimeOffset ahora) =>
        subsanacion
            ? PoliticaDeCargaDocumental.ValidarSubsanacion(Estado, FechaLimiteVigente, ahora,
                FechaLimitePropia.HasValue, documento.Obligatorio, documento.Versiones.Count != 0,
                documento.Versiones.FirstOrDefault(v => v.Version.Vigente)?.Version.Estado)
            : PoliticaDeCargaDocumental.Validar(Estado, DentroDeVentana, documento.Cargado);
}
public sealed record DocumentoDto(Guid Id, string Tipo, bool Obligatorio, string Estado, bool PuedeCargar,
    IReadOnlyList<VersionDocumento> Versiones, bool PuedeSubsanar = false);
public sealed record DocumentosDto(IReadOnlyList<DocumentoDto> Documentos, int ObligatoriosCargados, int TotalObligatorios,
    int MaximoMb, DateTimeOffset? FechaLimiteSubsanacion = null, bool SubsanacionVencida = false);
public sealed record EnlaceDeDocumento(string Url, DateTimeOffset VenceEn);
public sealed record RegistroDeCarga(Guid PostulacionId, Guid DocumentoId, string CuentaId, int Numero,
    string Ruta, ArchivoValidado Archivo, Guid? CoordinadorDeSubsanacion = null);
public sealed record AccesoDocumental(string CuentaId, bool Postulante, bool Coordinador, bool Evaluacion = false);
public sealed record ListarDocumentosQuery(Guid Id, AccesoDocumental Acceso) : IConsulta<DocumentosDto>;
public sealed record ObtenerEnlaceQuery(Guid Id, string Tipo, int Numero, AccesoDocumental Acceso) : IConsulta<EnlaceDeDocumento>;
// La carga confirma su transacción después de subir el archivo.
public sealed record CargarDocumentoCommand(Guid Id, string Tipo, string Cuenta, Stream Flujo, string Nombre, string Mime,
    bool Subsanacion = false)
    : IRequest<Result<VersionDocumento>>;

public interface IAlmacenDeArchivos
{
    Task GuardarAsync(string ruta, ArchivoValidado archivo, Stream contenido, CancellationToken ct);
    Task<EnlaceDeDocumento> FirmarDescargaAsync(string ruta, DateTimeOffset venceEn, CancellationToken ct);
    Task EliminarAsync(string ruta, CancellationToken ct);
}

public sealed class AlmacenDeArchivosNoDisponible(Exception? inner = null) : Exception("El almacén de documentos no está disponible.", inner);

public interface IRepositorioDeDocumentos
{
    Task<ExpedienteDocumental?> ConsultarAsync(Guid postulacion, string? cuenta, CancellationToken ct);
    Task ReservarCargaAsync(string ruta, DateTimeOffset ahora, CancellationToken ct);
    Task<Result<VersionDocumento>> ConfirmarCargaAsync(RegistroDeCarga carga, CancellationToken ct);
    Task<IReadOnlyList<string>> RutasHuerfanasAsync(DateTimeOffset limite, CancellationToken ct);
    Task QuitarHuerfanoAsync(string ruta, CancellationToken ct);
}

public sealed class GestionDeDocumentos(IRepositorioDeDocumentos documentos, IAlmacenDeArchivos almacen,
    IProgramasParaCiclos programas, IReloj reloj, LimitesDeArchivos limites, IConflictosDeInteres conflictos)
    : IRequestHandler<ListarDocumentosQuery, Result<DocumentosDto>>,
      IRequestHandler<CargarDocumentoCommand, Result<VersionDocumento>>,
      IRequestHandler<ObtenerEnlaceQuery, Result<EnlaceDeDocumento>>
{
    public static readonly TimeSpan VigenciaDeEnlace = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan EsperaDeLimpieza = TimeSpan.FromHours(24);
    public static readonly Error FueraDeAlcance = Error.NoEncontrado("Documento.NoEncontrado", "No se encontró el documento o la postulación.");
    private static readonly Error AlmacenNoDisponible = Error.ServicioNoDisponible("Documento.AlmacenNoDisponible",
        "No se pudo guardar o abrir el archivo. Intenta de nuevo.");

    public Task<Result<DocumentosDto>> Handle(ListarDocumentosQuery pedido, CancellationToken ct) =>
        ListarAsync(pedido.Id, pedido.Acceso, ct);
    public Task<Result<VersionDocumento>> Handle(CargarDocumentoCommand pedido, CancellationToken ct) =>
        CargarAsync(pedido, ct);
    public Task<Result<EnlaceDeDocumento>> Handle(ObtenerEnlaceQuery pedido, CancellationToken ct) =>
        ObtenerEnlaceAsync(pedido.Id, pedido.Tipo, pedido.Numero, pedido.Acceso, ct);

    private async Task<Result<DocumentosDto>> ListarAsync(Guid id, AccesoDocumental acceso, CancellationToken ct)
    {
        var resultado = await AutorizarLecturaAsync(id, acceso, ct);
        if (resultado.EsFallido) return resultado.Error;
        var expediente = resultado.Valor;
        return CrearDto(expediente, acceso.Postulante && expediente.CuentaId == acceso.CuentaId, limites, reloj.AhoraUtc);
    }

    internal static DocumentosDto CrearDto(ExpedienteDocumental expediente, bool esDueño, LimitesDeArchivos limites,
        DateTimeOffset ahora)
    {
        var obligatorios = expediente.Documentos.Where(d => d.Obligatorio).ToArray();
        return new DocumentosDto(expediente.Documentos.Select(d => new DocumentoDto(d.Id, d.Tipo, d.Obligatorio,
            (d.Versiones.FirstOrDefault(v => v.Version.Vigente)?.Version.Estado ?? EstadoDocumento.SinCargar).ToString(),
            esDueño && expediente.ValidarCarga(d, false, ahora).EsExitoso,
            d.Versiones.Select(v => v.Version).ToArray(),
            esDueño && expediente.ValidarCarga(d, true, ahora).EsExitoso)).ToArray(), obligatorios.Count(d => d.Cargado),
            obligatorios.Length, limites.MaximoMb, expediente.FechaLimiteVigente, ahora >= expediente.FechaLimiteVigente);
    }

    private async Task<Result<VersionDocumento>> CargarAsync(CargarDocumentoCommand pedido, CancellationToken ct)
    {
        var expediente = await documentos.ConsultarAsync(pedido.Id, pedido.Cuenta, ct);
        if (expediente is null) return FueraDeAlcance;
        var documento = BuscarTipo(expediente, pedido.Tipo);
        if (documento is null)
            return Error.ReglaDeNegocio("Documento.TipoNoRequerido", "La convocatoria no solicita ese tipo de documento.");
        var permiso = expediente.ValidarCarga(documento, pedido.Subsanacion, reloj.AhoraUtc);
        if (permiso.EsFallido) return permiso.Error;
        var validado = await ValidadorArchivo.ValidarAsync(pedido.Flujo, pedido.Nombre, pedido.Mime, limites.MaximoMb, ct);
        if (validado.EsFallido) return validado.Error;

        Guid? coordinador = null;
        if (pedido.Subsanacion)
        {
            var responsable = await ObtenerResponsableAsync(expediente.ProgramaId, ct);
            if (responsable.EsFallido) return responsable.Error;
            coordinador = responsable.Valor;
        }
        var numero = 1 + (documento.Versiones.Count == 0 ? 0 : documento.Versiones.Max(v => v.Version.Numero));
        var archivo = validado.Valor;
        var ruta = $"postulaciones/{pedido.Id:D}/{documento.Id:D}/{numero}-{Guid.NewGuid():N}{archivo.Extension}";
        await documentos.ReservarCargaAsync(ruta, reloj.AhoraUtc, ct);
        try
        {
            await almacen.GuardarAsync(ruta, archivo, pedido.Flujo, ct);
        }
        catch (AlmacenDeArchivosNoDisponible)
        {
            return AlmacenNoDisponible;
        }

        return await documentos.ConfirmarCargaAsync(new RegistroDeCarga(pedido.Id, documento.Id, pedido.Cuenta,
            numero, ruta, archivo, coordinador), ct);
    }

    private async Task<Result<Guid>> ObtenerResponsableAsync(Guid programa, CancellationToken ct)
    {
        var error = Error.ServicioNoDisponible("Documento.ProgramaNoDisponible", "No se pudo comprobar quién coordina el programa.");
        try
        {
            var datos = await programas.ObtenerAsync(programa, ct);
            return datos is not null && datos.CoordinadorId != Guid.Empty ? Result.Exito(datos.CoordinadorId) : Result.Fallo<Guid>(error);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is (HttpRequestException or TaskCanceledException or TimeoutException))
        {
            return error;
        }
    }

    private async Task<Result<EnlaceDeDocumento>> ObtenerEnlaceAsync(Guid id, string tipo, int numero,
        AccesoDocumental acceso, CancellationToken ct)
    {
        var resultado = await AutorizarLecturaAsync(id, acceso, ct);
        if (resultado.EsFallido) return resultado.Error;
        var version = BuscarTipo(resultado.Valor, tipo)?.Versiones
            .FirstOrDefault(v => v.Version.Numero == numero);
        if (version is null) return FueraDeAlcance;
        try
        {
            return await almacen.FirmarDescargaAsync(version.Ruta, reloj.AhoraUtc.Add(VigenciaDeEnlace), ct);
        }
        catch (AlmacenDeArchivosNoDisponible)
        {
            return AlmacenNoDisponible;
        }
    }

    private static DocumentoAlmacenado? BuscarTipo(ExpedienteDocumental expediente, string tipo)
    {
        var documento = expediente.Documentos.FirstOrDefault(d => d.Tipo == tipo);
        return documento ?? (Guid.TryParse(tipo, out var id) ? expediente.Documentos.FirstOrDefault(d => d.Id == id) : null);
    }

    private async Task<Result<ExpedienteDocumental>> AutorizarLecturaAsync(Guid id, AccesoDocumental acceso, CancellationToken ct)
    {
        if (!acceso.Postulante && !acceso.Coordinador && !acceso.Evaluacion) return FueraDeAlcance;
        var dueñoExclusivo = acceso.Postulante && !acceso.Coordinador && !acceso.Evaluacion;
        var expediente = await documentos.ConsultarAsync(id, dueñoExclusivo ? acceso.CuentaId : null, ct);
        if (expediente is null) return FueraDeAlcance;
        if (acceso.Postulante && expediente.CuentaId == acceso.CuentaId) return expediente;
        if (acceso.Evaluacion && expediente.Estado == EstadoPostulacion.EnEvaluacion) return expediente;
        if (!acceso.Coordinador || !Guid.TryParse(acceso.CuentaId, out var responsable)) return FueraDeAlcance;

        try
        {
            var programa = await programas.ObtenerAsync(expediente.ProgramaId, ct);
            if (programa?.CoordinadorId != responsable) return FueraDeAlcance;
            if (await conflictos.ExisteAsync(responsable, expediente.PostulanteId, expediente.CuentaId, ct))
                return VerificarDocumentos.Conflicto;
            return expediente;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is (HttpRequestException or TaskCanceledException or TimeoutException))
        {
            return Error.ServicioNoDisponible("Documento.ProgramaNoDisponible", "No se pudo verificar quién coordina el programa.");
        }
    }
}
