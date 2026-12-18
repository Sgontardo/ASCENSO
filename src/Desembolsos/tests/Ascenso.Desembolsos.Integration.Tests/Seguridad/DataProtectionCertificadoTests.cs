using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Ascenso.Desembolsos.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Desembolsos.Integration.Tests.Seguridad;

public sealed class DataProtectionCertificadoTests : IDisposable
{
    private readonly DirectoryInfo _ruta = Directory.CreateTempSubdirectory();

    private ServiceProvider Crear(string? archivo, string? password, bool persistir = true)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DESEMBOLSOS_CLAVES_RUTA"] = persistir ? _ruta.FullName : null,
            ["DESEMBOLSOS_CLAVES_CERTIFICADO_RUTA"] = archivo,
            ["DESEMBOLSOS_CLAVES_CERTIFICADO_PASSWORD"] = password
        }).Build();
        var servicios = new ServiceCollection();
        servicios.AgregarProteccionDeClaves(config, false);
        return servicios.BuildServiceProvider();
    }

    [Fact]
    public void Cifra_claves_y_recupera_datos_tras_reinicio()
    {
        using var rsa = RSA.Create(2048);
        var solicitud = new CertificateRequest("CN=Prueba", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var ahora = DateTimeOffset.UtcNow;
        using var certificado = solicitud.CreateSelfSigned(ahora.AddDays(-1), ahora.AddDays(1));
        var archivo = Path.Combine(_ruta.FullName, "prueba.pfx");
        var password = Guid.NewGuid().ToString();
        File.WriteAllBytes(archivo, certificado.Export(X509ContentType.Cert));
        Assert.Throws<InvalidOperationException>(() => Crear(archivo, null));
        File.WriteAllBytes(archivo, certificado.Export(X509ContentType.Pfx, password));
        Assert.ThrowsAny<CryptographicException>(() => Crear(archivo, "incorrecta"));

        string cifrado;
        using (var inicial = Crear(archivo, password))
            cifrado = inicial.GetDataProtector("prueba").Protect("dato");

        File.ReadAllText(_ruta.GetFiles("*.xml").Single().FullName).Should().Contain("encryptedSecret");
        using var nuevo = Crear(archivo, password);
        nuevo.GetDataProtector("prueba").Unprotect(cifrado).Should().Be("dato");
    }

    [Fact]
    public void Certificado_opcional_y_ruta_obligatoria()
    {
        using var sinCertificado = Crear(null, null);
        Assert.Throws<InvalidOperationException>(() => Crear(null, null, false));
        Assert.Throws<InvalidOperationException>(() => Crear(null, "sin archivo"));
        Assert.ThrowsAny<CryptographicException>(() => Crear(Path.Combine(_ruta.FullName, "ausente.pfx"), null));
    }

    public void Dispose() => _ruta.Delete(true);
}
