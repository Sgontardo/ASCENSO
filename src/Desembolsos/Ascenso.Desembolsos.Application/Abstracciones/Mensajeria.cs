using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Abstracciones;

/// <summary>Marcador común de los comandos: lo usa TransaccionBehavior para saber a quién abrirle transacción.</summary>
public interface IComandoBase { }

public interface IComando : IRequest<Result>, IComandoBase { }

public interface IComando<TRespuesta> : IRequest<Result<TRespuesta>>, IComandoBase { }

public interface IConsulta<TRespuesta> : IRequest<Result<TRespuesta>> { }
