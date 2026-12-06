using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using FluentValidation;
using MediatR;

namespace Ascenso.Comunicaciones.Application.Recordatorios;

/// <summary>Abre, cumple o anula los plazos que indica un evento de otra área. Idempotente; devuelve cuántos tocó.</summary>
public sealed record AplicarEventoDePlazos(Guid EventoId, string Tipo, JsonElement Contenido) : IRequest<Result<int>>, IComando;

/// <summary>Si hoy toca recordar el plazo, crea la notificación y anota la antelación. Devuelve si recordó.</summary>
public sealed record RecordarPlazo(Guid PlazoId) : IRequest<Result<bool>>, IComando;

/// <summary>El Coordinador del programa o la Dirección cambian los días de antelación (FA-2, CA-63.3).</summary>
public sealed record CambiarAntelacionesDelPrograma(Guid ProgramaId, IReadOnlyList<int>? Dias)
    : IRequest<Result<PoliticaDeComunicacionDto>>, IComando;

internal sealed class ValidadorDeCambioDeAntelaciones : AbstractValidator<CambiarAntelacionesDelPrograma>
{
    public ValidadorDeCambioDeAntelaciones()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("Indique el programa.");
        RuleFor(c => c.Dias).NotNull().WithMessage(RecordatoriosErrors.CantidadDeAntelacionesInvalida.Descripcion);
    }
}

