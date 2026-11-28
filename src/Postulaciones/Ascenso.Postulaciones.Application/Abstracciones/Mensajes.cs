using Ascenso.Postulaciones.Domain.Comun;
using MediatR;

namespace Ascenso.Postulaciones.Application.Abstracciones;

public interface IComando<TRespuesta> : IRequest<Result<TRespuesta>> { }

public interface IConsulta<TRespuesta> : IRequest<Result<TRespuesta>> { }
