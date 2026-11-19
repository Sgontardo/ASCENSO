using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Ascenso.Evaluacion.Application.Tests.Apoyo;

/// <summary>Usuario actual configurable para las pruebas.</summary>
internal sealed class UsuarioDePrueba : IUsuarioActual
{
    public UsuarioId Id { get; init; } = UsuarioId.Nuevo();
    public string Rol { get; init; } = "Coordinador";
    public IReadOnlySet<ProgramaId> ProgramasACargo { get; init; } = new HashSet<ProgramaId>();
    public bool Tiene2FA { get; init; } = true;

    public static UsuarioDePrueba CoordinadorDe(params ProgramaId[] programas) =>
        new() { ProgramasACargo = programas.ToHashSet() };
}

internal sealed class RelojFijo : IReloj
{
    public static readonly DateTimeOffset Momento = new(2026, 11, 18, 10, 0, 0, TimeSpan.Zero);
    public DateTimeOffset Ahora => Momento;
}

internal sealed class CorrelacionFija : ICorrelacion
{
    public string Id => "corr-prueba";
}

/// <summary>Logger que guarda en memoria lo que se registra.</summary>
internal sealed class LoggerEnMemoria<T> : ILogger<T>
{
    public List<(LogLevel Nivel, string Mensaje)> Entradas { get; } = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter) => Entradas.Add((logLevel, formatter(state, exception)));
}

/// <summary>Comando de prueba sobre un programa.</summary>
internal sealed record ComandoDePrueba(Guid ProgramaId, string Dato = "ok")
    : IRequest<Result<int>>, IComando, IRequiereProgramaACargo;

/// <summary>Consulta de prueba sin programa.</summary>
internal sealed record ConsultaDePrueba : IRequest<Result>, IConsulta;
