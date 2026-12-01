using System.Collections.Concurrent;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.Extensions.Logging;

namespace Ascenso.Desembolsos.Integration.Tests.Api;

/// <summary>Captura todo lo que la API escribe en el log, para leer el código OTP simulado y comprobar que no se filtra nada.</summary>
public sealed class CapturaDeLogs : ILoggerProvider
{
    private readonly ConcurrentQueue<string> _mensajes = new();

    public IReadOnlyList<string> Mensajes => _mensajes.ToArray();

    public ILogger CreateLogger(string categoryName) => new Registro(_mensajes);

    public void Dispose() { }

    private sealed class Registro : ILogger
    {
        private readonly ConcurrentQueue<string> _mensajes;
        public Registro(ConcurrentQueue<string> mensajes) => _mensajes = mensajes;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            _mensajes.Enqueue(formatter(state, exception) + (exception is null ? "" : " " + exception));
    }
}

/// <summary>Palancas de prueba: servicio OTP caído y barrera para forzar dos confirmaciones simultáneas.</summary>
public sealed class ControlDeOtp
{
    private int _esperados;
    private int _llegados;
    private TaskCompletionSource _todosLlegaron = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public volatile bool Caido;

    /// <summary>Con n > 0, cada validación exitosa espera a que lleguen n. Con 0 se desarma.</summary>
    public void ArmarBarrera(int participantes)
    {
        _llegados = 0;
        _todosLlegaron = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _esperados = participantes;
    }

    public async Task EsperarBarreraAsync(CancellationToken ct)
    {
        if (_esperados == 0) return;
        if (Interlocked.Increment(ref _llegados) >= _esperados) _todosLlegaron.TrySetResult();
        await _todosLlegaron.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
    }
}

/// <summary>
/// Decora al simulado. La barrera va DESPUÉS de validar el código y el handler carga el agregado ANTES de validarlo,
/// así que ambas peticiones tienen el mismo xmin cuando la primera guarda.
/// </summary>
public sealed class OtpControlable : IServicioOtp
{
    private readonly IServicioOtp _interno;
    private readonly ControlDeOtp _control;

    public OtpControlable(IServicioOtp interno, ControlDeOtp control)
    {
        _interno = interno;
        _control = control;
    }

    public Task<Result<EmisionDeOtp>> EmitirAsync(
        Guid actorId, string proposito, string huella, CancellationToken ct) =>
        _control.Caido
            ? Task.FromResult(Result.Fallo<EmisionDeOtp>(OtpErrors.ServicioNoDisponible()))
            : _interno.EmitirAsync(actorId, proposito, huella, ct);

    public async Task<Result<ComprobanteOtp>> ValidarAsync(
        Guid actorId, string proposito, string huella, string codigo, CancellationToken ct)
    {
        if (_control.Caido)
            return Result.Fallo<ComprobanteOtp>(OtpErrors.ServicioNoDisponible());

        var resultado = await _interno.ValidarAsync(actorId, proposito, huella, codigo, ct);
        if (resultado.EsExito) await _control.EsperarBarreraAsync(ct);
        return resultado;
    }
}
