using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.Abstracciones;

/// <summary>Marcador para solicitudes que modifican estado y deben ejecutarse dentro de una transacción.</summary>
public interface IComandoTransaccional;

/// <summary>Comando de escritura que devuelve <see cref="Result"/>.</summary>
public interface IComando : IRequest<Result>, IComandoTransaccional;

/// <summary>Comando de escritura que devuelve <see cref="Result{T}"/>.</summary>
public interface IComando<TRespuesta> : IRequest<Result<TRespuesta>>, IComandoTransaccional;

/// <summary>Consulta de solo lectura que devuelve <see cref="Result{T}"/> sin abrir transacción.</summary>
public interface IConsulta<TRespuesta> : IRequest<Result<TRespuesta>>;
