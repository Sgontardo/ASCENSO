using Ascenso.Desembolsos.Application.Abstracciones;

namespace Ascenso.Desembolsos.Application.DatosDePago;

public sealed record ObtenerHistorialDeDatosDePago(
    bool ComoFinanzas = false,
    Guid? BecarioIdObjetivo = null) : IConsulta<HistorialDatosDePagoDto>;