internal sealed class ManejadoresDeRecordatorios :
    IRequestHandler<AplicarEventoDePlazos, Result<int>>,
    IRequestHandler<RecordarPlazo, Result<bool>>,
    IRequestHandler<CambiarAntelacionesDelPrograma, Result<PoliticaDeComunicacionDto>>
{
    private const string RolDireccion = "Direccion";
    private const string RolCoordinador = "Coordinador";

    private readonly CatalogoDePlazos _catalogo;
    private readonly IPlazosRepository _plazos;
    private readonly IPoliticasDeComunicacionRepository _politicas;
    private readonly CreadorDeNotificaciones _creador;
    private readonly IDirectorioDeDestinatarios _directorio;
    private readonly IHorarioDeLaFundacion _horario;
    private readonly IUsuarioActual _usuario;
    private readonly IReloj _reloj;

    public ManejadoresDeRecordatorios(CatalogoDePlazos catalogo, IPlazosRepository plazos,
        IPoliticasDeComunicacionRepository politicas, INotificacionesRepository notificaciones,
        IDirectorioDeDestinatarios directorio, ICanalesDelPrograma canalesDelPrograma, IHorarioDeLaFundacion horario,
        IUsuarioActual usuario, IReloj reloj)
    {
        _catalogo = catalogo;
        _plazos = plazos;
        _politicas = politicas;
        _directorio = directorio;
        _horario = horario;
        _usuario = usuario;
        _reloj = reloj;
        _creador = new CreadorDeNotificaciones(notificaciones, directorio, canalesDelPrograma, reloj);
    }

    public async Task<Result<int>> Handle(AplicarEventoDePlazos comando, CancellationToken ct)
    {
        IReadOnlyList<AccionSobrePlazo> acciones;
        try
        {
            acciones = _catalogo.Traducir(comando.Tipo, comando.Contenido);
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException)
        {
            return Error.Validacion(ex.Message); // evento ilegible: no se reintenta
        }

        var ahora = _reloj.Ahora;
        var tocados = 0;
        foreach (var accion in acciones)
        {
            var pendientes = await _plazos.PendientesDeAsync(accion.Tipo, accion.ReferenciaId, ct);
            switch (accion.Operacion)
            {
                case OperacionSobrePlazo.Abrir when pendientes.Count > 0:
                    foreach (var plazo in pendientes)
                        plazo.Reprogramar(accion.FechaLimite, ahora);
                    break;
                case OperacionSobrePlazo.Abrir:
                    var nuevo = Plazo.Abrir(accion.Tipo, accion.TipoDeResponsable, accion.ResponsableId, accion.ReferenciaId,
                        accion.ProgramaId, accion.FechaLimite, ahora);
                    if (nuevo.EsFallo)
                        return nuevo.Error;
                    _plazos.Agregar(nuevo.Valor);
                    break;
                case OperacionSobrePlazo.Cumplir:
                    foreach (var plazo in pendientes)
                        plazo.Cumplir(ahora);
                    break;
                case OperacionSobrePlazo.Anular:
                    foreach (var plazo in pendientes)
                        plazo.Anular(ahora);
                    break;
            }
            tocados++;
        }
        return tocados;
    }

    public async Task<Result<bool>> Handle(RecordarPlazo comando, CancellationToken ct)
    {
        if (await _plazos.ObtenerAsync(new PlazoId(comando.PlazoId), ct) is not { } plazo)
            return RecordatoriosErrors.PlazoNoEncontrado;

        var ahora = _reloj.Ahora;
        var hoy = _horario.Hoy;
        var politica = await _politicas.ObtenerAsync(plazo.ProgramaId, ct) ?? PoliticaDeComunicacion.PorDefecto(plazo.ProgramaId, ahora);
        var fechaLimiteLocal = _horario.ALaHoraLocal(plazo.FechaLimite);
        if (plazo.DebeRecordarse(hoy, DateOnly.FromDateTime(fechaLimiteLocal.DateTime), politica.AntelacionesPara(hoy)) is not { } antelacion)
            return false;

        // La referencia del recordatorio es fija por plazo, fecha y antelación: si el proceso se reanuda, el índice
        // único de notificaciones impide duplicarlo (FA-4).
        var evento = new ReferenciaDeEvento(IdDelRecordatorio(plazo, antelacion), "RecordatorioDePlazo", ahora);
        var creada = await _creador.CrearAsync(ContenidoDeRecordatorios.Para(plazo, antelacion, fechaLimiteLocal),
            evento, new HashSet<(UsuarioId, string)>(), ct);
        if (creada.EsFallo)
            return creada.Error;

        plazo.RegistrarRecordatorio(antelacion, ahora);
        return true;
    }

    public async Task<Result<PoliticaDeComunicacionDto>> Handle(CambiarAntelacionesDelPrograma comando, CancellationToken ct)
    {
        var permiso = await PuedeConfigurar(comando.ProgramaId, ct);
        if (permiso.EsFallo)
            return permiso.Error;

        var ahora = _reloj.Ahora;
        var politica = await _politicas.ObtenerAsync(comando.ProgramaId, ct);
        if (politica is null)
        {
            politica = PoliticaDeComunicacion.PorDefecto(comando.ProgramaId, ahora);
            _politicas.Agregar(politica);
        }

        var cambio = politica.CambiarAntelaciones(comando.Dias, _horario.Hoy, ahora);
        return cambio.EsFallo ? cambio.Error : Dto(politica, _horario.Hoy);
    }

    /// <summary>La Dirección siempre; un Coordinador solo si es el responsable de ese programa.</summary>
    private async Task<Result> PuedeConfigurar(Guid programaId, CancellationToken ct)
    {
        if (_usuario.Rol == RolDireccion)
            return Result.Exito();
        if (_usuario.Rol != RolCoordinador)
            return Error.AccesoDenegado;

        var coordinadores = await _directorio.ResolverAsync(DestinatarioSolicitado.CoordinadorDe(programaId), ct);
        if (coordinadores.EsFallo)
            return coordinadores.Error;
        return coordinadores.Valor.Any(c => c.CuentaId == _usuario.Id) ? Result.Exito() : Error.AccesoDenegado;
    }

    internal static PoliticaDeComunicacionDto Dto(PoliticaDeComunicacion politica, DateOnly hoy) => new(
        politica.ProgramaId, politica.AntelacionesPara(hoy).Dias, politica.Antelaciones.Dias,
        politica.VigenteDesde > hoy ? politica.VigenteDesde : null);

    private static Guid IdDelRecordatorio(Plazo plazo, int antelacion)
    {
        var clave = Encoding.UTF8.GetBytes($"{plazo.Id.Valor:N}|{plazo.FechaLimite.UtcTicks}|{antelacion}");
        return new Guid(SHA256.HashData(clave).AsSpan(0, 16));
    }
}
