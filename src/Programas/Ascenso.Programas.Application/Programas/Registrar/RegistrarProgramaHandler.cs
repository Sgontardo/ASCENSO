using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Programas.Registrar;

/// <summary>
/// Manejador del caso de uso de registro de un programa de becas (2.3.1, design.md §3.5).
/// Orquesta la validación de dependencias externas (periodo, coordinador, unicidad, donantes),
/// invoca la fábrica del agregado y despacha bitácora y notificación al coordinador.
/// </summary>
public class RegistrarProgramaHandler
    : IRequestHandler<RegistrarProgramaCommand, Result<ProgramaRegistradoDto>>
{
    private readonly IProgramaRepository _programas;
    private readonly IPeriodoAcademicoReader _periodos;
    private readonly IDonanteReader _donantes;
    private readonly IUsuarioReader _usuarios;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IBitacora _bitacora;
    private readonly INotificador _notificador;
    private readonly IBandejaDeSalida _bandeja;

    public RegistrarProgramaHandler(
        IProgramaRepository programas,
        IPeriodoAcademicoReader periodos,
        IDonanteReader donantes,
        IUsuarioReader usuarios,
        IUsuarioActual actual,
        IReloj reloj,
        IBitacora bitacora,
        INotificador notificador,
        IBandejaDeSalida bandeja)
    {
        _programas = programas;
        _periodos = periodos;
        _donantes = donantes;
        _usuarios = usuarios;
        _actual = actual;
        _reloj = reloj;
        _bitacora = bitacora;
        _notificador = notificador;
        _bandeja = bandeja;
    }

    public async Task<Result<ProgramaRegistradoDto>> Handle(
        RegistrarProgramaCommand cmd,
        CancellationToken ct)
    {
        // 1. Validar que el periodo académico exista
        if (!await _periodos.ExisteAsync(cmd.PeriodoInicioId, ct))
            return Result.Failure<ProgramaRegistradoDto>(ProgramaErrors.PeriodoInexistente);

        // 2. Validar que el usuario asignado tenga rol Coordinador de programa
        if (!await _usuarios.EsCoordinadorAsync(cmd.CoordinadorId, ct))
            return Result.Failure<ProgramaRegistradoDto>(ProgramaErrors.CoordinadorInvalido);

        // 3. Validar unicidad del nombre en el periodo académico (CA-26.3 / FA-1)
        if (await _programas.ExisteNombreAsync(cmd.PeriodoInicioId, cmd.Nombre, ct))
            return Result.Failure<ProgramaRegistradoDto>(ProgramaErrors.NombreRepetido);

        // 4. Validar que los donantes estén registrados y activos (FA-3; HU-29, design decisión 5)
        var donantesIds = cmd.Aportes.Select(a => a.DonanteId).Distinct().ToList();
        var inactivos = await _donantes.ObtenerInactivosAsync(donantesIds, ct);
        if (inactivos.Count > 0)
            return Result.Failure<ProgramaRegistradoDto>(ProgramaErrors.DonanteInactivo);

        var activos = await _donantes.ObtenerActivosAsync(donantesIds, ct);
        if (donantesIds.Except(activos).Any())
            return Result.Failure<ProgramaRegistradoDto>(ProgramaErrors.DonanteNoRegistrado);

        // 5. Construcción de Value Objects
        var nombreResult = NombrePrograma.Crear(cmd.Nombre);
        if (nombreResult.EsFallo)
            return Result.Failure<ProgramaRegistradoDto>(nombreResult.Error);

        var cupoResult = Cupo.Crear(cmd.Cupo);
        if (cupoResult.EsFallo)
            return Result.Failure<ProgramaRegistradoDto>(cupoResult.Error);

        var duracionResult = DuracionEnPeriodos.Crear(cmd.DuracionPeriodos);
        if (duracionResult.EsFallo)
            return Result.Failure<ProgramaRegistradoDto>(duracionResult.Error);

        var coberturaResult = ConstruirCobertura(cmd.Cobertura);
        if (coberturaResult.EsFallo)
            return Result.Failure<ProgramaRegistradoDto>(coberturaResult.Error);

        // 6. Construir lista de aportes iniciales
        var nuevosAportes = new List<NuevoAporte>();
        foreach (var aporteDto in cmd.Aportes)
        {
            var dineroResult = Dinero.Crear(aporteDto.Monto);
            if (dineroResult.EsFallo)
                return Result.Failure<ProgramaRegistradoDto>(dineroResult.Error);

            nuevosAportes.Add(new NuevoAporte(aporteDto.DonanteId, dineroResult.Valor));
        }

        var ahora = _reloj.Ahora;

        // 7. Invocar la fábrica estática del Aggregate Root
        var programaResult = ProgramaDeBeca.Registrar(
            nombreResult.Valor,
            cmd.Descripcion,
            cmd.PeriodoInicioId,
            coberturaResult.Valor,
            cupoResult.Valor,
            duracionResult.Valor,
            cmd.PermiteAcumulacion,
            cmd.ExigeCompromiso,
            cmd.CoordinadorId,
            nuevosAportes,
            ahora);

        if (programaResult.EsFallo)
            return Result.Failure<ProgramaRegistradoDto>(programaResult.Error);

        var programa = programaResult.Valor;

        // 8. Persistir en el repositorio
        await _programas.AgregarAsync(programa, ct);

        // 9. Registrar en la bitácora de auditoría (RN-03, specs/bitacora-auditoria.spec.md)
        await _bitacora.RegistrarAsync(new BitacoraEntry(
            Evento: "ProgramaDeBecaRegistrado",
            ActorId: _actual.UsuarioId,
            ActorRol: _actual.Rol,
            FechaHora: ahora,
            AgregadoId: programa.Id,
            Justificacion: "Registro inicial de programa de becas por la Dirección de la Fundación.",
            Datos: new
            {
                programa.Id,
                Nombre = programa.Nombre.Valor,
                programa.PeriodoInicioId,
                Cobertura = programa.Cobertura.Tipo.ToString(),
                Cupo = programa.Cupo.Valor,
                PresupuestoTotal = programa.PresupuestoTotal.Valor,
                programa.CoordinadorId
            }), ct);

        // Cambio técnico (design decisión 6): el evento sale del servicio por el outbox, en esta misma transacción.
        await _bandeja.EntregarEventosAsync(programa, _actual, ct);

        // 10. Notificar al Coordinador responsable (CA-26.5)
        // Regla: si falla la notificación, el registro sigue válido y se encola/reintenta (2.3.9)
        try
        {
            await _notificador.NotificarCoordinadorAsync(
                programa.CoordinadorId,
                programa.Nombre.Valor,
                "Completar la configuración del programa de becas (HU-27).",
                ct);
        }
        catch
        {
            // Falla del notificador no revierte el registro de negocio
        }

        return Result.Success(ProgramaRegistradoDto.Desde(programa));
    }

    private static Result<Cobertura> ConstruirCobertura(CoberturaDto dto)
    {
        return dto.Tipo switch
        {
            TipoCobertura.Total => Result.Success(Cobertura.Total()),
            TipoCobertura.Parcial => dto.Porcentaje.HasValue
                ? Cobertura.Parcial(dto.Porcentaje.Value)
                : Result.Failure<Cobertura>(ProgramaErrors.PorcentajeInvalido),
            TipoCobertura.MontoFijo => dto.MontoFijo.HasValue
                ? Dinero.Crear(dto.MontoFijo.Value) is { EsExito: true } dinero
                    ? Cobertura.MontoFijo(dinero.Valor)
                    : Result.Failure<Cobertura>(ProgramaErrors.MontoFijoInvalido)
                : Result.Failure<Cobertura>(ProgramaErrors.MontoFijoInvalido),
            _ => Result.Failure<Cobertura>(new Error("Cobertura.TipoDesconocido", "Tipo de cobertura no reconocido."))
        };
    }
}

/// <summary>
/// Clase explícita con el nombre solicitado en los requisitos de HU-26 para RegistrarProgramaDeBecaCommandHandler.
/// </summary>
public sealed class RegistrarProgramaDeBecaCommandHandler
    : IRequestHandler<RegistrarProgramaDeBecaCommand, Result<ProgramaRegistradoDto>>
{
    private readonly RegistrarProgramaHandler _handler;

    public RegistrarProgramaDeBecaCommandHandler(RegistrarProgramaHandler handler)
    {
        _handler = handler;
    }

    public Task<Result<ProgramaRegistradoDto>> Handle(
        RegistrarProgramaDeBecaCommand cmd,
        CancellationToken ct) => _handler.Handle(cmd, ct);
}
