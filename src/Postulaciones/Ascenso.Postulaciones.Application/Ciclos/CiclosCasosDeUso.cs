using System.Text.Json.Serialization;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Comun;
using MediatR;

namespace Ascenso.Postulaciones.Application.Ciclos;

public interface IRepositorioDeCiclos
{
    Task<CicloPostulacion?> ObtenerPorIdAsync(Guid id, CancellationToken ct);
    Task<Guid?> BuscarSuperpuestoAsync(Guid programaId, VentanaCiclo ventana, Guid? excluir, CancellationToken ct);
    Task<IReadOnlyList<Guid>> ObtenerPendientesAsync(DateTimeOffset ahora, CancellationToken ct);
    Task AgregarAsync(CicloPostulacion ciclo, string actor, CancellationToken ct);
    Task ActualizarAsync(CicloPostulacion ciclo, string actor, CancellationToken ct);
}

public sealed record ProgramaParaCiclo(Guid Id, Guid CoordinadorId, string Estado, int CupoTotal, int CupoDisponible,
    int OfertasVigentes, int BecasVigentes, ElegibilidadHeredada Elegibilidad);
public sealed record PeriodoParaCiclo(Guid Id, string Codigo);

public interface IProgramasParaCiclos
{
    Task<ProgramaParaCiclo?> ObtenerAsync(Guid id, CancellationToken ct);
}

