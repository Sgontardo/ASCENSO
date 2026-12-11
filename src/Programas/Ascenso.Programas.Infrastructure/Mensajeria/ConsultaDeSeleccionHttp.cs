using System.Net.Http.Json;
using Ascenso.Programas.Infrastructure.Adapters;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Programas.Infrastructure.Mensajeria;

internal sealed record DatosDeSeleccion(Guid PostulanteId, Guid UniversidadId, Guid CarreraId,
    Guid PeriodoAcademicoId, string Identificacion);

public sealed class ConsultaDeSeleccionHttp(IHttpClientFactory clientes, IConfiguration configuracion)
{
    internal const string NombreCliente = "DatosDeSeleccion";

    internal async Task<DatosDeSeleccion> ObtenerAsync(Guid postulacionId, Guid cicloId, Guid programaId, CancellationToken ct)
    {
        if (!Uri.TryCreate(configuracion["AREA1_CICLOS_URL"], UriKind.Absolute, out var baseUri)
            || baseUri.Scheme is not ("https" or "http") || baseUri.UserInfo.Length > 0)
            throw new HttpRequestException("La URL de Postulaciones para consultar la selección no es válida.");

        using var cliente = clientes.CreateClient(NombreCliente);
        using var solicitud = new HttpRequestMessage(HttpMethod.Get,
            $"{baseUri.AbsoluteUri.TrimEnd('/')}/integracion/postulaciones/{postulacionId}/datos-de-seleccion");
        solicitud.Headers.Authorization = await CredencialesParaPostulaciones.ObtenerAsync(cliente, configuracion, ct);
        using var respuesta = await cliente.SendAsync(solicitud, ct);
        respuesta.EnsureSuccessStatusCode();

        var datos = await respuesta.Content.ReadFromJsonAsync<RespuestaDeSeleccion>(ct);
        if (datos is null || datos.PostulacionId != postulacionId || datos.CicloId != cicloId || datos.ProgramaId != programaId
            || datos.PostulanteId == Guid.Empty || datos.UniversidadId == Guid.Empty || datos.CarreraId == Guid.Empty
            || datos.PeriodoAcademicoId == Guid.Empty || string.IsNullOrWhiteSpace(datos.Identificacion))
            throw new HttpRequestException("Los datos de selección no coinciden con la postulación, el ciclo o el programa.");

        return new(datos.PostulanteId, datos.UniversidadId, datos.CarreraId, datos.PeriodoAcademicoId, datos.Identificacion);
    }

    private sealed record RespuestaDeSeleccion(Guid PostulacionId, Guid PostulanteId, Guid CicloId, Guid ProgramaId,
        Guid UniversidadId, Guid CarreraId, Guid PeriodoAcademicoId, string Identificacion);
}
