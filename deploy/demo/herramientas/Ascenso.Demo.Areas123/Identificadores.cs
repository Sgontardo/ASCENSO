using Microsoft.Extensions.Configuration;

namespace Ascenso.Demo.Areas123;

public static class Identificadores
{
    public const string PrefijoReservado = "123d0000-0000-4000-8000-";
    public const string ProgramaAislado = "8a2c5d10-3b4e-4f61-8c70-00000000c0a1";

    private static readonly char[] Separadores = [',', ';', ' ', '\t', '\r', '\n'];

    public static Guid Id(int numero)
    {
        if (numero < 0 || (long)numero > 999_999_999_999L)
            throw new ArgumentOutOfRangeException(nameof(numero), "El número reservado debe caber en 12 dígitos.");
        return Guid.Parse($"{PrefijoReservado}{numero:D12}");
    }

    public static Guid ProgramaPrincipal(IConfiguration configuracion, bool aislado = false) =>
        ProgramaPrincipal(configuracion["KEYCLOAK_DEMO_PROGRAMAS"], aislado);

    public static Guid ProgramaPrincipal(string? valor, bool aislado = false)
    {
        if (!string.IsNullOrWhiteSpace(valor))
        {
            foreach (var parte in valor.Split(Separadores, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (Guid.TryParse(parte, out var id) && id != Guid.Empty)
                    return id;
            throw new InvalidOperationException("KEYCLOAK_DEMO_PROGRAMAS no contiene un UUID válido.");
        }

        if (aislado) return Guid.Parse(ProgramaAislado);
        throw new InvalidOperationException("Falta KEYCLOAK_DEMO_PROGRAMAS con el primer UUID del programa principal.");
    }
}

/// <summary>Identificadores deterministas reservados para la semilla de Áreas 1, 2 y 3 (prefijo 123d0000).</summary>
public static class Ids
{
    // Identidades sintéticas del modo aislado.
    public static readonly Guid DireccionId = Identificadores.Id(10);
    public static readonly Guid CoordinadorId = Identificadores.Id(11);
    public static readonly Guid FinanzasId = Identificadores.Id(12);
    public static readonly Guid Evaluador1Id = Identificadores.Id(13);
    public static readonly Guid Evaluador2Id = Identificadores.Id(14);
    public static readonly Guid PostulanteCuentaAisladaId = Identificadores.Id(15);
    public static readonly Guid BecarioCuentaAisladaId = Identificadores.Id(16);

    // Periodos sintéticos del modo aislado.
    public static readonly Guid PeriodoActualAisladoId = Identificadores.Id(20);
    public static readonly Guid PeriodoAnteriorId = Identificadores.Id(21);

    // Área 3 (Programas, Fondos y Otorgamiento).
    public static readonly Guid DonanteId = Identificadores.Id(500);
    public static readonly Guid AporteId = Identificadores.Id(501);
    public static readonly Guid UniversidadId = Identificadores.Id(510);
    public static readonly Guid ConvenioId = Identificadores.Id(511);
    public static readonly Guid CarreraId = Identificadores.Id(512);
    public static readonly Guid CostoMatriculaId = Identificadores.Id(513);
    public static readonly Guid OfertaEmitidaId = Identificadores.Id(520);
    public static readonly Guid ReservaOfertaEmitidaId = Identificadores.Id(521);
    public static readonly Guid OperacionReservaOfertaEmitidaId = Identificadores.Id(522);
    public static readonly Guid OfertaAceptadaId = Identificadores.Id(530);
    public static readonly Guid ReservaBecaId = Identificadores.Id(531);
    public static readonly Guid OperacionReservaOfertaAceptadaId = Identificadores.Id(532);
    public static readonly Guid BecaId = Identificadores.Id(533);
    public static readonly Guid BecarioId = Identificadores.Id(534);
    public static readonly Guid CompromisoId = Identificadores.Id(535);
    public static readonly Guid VersionCompromisoId = Identificadores.Id(536);

    // Área 1 (Postulaciones y Documentación).
    public static readonly Guid CicloEnCursoId = Identificadores.Id(200);
    public static readonly Guid CicloConsolidadoId = Identificadores.Id(201);

    // Escenario HU-02 separado del ciclo con postulaciones preexistentes.
    public static readonly Guid ProgramaHu02Id = Identificadores.Id(902);
    public static readonly Guid AporteHu02Id = Identificadores.Id(903);
    public static readonly Guid CicloHu02Id = Identificadores.Id(904);

    public static Guid Documento(int numeroPostulacion, int indiceDocumento) =>
        Identificadores.Id(numeroPostulacion * 10 + indiceDocumento);

    public static Guid VersionDocumento(int numeroPostulacion, int indiceDocumento) =>
        Identificadores.Id(6000 + numeroPostulacion * 10 + indiceDocumento);

    public static Guid CambioEstado(int numeroPostulacion, int indiceCambio) =>
        Identificadores.Id(7000 + numeroPostulacion * 10 + indiceCambio);

    public static Guid CuentaSintetica(int numeroReservadoCandidato) =>
        Identificadores.Id(9000 + numeroReservadoCandidato);
}
