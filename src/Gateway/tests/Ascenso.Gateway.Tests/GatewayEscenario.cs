namespace Ascenso.Gateway.Tests;

/// <summary>Fixture de clase: un backend falso y una instancia del Gateway apuntándole.</summary>
public sealed class GatewayEscenario : IDisposable
{
    public BackendFalso Backend { get; }

    public GatewayFactory Gateway { get; }

    public HttpClient Cliente { get; }

    public GatewayEscenario()
    {
        Backend = BackendFalso.IniciarAsync().GetAwaiter().GetResult();
        Gateway = new GatewayFactory(Backend.Url);
        Cliente = Gateway.CreateClient();
    }

    public void Dispose()
    {
        Cliente.Dispose();
        Gateway.Dispose();
        Backend.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
