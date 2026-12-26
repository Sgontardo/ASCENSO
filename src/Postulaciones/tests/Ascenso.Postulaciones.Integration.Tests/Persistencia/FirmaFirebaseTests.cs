using System.Security.Cryptography;
using System.Text.Json;
using Ascenso.Postulaciones.Infrastructure.Adaptadores;
using Microsoft.AspNetCore.WebUtilities;

namespace Ascenso.Postulaciones.Integration.Tests.Persistencia;

public sealed class FirmaFirebaseTests
{
    [Fact]
    public async Task FirmarDescarga_LlaveDePrueba_GeneraUrlV4CincoMinutos()
    {
        using var llave = RSA.Create(2048);
        var ruta = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(ruta, JsonSerializer.Serialize(new
            {
                type = "service_account",
                project_id = "proyecto-prueba",
                private_key_id = "clave-prueba",
                private_key = llave.ExportPkcs8PrivateKeyPem(),
                client_email = "firma@proyecto-prueba.iam.gserviceaccount.com",
                token_uri = "https://oauth2.googleapis.com/token"
            }));
            var almacen = new AlmacenFirebase("bucket-prueba", ruta);
            var vence = DateTimeOffset.UtcNow.AddMinutes(5);
            var enlace = await almacen.FirmarDescargaAsync("postulaciones/id/documento/1-prueba.pdf", vence, default);
            var url = new Uri(enlace.Url);
            var parametros = QueryHelpers.ParseQuery(url.Query);
            Assert.Equal("https", url.Scheme);
            Assert.Equal("GOOG4-RSA-SHA256", parametros["X-Goog-Algorithm"].ToString());
            Assert.Equal("300", parametros["X-Goog-Expires"].ToString());
            Assert.False(string.IsNullOrWhiteSpace(parametros["X-Goog-Signature"]));
            Assert.Equal(vence, enlace.VenceEn);
        }
        finally
        {
            File.Delete(ruta);
        }
    }
}
