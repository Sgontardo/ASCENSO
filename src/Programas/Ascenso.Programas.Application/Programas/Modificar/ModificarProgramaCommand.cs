using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Programas.Registrar;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Programas.Modificar;

[RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]
public sealed record ModificarProgramaCommand(
    Guid ProgramaId,
    string Nombre,
    string? Descripcion,
    CoberturaDto Cobertura,
    int Cupo,
    int DuracionPeriodos,
    bool PermiteAcumulacion,
    bool ExigeCompromiso,
    string Justificacion) : IRequest<Result>, ICommand;

public sealed class ModificarProgramaHandler : IRequestHandler<ModificarProgramaCommand, Result>
{
    private readonly IProgramaRepository _programas;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IBitacora _bitacora;
    private readonly IBandejaDeSalida _bandeja;

    public ModificarProgramaHandler(
        IProgramaRepository programas,
        IUsuarioActual actual,
        IReloj reloj,
        IBitacora bitacora,
        IBandejaDeSalida bandeja)
    {
        _programas = programas;
        _actual = actual;
        _reloj = reloj;
        _bitacora = bitacora;
        _bandeja = bandeja;
    }

    public async Task<Result> Handle(ModificarProgramaCommand cmd, CancellationToken ct)
    {
        var programa = await _programas.ObtenerPorIdAsync(cmd.ProgramaId, ct);
        if (programa == null)
            return Result.Failure(new Error("Programa.NoEncontrado", "El programa de becas no existe."));

        // Si cambió el nombre, validar unicidad en el periodo
        if (!string.Equals(programa.Nombre.Valor, cmd.Nombre, StringComparison.OrdinalIgnoreCase))
        {
            if (await _programas.ExisteNombreAsync(programa.PeriodoInicioId, cmd.Nombre, ct))
                return Result.Failure(ProgramaErrors.NombreRepetido);
        }

        var nombreResult = NombrePrograma.Crear(cmd.Nombre);
        if (nombreResult.EsFallo)
            return Result.Failure(nombreResult.Error);

        var cupoResult = Cupo.Crear(cmd.Cupo);
        if (cupoResult.EsFallo)
            return Result.Failure(cupoResult.Error);

        var duracionResult = DuracionEnPeriodos.Crear(cmd.DuracionPeriodos);
        if (duracionResult.EsFallo)
            return Result.Failure(duracionResult.Error);

        var coberturaResult = ConstruirCobertura(cmd.Cobertura);
        if (coberturaResult.EsFallo)
            return Result.Failure(coberturaResult.Error);

        var ahora = _reloj.Ahora;
        var nombreAnterior = programa.Nombre.Valor;

        // Modificar invoca la protección de invariantes del agregado (FA-5, FA-5b)
        var modificadoResult = programa.Modificar(
            nombreResult.Valor,
            cmd.Descripcion,
            coberturaResult.Valor,
            cupoResult.Valor,
            duracionResult.Valor,
            cmd.PermiteAcumulacion,
            cmd.ExigeCompromiso,
            ahora);

        if (modificadoResult.EsFallo)
            return Result.Failure(modificadoResult.Error);

        await _bitacora.RegistrarAsync(new BitacoraEntry(
            Evento: "ProgramaDeBecaModificado",
            ActorId: _actual.UsuarioId,
            ActorRol: _actual.Rol,
            FechaHora: ahora,
            AgregadoId: programa.Id,
            Justificacion: cmd.Justificacion,
            Datos: new
            {
                NombreAnterior = nombreAnterior,
                NombreNuevo = programa.Nombre.Valor,
                Cupo = programa.Cupo.Valor
            }), ct);

        // Cambio técnico (design decisión 6): el evento sale del servicio por el outbox, en esta misma transacción.
        await _bandeja.EntregarEventosAsync(programa, _actual, ct);

        return Result.Success();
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
