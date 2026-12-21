using System.Net;
using System.Text.Json;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Infrastructure;
using Ascenso.Comunicaciones.Infrastructure.Notificaciones;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Ascenso.Comunicaciones.Integration.Tests.Notificaciones;

/// <summary>Tarea 1.1: canal SMS, adaptadores HTTP/log y habilitación por programa.</summary>
public sealed class CanalesDeSmsTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private static Notificacion NotificacionPara(string? telefono, string queOcurrio = "Se pagó su desembolso.",
        string accion = "Revise su cuenta", string enlace = "/becas")
    {
        var destinatario = Destinatario.Crear(UsuarioId.Nuevo(), TipoDeDestinatario.Becario, "Ana", "ana@correo.com", telefono).Valor;
        var contenido = ContenidoDeNotificacion.Crear(queOcurrio, AccionEsperada.Crear(accion).Valor, enlace).Valor;
        return Notificacion.Crear("DesembolsoPagado", new ReferenciaDeEvento(Guid.NewGuid(), "DesembolsoPagado", Ahora),
            destinatario, contenido, new[] { Canal.Sms }, Guid.NewGuid(), Ahora).Valor;
    }

    [Fact]
    public async Task CanalDeSms_SinTelefonoDevuelveErrorEstandarYSinLlamarAlProveedor()
    {
        var proveedor = Substitute.For<ICanalSms>();
        var canal = new CanalDeSms(proveedor);
        var notificacion = NotificacionPara(telefono: null);

        var resultado = await canal.EnviarAsync(notificacion, "Desembolso pagado");

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Integracion.SmsSinTelefono");
        await proveedor.DidNotReceive().EnviarAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CanalDeSms_ConTelefonoEnviaTextoPlanoAcotadoAS320Caracteres()
    {
        var proveedor = Substitute.For<ICanalSms>();
        proveedor.EnviarAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito()));
        var canal = new CanalDeSms(proveedor);
        var notificacion = NotificacionPara("+58 (412) 123-4567", new string('x', 400), "Verifique el estado");

        var resultado = await canal.EnviarAsync(notificacion, "Desembolso pagado");

        resultado.EsExito.Should().BeTrue();
        await proveedor.Received(1).EnviarAsync("+584121234567",
            Arg.Is<string>(mensaje => mensaje.Length <= 320 && mensaje.StartsWith("ASCENSO · Desembolso pagado: ")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CanalDeSms_PropagaElFalloDelProveedor()
    {
        var proveedor = Substitute.For<ICanalSms>();
        var error = new Error("Integracion.SmsNoEnviado", "Proveedor caído.");
        proveedor.EnviarAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Fallo(error)));
        var canal = new CanalDeSms(proveedor);

        var resultado = await canal.EnviarAsync(NotificacionPara("04121234567"), "Título");

        resultado.Error.Should().Be(error);
    }

    [Fact]
    public async Task CanalSmsHttp_PosteaJsonConBearerSiHayApiKey()
    {
        var manejador = new ManejadorDeSms(HttpStatusCode.OK);
        var configuracion = Configuracion(new()
        {
            ["SMS_WEBHOOK_URL"] = "https://sms.prueba/enviar",
            ["SMS_API_KEY"] = "clave-secreta-sms"
        });
        var canal = new CanalSmsHttp(new HttpClient(manejador), configuracion);

        var resultado = await canal.EnviarAsync("+584121234567", "ASCENSO · Hola");

        resultado.EsExito.Should().BeTrue();
        var llamada = manejador.Llamadas.Should().ContainSingle().Subject;
        llamada.Metodo.Should().Be(HttpMethod.Post);
        llamada.Uri.Should().Be(new Uri("https://sms.prueba/enviar"));
        llamada.Autorizacion.Should().Be("Bearer clave-secreta-sms");
        using var cuerpo = JsonDocument.Parse(llamada.Cuerpo!);
        cuerpo.RootElement.GetProperty("telefono").GetString().Should().Be("+584121234567");
        cuerpo.RootElement.GetProperty("mensaje").GetString().Should().Be("ASCENSO · Hola");
    }

    [Fact]
    public async Task CanalSmsHttp_SinApiKeyNoAgregaCabeceraDeAutorizacion()
    {
        var manejador = new ManejadorDeSms(HttpStatusCode.Accepted);
        var configuracion = Configuracion(new() { ["SMS_WEBHOOK_URL"] = "https://sms.prueba/enviar" });
        var canal = new CanalSmsHttp(new HttpClient(manejador), configuracion);

        var resultado = await canal.EnviarAsync("04121234567", "mensaje");

        resultado.EsExito.Should().BeTrue();
        manejador.Llamadas.Should().ContainSingle().Which.Autorizacion.Should().BeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task CanalSmsHttp_RespuestaNoExitosaDevuelveSmsNoEnviado(HttpStatusCode estado)
    {
        var manejador = new ManejadorDeSms(estado);
        var configuracion = Configuracion(new() { ["SMS_WEBHOOK_URL"] = "https://sms.prueba/enviar" });
        var canal = new CanalSmsHttp(new HttpClient(manejador), configuracion);

        var resultado = await canal.EnviarAsync("04121234567", "mensaje");

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Integracion.SmsNoEnviado");
    }

    [Fact]
    public async Task CanalSmsHttp_ExcepcionDeRedOTimeoutDevuelveSmsNoEnviado()
    {
        var configuracion = Configuracion(new() { ["SMS_WEBHOOK_URL"] = "https://sms.prueba/enviar" });
        var porRed = new CanalSmsHttp(new HttpClient(new ManejadorQueLanza(new HttpRequestException("sin red"))), configuracion);
        var porTimeout = new CanalSmsHttp(new HttpClient(new ManejadorQueLanza(new TaskCanceledException("timeout"))), configuracion);

        (await porRed.EnviarAsync("04121234567", "mensaje")).Error.Codigo.Should().Be("Integracion.SmsNoEnviado");
        (await porTimeout.EnviarAsync("04121234567", "mensaje")).Error.Codigo.Should().Be("Integracion.SmsNoEnviado");
    }

    [Fact]
    public async Task CanalSmsEnLog_RegistraSinNumeroCompletoNiContenidoDelMensaje()
    {
        var logger = new RegistradorEnMemoria<CanalSmsEnLog>();
        var canal = new CanalSmsEnLog(logger);

        var resultado = await canal.EnviarAsync("+584121234567", "contenido confidencial del mensaje");

        resultado.EsExito.Should().BeTrue();
        var registro = logger.Registros.Should().ContainSingle().Subject;
        registro.Should().Contain("4567");
        registro.Should().NotContain("+584121234567").And.NotContain("4121234567")
            .And.NotContain("contenido confidencial");
    }

    [Fact]
    public async Task CanalesDelProgramaDesdeConfiguracion_LeeVariableDeEntornoConVariosSeparadores()
    {
        var programaA = Guid.NewGuid();
        var programaB = Guid.NewGuid();
        var configuracion = Configuracion(new()
        {
            ["NOTIFICACIONES_PROGRAMAS_CON_SMS"] = $"{programaA}; {programaB},{Guid.NewGuid()}"
        });
        var canales = new CanalesDelProgramaDesdeConfiguracion(configuracion);

        (await canales.AdicionalesAsync(programaA)).Should().Equal(Canal.Sms);
        (await canales.AdicionalesAsync(programaB)).Should().Equal(Canal.Sms);
        (await canales.AdicionalesAsync(Guid.NewGuid())).Should().BeEmpty();
        (await canales.AdicionalesAsync(null)).Should().BeEmpty();
    }

    [Fact]
    public async Task CanalesDelProgramaDesdeConfiguracion_LeeSeccionComoArregloYComoTexto()
    {
        var programaA = Guid.NewGuid();
        var programaB = Guid.NewGuid();
        var arreglo = new CanalesDelProgramaDesdeConfiguracion(Configuracion(new()
        {
            ["Notificaciones:ProgramasConSms:0"] = programaA.ToString(),
            ["Notificaciones:ProgramasConSms:1"] = programaB.ToString()
        }));
        var texto = new CanalesDelProgramaDesdeConfiguracion(Configuracion(new()
        {
            ["Notificaciones:ProgramasConSms"] = $"{programaA},{programaB}"
        }));

        (await arreglo.AdicionalesAsync(programaA)).Should().Equal(Canal.Sms);
        (await arreglo.AdicionalesAsync(programaB)).Should().Equal(Canal.Sms);
        (await texto.AdicionalesAsync(programaA)).Should().Equal(Canal.Sms);
        (await texto.AdicionalesAsync(programaB)).Should().Equal(Canal.Sms);
    }

    [Fact]
    public async Task CanalesDelProgramaDesdeConfiguracion_VaciaNoActivaSms()
    {
        var canales = new CanalesDelProgramaDesdeConfiguracion(Configuracion(new()));

        (await canales.AdicionalesAsync(Guid.NewGuid())).Should().BeEmpty();
    }

    [Theory]
    [InlineData("NOTIFICACIONES_PROGRAMAS_CON_SMS", "no-es-guid")]
    [InlineData("NOTIFICACIONES_PROGRAMAS_CON_SMS", "8a2c5d10-3b4e-4f61-8c70-00000000c0a1;invalido")]
    [InlineData("Notificaciones:ProgramasConSms", "8a2c5d10-3b4e-4f61-8c70-00000000c0a1,roto")]
    public void CanalesDelProgramaDesdeConfiguracion_TokenInvalidoFallaAlIniciar(string clave, string valor)
    {
        Action crear = () => new CanalesDelProgramaDesdeConfiguracion(Configuracion(new() { [clave] = valor }));

        crear.Should().Throw<InvalidOperationException>().WithMessage($"*{clave}*");
    }

    [Fact]
    public void CanalesDelProgramaDesdeConfiguracion_ArregloConTokenInvalidoFallaAlIniciar()
    {
        Action crear = () => new CanalesDelProgramaDesdeConfiguracion(Configuracion(new()
        {
            ["Notificaciones:ProgramasConSms:0"] = "roto"
        }));

        crear.Should().Throw<InvalidOperationException>().WithMessage("*Notificaciones:ProgramasConSms:0*");
    }

    [Fact]
    public void DependencyInjection_RegistraCorreoYSmsYUsaCanalesDelPrograma()
    {
        var programa = Guid.NewGuid();
        var configuracion = Configuracion(new()
        {
            ["ConnectionStrings:Comunicaciones"] = "Host=localhost;Port=5432;Database=comunicaciones;Username=prueba;Password=prueba",
            ["Hangfire:Habilitado"] = "false",
            ["Notificaciones:ProgramasConSms"] = programa.ToString()
        });
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<IConfiguration>(configuracion);
        servicios.AddSingleton<IHostEnvironment>(new EntornoDePrueba());
        servicios.AgregarInfraestructura(configuracion);
        using var proveedor = servicios.BuildServiceProvider();

        proveedor.GetRequiredService<ICanalesDelPrograma>().Should().BeOfType<CanalesDelProgramaDesdeConfiguracion>();
        proveedor.GetServices<ICanalDeEnvio>().Select(c => c.Canal).Should().BeEquivalentTo(new[] { Canal.Correo, Canal.Sms });
        proveedor.GetRequiredService<ICanalSms>().Should().BeOfType<CanalSmsEnLog>();
    }

    [Fact]
    public void DependencyInjection_ConWebhookUsaCanalSmsHttp()
    {
        var configuracion = Configuracion(new()
        {
            ["ConnectionStrings:Comunicaciones"] = "Host=localhost;Port=5432;Database=comunicaciones;Username=prueba;Password=prueba",
            ["Hangfire:Habilitado"] = "false",
            ["SMS_WEBHOOK_URL"] = "https://sms.prueba/enviar"
        });
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<IConfiguration>(configuracion);
        servicios.AddSingleton<IHostEnvironment>(new EntornoDePrueba());
        servicios.AgregarInfraestructura(configuracion);
        using var proveedor = servicios.BuildServiceProvider();

        proveedor.GetRequiredService<ICanalSms>().Should().BeOfType<CanalSmsHttp>();
    }

    private static IConfiguration Configuracion(Dictionary<string, string?> valores) =>
        new ConfigurationBuilder().AddInMemoryCollection(valores).Build();

    private sealed record LlamadaSms(HttpMethod Metodo, Uri? Uri, string? Autorizacion, string? Cuerpo);

    private sealed class ManejadorDeSms(HttpStatusCode estado) : HttpMessageHandler
    {
        public List<LlamadaSms> Llamadas { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var cuerpo = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Llamadas.Add(new LlamadaSms(request.Method, request.RequestUri, request.Headers.Authorization?.ToString(), cuerpo));
            return new HttpResponseMessage(estado) { Content = new StringContent("{}") };
        }
    }

    private sealed class ManejadorQueLanza(Exception excepcion) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromException<HttpResponseMessage>(excepcion);
    }

    private sealed class RegistradorEnMemoria<T> : ILogger<T>
    {
        public List<string> Registros { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel >= LogLevel.Information)
                Registros.Add(formatter(state, exception));
        }
    }

    private sealed class EntornoDePrueba : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Ascenso.Comunicaciones.Integration.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
