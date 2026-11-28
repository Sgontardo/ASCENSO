using Ascenso.Programas.Domain.Universidades;

namespace Ascenso.Programas.Application.Tests.Universidades;

/// <summary>Universidades de prueba para los handlers de la HU-30.</summary>
internal static class UniversidadAliadaTestsFabrica
{
    private static readonly DateTimeOffset Ahora = new(2026, 6, 15, 16, 0, 0, TimeSpan.Zero);

    public static UniversidadAliada Registrada(int fin = 2028)
    {
        var datos = new NuevaUniversidad(
            NombreDeUniversidad.Crear("Universidad Católica Andrés Bello").Valor,
            IdentificacionLegal.Crear("J-00012345-0").Valor,
            new NuevoConvenio(
                ResumenDelConvenio.Crear("Convenio marco de becas").Valor,
                ReferenciaDeArchivo.Crear("convenios/u/convenio.pdf", "application/pdf", 2048).Valor,
                VigenciaDelConvenio.Crear(new DateOnly(2026, 1, 1), new DateOnly(fin, 12, 31)).Valor),
            [
                new CarreraConCosto(NombreDeCarrera.Crear("Ingeniería Informática").Valor, Guid.NewGuid(), Dinero.Crear(1_200m).Valor),
                new CarreraConCosto(NombreDeCarrera.Crear("Derecho").Valor, Guid.NewGuid(), Dinero.Crear(1_200m).Valor)
            ],
            ContactoDesignado.Crear("María Gómez", "Coordinadora de becas", "becas@ucab.edu.ve", "0212-4074444").Valor,
            DatosBancariosDeLaUniversidad.Crear("Banco Mercantil", TipoDeCuenta.Corriente, "01050123450000001234", "UCAB").Valor,
            null);
        var u = UniversidadAliada.Registrar(datos, Ahora).Valor;
        u.LimpiarEventos();
        return u;
    }
}
