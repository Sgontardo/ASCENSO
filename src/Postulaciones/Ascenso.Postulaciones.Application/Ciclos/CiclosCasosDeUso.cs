using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Comun;
using MediatR;

namespace Ascenso.Postulaciones.Application.Ciclos;

public interface IRepositorioDeCiclos
{
    Task<CicloPostulacion?> ObtenerPorIdAsync(Guid cicloId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<(Guid CicloId, VentanaCiclo Ventana)>> ObtenerVentanasPorProgramaAsync(
        Guid programaId, Guid? excluirCicloId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CicloPostulacion>> ObtenerParaAbrirOCerrarAsync(
        DateTimeOffset ahora, CancellationToken cancellationToken = default);
    Task AgregarAsync(CicloPostulacion ciclo, CancellationToken cancellationToken = default);
    Task ActualizarAsync(CicloPostulacion ciclo, CancellationToken cancellationToken = default);
}

public sealed record PublicarCicloCommand(
    Guid ProgramaId,
    string PeriodoAcademico,
    DateTimeOffset Apertura,
    DateTimeOffset Cierre,
    DateTimeOffset LimiteSubsanacion,
    int Cupo,
    decimal? PromedioMinimo,
    decimal? UmbralIngreso,
    IReadOnlyList<DocumentoRequerido> Documentos,
    bool AperturaInmediata) : IComando<Guid>;

public sealed class PublicarCicloCommandHandler(
    IContextoDeUsuario usuario,
    IRepositorioDeCiclos ciclos,
    IProgramas programas,
    IReloj reloj)
    : IRequestHandler<PublicarCicloCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(PublicarCicloCommand request, CancellationToken cancellationToken)
    {
        if (!usuario.ProgramasAutorizados.Contains(request.ProgramaId))
            return Error.Prohibido("Ciclo.CoordinadorNoAutorizado", "No es el coordinador responsable de este programa.");

        var programa = await programas.ObtenerProgramaAsync(request.ProgramaId, cancellationToken);
        if (programa is null)
            return Error.NoEncontrado("Programa.NoEncontrado", "No se encontró el programa.");

        var ventanaRes = VentanaCiclo.Crear(
            request.Apertura, request.Cierre, request.LimiteSubsanacion, reloj.AhoraUtc, request.AperturaInmediata);
        if (ventanaRes.EsFallido)
            return Result.Fallo<Guid>(ventanaRes.Error);

        var existentes = await ciclos.ObtenerVentanasPorProgramaAsync(request.ProgramaId, null, cancellationToken);
        var supRes = PoliticaVentanaSinSuperposicion.Validar(ventanaRes.Valor, existentes);
        if (supRes.EsFallido)
            return Result.Fallo<Guid>(supRes.Error);

        var cupoRes = Cupo.Crear(request.Cupo, 100);
        if (cupoRes.EsFallido)
            return Result.Fallo<Guid>(cupoRes.Error);

        var critRes = CriteriosAdicionales.Crear(request.PromedioMinimo, request.UmbralIngreso);
        if (critRes.EsFallido)
            return Result.Fallo<Guid>(critRes.Error);

        var elegibilidad = new ElegibilidadHeredada(
            Array.Empty<Guid>(), Array.Empty<Guid>(), programa.Cobertura.ToString(), "4 semestres");

        var cicloRes = CicloPostulacion.Publicar(
            request.ProgramaId, programa.Estado, request.PeriodoAcademico,
            ventanaRes.Valor, cupoRes.Valor, critRes.Valor,
            request.Documentos, elegibilidad, reloj.AhoraUtc, request.AperturaInmediata);

        if (cicloRes.EsFallido)
            return Result.Fallo<Guid>(cicloRes.Error);

        await ciclos.AgregarAsync(cicloRes.Valor, cancellationToken);
        return cicloRes.Valor.Id;
    }
}

public sealed record AbrirCicloCommand(Guid CicloId) : IComando<bool>;

public sealed class AbrirCicloCommandHandler(IRepositorioDeCiclos ciclos, IReloj reloj)
    : IRequestHandler<AbrirCicloCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(AbrirCicloCommand request, CancellationToken cancellationToken)
    {
        var ciclo = await ciclos.ObtenerPorIdAsync(request.CicloId, cancellationToken);
        if (ciclo is null)
            return Error.NoEncontrado("Ciclo.NoEncontrado", "No se encontró el ciclo.");

        ciclo.Abrir(reloj.AhoraUtc);
        await ciclos.ActualizarAsync(ciclo, cancellationToken);
        return true;
    }
}

public sealed record CerrarCicloCommand(Guid CicloId) : IComando<bool>;

public sealed class CerrarCicloCommandHandler(IRepositorioDeCiclos ciclos, IReloj reloj)
    : IRequestHandler<CerrarCicloCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(CerrarCicloCommand request, CancellationToken cancellationToken)
    {
        var ciclo = await ciclos.ObtenerPorIdAsync(request.CicloId, cancellationToken);
        if (ciclo is null)
            return Error.NoEncontrado("Ciclo.NoEncontrado", "No se encontró el ciclo.");

        ciclo.Cerrar(reloj.AhoraUtc);
        await ciclos.ActualizarAsync(ciclo, cancellationToken);
        return true;
    }
}

public sealed record CicloDetalleDto(
    Guid Id, Guid ProgramaId, string Periodo,
    DateTimeOffset Apertura, DateTimeOffset Cierre, DateTimeOffset LimiteSubsanacion,
    string Estado);

public sealed record ObtenerCicloQuery(Guid CicloId) : IConsulta<CicloDetalleDto>;

public sealed class ObtenerCicloQueryHandler(IRepositorioDeCiclos ciclos)
    : IRequestHandler<ObtenerCicloQuery, Result<CicloDetalleDto>>
{
    public async Task<Result<CicloDetalleDto>> Handle(ObtenerCicloQuery request, CancellationToken cancellationToken)
    {
        var ciclo = await ciclos.ObtenerPorIdAsync(request.CicloId, cancellationToken);
        if (ciclo is null)
            return Error.NoEncontrado("Ciclo.NoEncontrado", "No se encontró el ciclo.");

        return new CicloDetalleDto(
            ciclo.Id, ciclo.ProgramaId, ciclo.PeriodoAcademico,
            ciclo.Ventana.Apertura, ciclo.Ventana.Cierre, ciclo.Ventana.LimiteSubsanacion,
            ciclo.Estado.ToString());
    }
}
