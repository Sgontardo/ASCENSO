using Ascenso.Desembolsos.Application.Abstracciones;

namespace Ascenso.Desembolsos.Application.DatosDePago;

/// <summary>Sin parámetros: el becario sale del token, nunca de la URL ni del body.</summary>
public sealed record ObtenerMisDatosDePago : IConsulta<DatosDePagoDto>;
