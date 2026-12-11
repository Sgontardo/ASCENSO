using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Identidad;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Evaluacion.Infrastructure.Mensajeria;

/// <summary>
/// Decorador de <see cref="IPublicadorDeIntegracion"/> que entrega con JWT <c>client_credentials</c> (rol
/// Integracion) los eventos de otorgamiento al Área 3 (HU-17, HU-20, HU-24, RF-08, RF-09, RF-10, RF-37). El resto
/// de los eventos siguen viajando por el publicador base, que ya excluye esta URL de <c>EVENTOS_DESTINOS</c>.
/// </summary>
internal sealed class PublicadorDeEventosAutenticados : IPublicadorDeIntegracion
{
    /// <summary>Nombre del cliente HTTP con el que se entrega a Programas.</summary>
    internal const string Cliente = "EventosAutenticados";

    /// <summary>URL dedicada del receptor de eventos del Área 3.</summary>
    internal const string ClaveDestino = "EVALUACION_PROGRAMAS_EVENTOS_URL";

    private static readonly HashSet<string> TiposAutenticados = new(StringComparer.Ordinal)
    {
        nameof(RankingEmitido),
        nameof(PostulanteDeListaDeEsperaPropuesto),
        nameof(ConflictoDeInteresDeclarado)
    };

    private readonly IPublicadorDeIntegracion _otrosDestinos;
    private readonly IHttpClientFactory _clientes;
    private readonly IConfiguration _configuracion;
    private readonly Uri _destino;

    public PublicadorDeEventosAutenticados(
        IPublicadorDeIntegracion otrosDestinos,
        IHttpClientFactory clientes,
        IConfiguration configuracion,
        Uri destino)
    {
        _otrosDestinos = otrosDestinos;
        _clientes = clientes;
        _configuracion = configuracion;
        _destino = destino;
    }

    /// <summary>
    /// URL del receptor autenticado del Área 3; <c>null</c> cuando no está configurada y el decorador no se registra.
    /// </summary>
    internal static Uri? DestinoDesde(IConfiguration configuracion)
    {
        var url = configuracion[ClaveDestino];
        if (string.IsNullOrWhiteSpace(url))
            return null;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var destino)
            || destino.Scheme is not ("http" or "https") || destino.UserInfo.Length != 0)
            throw new InvalidOperationException($"{ClaveDestino} debe ser una URL HTTP o HTTPS sin credenciales.");
        return destino;
    }

    /// <summary>
    /// Compara esquema, host, puerto y ruta sin barra final para deduplicar un destino de <c>EVENTOS_DESTINOS</c>
    /// que coincida con la URL autenticada de Programas.
    /// </summary>
    internal static bool EsDestinoAutenticado(Uri destino, Uri autenticado) =>
        string.Equals(destino.Scheme, autenticado.Scheme, StringComparison.OrdinalIgnoreCase)
        && string.Equals(destino.Host, autenticado.Host, StringComparison.OrdinalIgnoreCase)
        && destino.Port == autenticado.Port
        && string.Equals(destino.AbsolutePath.TrimEnd('/'), autenticado.AbsolutePath.TrimEnd('/'),
            StringComparison.OrdinalIgnoreCase);

    public async Task Publicar(MensajeDeOutbox mensaje, CancellationToken ct = default)
    {
        if (TiposAutenticados.Contains(mensaje.Tipo))
        {
            using var http = _clientes.CreateClient(Cliente);
            var contenido = ProyectarContenido(mensaje);
            using var solicitud = new HttpRequestMessage(HttpMethod.Post, _destino)
            {
                Content = JsonContent.Create(new
                {
                    eventoId = mensaje.Id,
                    tipo = mensaje.Tipo,
                    origen = "Ascenso.Evaluacion",
                    ocurridoEn = mensaje.OcurridoEn,
                    correlacion = mensaje.Correlacion,
                    contenido
                })
            };
            solicitud.Headers.Authorization = await AutenticacionDeServicio.ObtenerAsync(
                _clientes, _configuracion, AutenticacionDeServicio.PrefijoServicioProgramas, "Programas", ct);
            using var respuesta = await http.SendAsync(solicitud, ct);
            respuesta.EnsureSuccessStatusCode();
        }

        await _otrosDestinos.Publicar(mensaje, ct);
    }

    /// <summary>
    /// Traduce el sobre del outbox al contrato que consume el Área 3 sin mutar el mensaje almacenado. Para
    /// <c>RankingEmitido</c> proyecta <c>seleccionadas</c> como objetos desde <c>detalleSeleccionadas</c>; para
    /// <c>PostulanteDeListaDeEsperaPropuesto</c> asegura que los UUID opcionales viajen como <c>Guid.Empty</c>.
    /// </summary>
    private static JsonObject ProyectarContenido(MensajeDeOutbox mensaje)
    {
        var contenido = JsonNode.Parse(mensaje.Contenido)?.AsObject() ?? new JsonObject();
        if (mensaje.Tipo == nameof(RankingEmitido))
            ProyectarSeleccionadas(contenido);
        else if (mensaje.Tipo == nameof(PostulanteDeListaDeEsperaPropuesto))
            AsegurarUuidsDeOtorgamiento(contenido);
        return contenido;
    }

    private static void ProyectarSeleccionadas(JsonObject contenido)
    {
        var detalle = contenido["detalleSeleccionadas"]
            ?.Deserialize<IReadOnlyList<SeleccionadaParaOtorgamiento>>(SerializadorDeEventos.Opciones);

        if (detalle is { Count: > 0 })
        {
            var seleccionadas = new JsonArray();
            foreach (var seleccionada in detalle)
                seleccionadas.Add(new JsonObject
                {
                    ["postulacionId"] = JsonValue.Create(seleccionada.PostulacionId.Valor),
                    ["postulanteId"] = JsonValue.Create(seleccionada.PostulanteId.Valor),
                    ["nombreDelPostulante"] = JsonValue.Create(seleccionada.NombreDelPostulante),
                    ["identificacion"] = JsonValue.Create(seleccionada.Identificacion),
                    ["universidadId"] = JsonValue.Create(seleccionada.UniversidadId ?? Guid.Empty),
                    ["carreraId"] = JsonValue.Create(seleccionada.CarreraId ?? Guid.Empty),
                    ["periodoAcademicoId"] = JsonValue.Create(seleccionada.PeriodoAcademicoId ?? Guid.Empty),
                    ["tieneDiscrepancia"] = JsonValue.Create(seleccionada.TieneDiscrepancia)
                });
            contenido["seleccionadas"] = seleccionadas;
        }

        contenido.Remove("detalleSeleccionadas");
    }

    private static void AsegurarUuidsDeOtorgamiento(JsonObject contenido)
    {
        foreach (var propiedad in new[] { "universidadId", "carreraId", "periodoAcademicoId" })
            contenido[propiedad] = UuidNoNulo(contenido[propiedad]);
    }

    private static JsonNode UuidNoNulo(JsonNode? nodo)
    {
        Guid? valor = null;
        if (nodo is not null)
        {
            try
            {
                valor = nodo.Deserialize<Guid?>();
            }
            catch (JsonException)
            {
                valor = null;
            }
        }

        return JsonValue.Create(valor ?? Guid.Empty)!;
    }
}
