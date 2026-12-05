namespace Ascenso.Desembolsos.Infrastructure.Integracion;

internal static class UrlsDeServicios
{
    /// <summary>La barra final evita que un prefijo (http://gw/seguimiento) se pierda al combinar rutas.</summary>
    public static Uri BaseHttp(string clave, string url)
    {
        var normalizada = url.EndsWith('/') ? url : url + "/";
        if (!Uri.TryCreate(normalizada, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new InvalidOperationException($"{clave} no es una URL http(s) válida.");
        return uri;
    }
}