public interface IPeriodosParaCiclos
{
    Task<PeriodoParaCiclo?> ObtenerAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<PeriodoParaCiclo>> ListarAsync(CancellationToken ct);
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatosDeCiclo(Guid PeriodoAcademicoId, DateTimeOffset Apertura, DateTimeOffset Cierre,
    DateTimeOffset LimiteSubsanacion, int Cupo, decimal? PromedioMinimo, decimal? UmbralIngreso,
    IReadOnlyList<DocumentoRequerido>? Documentos, bool AperturaInmediata = false);

public sealed record CriteriosDeCicloDto(decimal? PromedioMinimo, decimal? UmbralIngreso);

public sealed record CicloDetalleDto(Guid Id, Guid ProgramaId, Guid PeriodoAcademicoId, string Periodo,
    DateTimeOffset Apertura, DateTimeOffset Cierre, DateTimeOffset LimiteSubsanacion,
    string Estado, bool AdmiteEnvio, int Cupo, CriteriosDeCicloDto Criterios,
    IReadOnlyList<DocumentoRequerido> Documentos, ElegibilidadHeredada Elegibilidad)
{
    public static CicloDetalleDto Desde(CicloPostulacion ciclo, DateTimeOffset ahora) =>
        new(ciclo.Id, ciclo.ProgramaId, ciclo.PeriodoAcademicoId, ciclo.PeriodoAcademico, ciclo.Ventana.Apertura,
            ciclo.Ventana.Cierre, ciclo.Ventana.LimiteSubsanacion, ciclo.Estado.ToString(),
            ciclo.AdmiteEnvio(ahora), ciclo.Cupo.Valor,
            new CriteriosDeCicloDto(ciclo.Criterios.PromedioMinimo, ciclo.Criterios.UmbralIngreso),
            ciclo.Documentos, ciclo.Elegibilidad);
}

public sealed record PublicarCicloCommand(Guid ProgramaId, DatosDeCiclo Datos) : IComando<CicloDetalleDto>;
public sealed record ModificarCicloCommand(Guid CicloId, DatosDeCiclo Datos) : IComando<CicloDetalleDto>;
public sealed record DatosParaNuevoCicloQuery(Guid ProgramaId) : IConsulta<ProgramaParaCiclo>;
public sealed record PeriodosParaNuevoCicloQuery(Guid ProgramaId) : IConsulta<IReadOnlyList<PeriodoParaCiclo>>;
public sealed record ObtenerCicloQuery(Guid CicloId, bool ServicioInterno) : IConsulta<CicloDetalleDto>;
public sealed record SincronizarEstadoCicloCommand(Guid CicloId) : IComando<bool>;

public sealed class GestionDeCiclos(
    IContextoDeUsuario usuario, IRepositorioDeCiclos ciclos, IProgramasParaCiclos programas,
    IPeriodosParaCiclos periodos, IReloj reloj, IAutorizacion? autorizacion = null)
    : IRequestHandler<PublicarCicloCommand, Result<CicloDetalleDto>>,
      IRequestHandler<ModificarCicloCommand, Result<CicloDetalleDto>>,
      IRequestHandler<DatosParaNuevoCicloQuery, Result<ProgramaParaCiclo>>,
      IRequestHandler<PeriodosParaNuevoCicloQuery, Result<IReadOnlyList<PeriodoParaCiclo>>>,
      IRequestHandler<ObtenerCicloQuery, Result<CicloDetalleDto>>
{
    private static readonly Error CicloNoEncontrado =
        Error.NoEncontrado("Ciclo.NoEncontrado", "No se encontró el ciclo de postulación.");

    public Task<Result<ProgramaParaCiclo>> Handle(DatosParaNuevoCicloQuery consulta, CancellationToken ct) =>
        ObtenerProgramaAutorizadoAsync(consulta.ProgramaId, requiereVigente: true, ct);

    public async Task<Result<IReadOnlyList<PeriodoParaCiclo>>> Handle(PeriodosParaNuevoCicloQuery consulta, CancellationToken ct)
    {
        var programa = await ObtenerProgramaAutorizadoAsync(consulta.ProgramaId, requiereVigente: true, ct);
        if (programa.EsFallido)
            return programa.Error;

        try
        {
            return Result.Exito(await periodos.ListarAsync(ct));
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && (ex is HttpRequestException or TimeoutException or TaskCanceledException))
        {
            return Error.ServicioNoDisponible("Area7.NoDisponible", "Calendario académico no está disponible en este momento.");
        }
    }

    public async Task<Result<CicloDetalleDto>> Handle(ObtenerCicloQuery consulta, CancellationToken ct)
    {
        var ciclo = await ciclos.ObtenerPorIdAsync(consulta.CicloId, ct);
        if (ciclo is null)
            return CicloNoEncontrado;

        if (!consulta.ServicioInterno)
        {
            var programa = await ObtenerProgramaAutorizadoAsync(ciclo.ProgramaId, requiereVigente: false, ct);
            if (programa.EsFallido)
                return programa.Error;
        }

        return CicloDetalleDto.Desde(ciclo, reloj.AhoraUtc);
    }

    public async Task<Result<CicloDetalleDto>> Handle(PublicarCicloCommand comando, CancellationToken ct)
    {
        var programa = await ObtenerProgramaAutorizadoAsync(comando.ProgramaId, requiereVigente: true, ct);
        if (programa.EsFallido)
            return programa.Error;
        var permiso = await AutorizarPermisoAsync(programa.Valor.Id, PermisosDePostulaciones.PublicarConvocatorias, ct);
        if (permiso.EsFallido)
            return permiso.Error;

        var datos = comando.Datos;
        var validacion = await ValidarAsync(programa.Valor, datos, null, ct);
        if (validacion.EsFallido)
            return validacion.Error;

        var v = validacion.Valor;
        var ciclo = CicloPostulacion.Publicar(programa.Valor.Id, programa.Valor.Estado, v.Periodo.Codigo,
            v.Ventana, v.Cupo, v.Criterios, datos.Documentos ?? [], programa.Valor.Elegibilidad,
            v.Ahora, datos.AperturaInmediata, v.Periodo.Id);
        if (ciclo.EsFallido)
            return ciclo.Error;

        await ciclos.AgregarAsync(ciclo.Valor, usuario.CuentaId!, ct);
        return CicloDetalleDto.Desde(ciclo.Valor, v.Ahora);
    }

    public async Task<Result<CicloDetalleDto>> Handle(ModificarCicloCommand comando, CancellationToken ct)
    {
        var ciclo = await ciclos.ObtenerPorIdAsync(comando.CicloId, ct);
        if (ciclo is null)
            return CicloNoEncontrado;

        var programa = await ObtenerProgramaAutorizadoAsync(ciclo.ProgramaId, requiereVigente: true, ct);
        if (programa.EsFallido)
            return programa.Error;
        var permiso = await AutorizarPermisoAsync(programa.Valor.Id, PermisosDePostulaciones.PublicarConvocatorias, ct);
        if (permiso.EsFallido)
            return permiso.Error;
        if (!ciclo.PuedeEditar(reloj.AhoraUtc))
            return CicloPostulacion.ErrorReglaNoEditable;

        var datos = comando.Datos;
        var validacion = await ValidarAsync(programa.Valor, datos, ciclo.Id, ct);
        if (validacion.EsFallido)
            return validacion.Error;

        var v = validacion.Valor;
        var cambio = ciclo.Modificar(v.Ventana, v.Cupo, v.Criterios, datos.Documentos ?? [], v.Ahora,
            v.Periodo.Id, v.Periodo.Codigo, datos.AperturaInmediata);
        if (cambio.EsFallido)
            return cambio.Error;

        await ciclos.ActualizarAsync(ciclo, usuario.CuentaId!, ct);
        return CicloDetalleDto.Desde(ciclo, v.Ahora);
    }

    private async Task<Result<ProgramaParaCiclo>> ObtenerProgramaAutorizadoAsync(
        Guid id, bool requiereVigente, CancellationToken ct)
    {
        ProgramaParaCiclo? programa;
        try
        {
            programa = await programas.ObtenerAsync(id, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && (ex is HttpRequestException or TimeoutException or TaskCanceledException))
        {
            return Error.ServicioNoDisponible("Area3.NoDisponible", "Programas no está disponible en este momento.");
        }
        if (programa is null)
            return Error.NoEncontrado("Programa.NoEncontrado", "No se encontró el programa.");
        if (!usuario.EsCoordinador || !Guid.TryParse(usuario.CuentaId, out var idCoordinador)
            || idCoordinador != programa.CoordinadorId)
        {
            return Error.Prohibido("Ciclo.CoordinadorNoAutorizado", "No es el coordinador responsable del programa.");
        }
        if (requiereVigente && !string.Equals(programa.Estado, "Vigente", StringComparison.OrdinalIgnoreCase))
            return Error.ReglaDeNegocio("Ciclo.ProgramaNoVigente",
                $"El programa está en estado {programa.Estado}. La Dirección debe aprobarlo antes de publicar un ciclo.");

        return programa;
    }

    private async Task<Result> AutorizarPermisoAsync(Guid programaId, string permiso, CancellationToken ct)
    {
        if (autorizacion is null)
            return Result.Exito();
        if (!Guid.TryParse(usuario.CuentaId, out var usuarioId) || usuarioId == Guid.Empty)
            return Result.Fallo(AutorizacionErrors.SinPermiso);

        Result<ContextoDeAutorizacion> accesoResultado;
        try
        {
            accesoResultado = await autorizacion.ObtenerAsync(usuarioId, usuario.RolParaAutorizacion(), ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested
            && ex is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            return Result.Fallo(AutorizacionErrors.NoDisponible);
        }
        if (accesoResultado.EsFallido)
            return Result.Fallo(accesoResultado.Error);
        var acceso = accesoResultado.Valor;
        if (!acceso.Activo
            || !acceso.Tiene(permiso)
            || !acceso.CubrePrograma(programaId))
            return Result.Fallo(AutorizacionErrors.SinPermiso);
        return Result.Exito();
    }

    private async Task<Result<DatosValidados>> ValidarAsync(
        ProgramaParaCiclo programa, DatosDeCiclo datos, Guid? excluir, CancellationToken ct)
    {
        var cupo = Cupo.Crear(datos.Cupo, programa.CupoDisponible, programa.CupoTotal,
            programa.OfertasVigentes, programa.BecasVigentes);
        if (cupo.EsFallido)
            return cupo.Error;
        var criterios = CriteriosAdicionales.Crear(datos.PromedioMinimo, datos.UmbralIngreso);
        if (criterios.EsFallido)
            return criterios.Error;

        if (datos.PeriodoAcademicoId == Guid.Empty)
            return Error.Validacion("Ciclo.PeriodoNoRegistrado", "Seleccione un periodo académico registrado.");

        PeriodoParaCiclo? periodo;
        try
        {
            periodo = await periodos.ObtenerAsync(datos.PeriodoAcademicoId, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && (ex is HttpRequestException or TimeoutException or TaskCanceledException))
        {
            return Error.ServicioNoDisponible("Area7.NoDisponible", "Calendario no está disponible en este momento.");
        }
        if (periodo is null)
            return Error.Validacion("Ciclo.PeriodoNoRegistrado", "Seleccione un periodo académico registrado.");

        var ahora = reloj.AhoraUtc;
        var ventana = VentanaCiclo.Crear(datos.Apertura, datos.Cierre, datos.LimiteSubsanacion, ahora, datos.AperturaInmediata);
        if (ventana.EsFallido)
            return ventana.Error;

        var superpuesto = await ciclos.BuscarSuperpuestoAsync(programa.Id, ventana.Valor, excluir, ct);
        if (superpuesto is not null)
            return Error.ReglaDeNegocio("Ciclo.VentanaSuperpuesta", $"La ventana se superpone con el ciclo existente {superpuesto}.");

        return new DatosValidados(periodo, ventana.Valor, cupo.Valor, criterios.Valor, ahora);
    }

    private sealed record DatosValidados(PeriodoParaCiclo Periodo, VentanaCiclo Ventana, Cupo Cupo,
        CriteriosAdicionales Criterios, DateTimeOffset Ahora);
}

public sealed class SincronizarEstadoCicloHandler(IRepositorioDeCiclos ciclos, IReloj reloj)
    : IRequestHandler<SincronizarEstadoCicloCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(SincronizarEstadoCicloCommand comando, CancellationToken ct)
    {
        var ciclo = await ciclos.ObtenerPorIdAsync(comando.CicloId, ct);
        if (ciclo is null)
            return false;

        var ahora = reloj.AhoraUtc;
        var anterior = ciclo.Estado;
        ciclo.Abrir(ahora);
        ciclo.Cerrar(ahora);
        if (anterior == ciclo.Estado)
            return false;

        await ciclos.ActualizarAsync(ciclo, "Sistema", ct);
        return true;
    }
}
