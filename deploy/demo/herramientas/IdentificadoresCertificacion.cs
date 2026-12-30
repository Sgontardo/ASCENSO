namespace Ascenso.Demo.Certificacion;

internal static class IdentificadoresCertificacion
{
    internal const int CasoRevisionDocumental = 4;
    internal const int CasoConsentimiento = 16;

    internal static Guid Areas123(int lote, int caso, int sufijo = 0) => Id("123d0000", lote, caso * 10, sufijo);
    internal static Guid Areas45(int lote, int caso, int sufijo = 0) => Id("45de0000", lote, caso * 20, sufijo);

    private static Guid Id(string prefijo, int lote, int caso, int sufijo) =>
        Guid.Parse($"{prefijo}-0000-4000-8000-{100000 + lote * 1000 + caso + sufijo:D12}");
}
