using System.Globalization;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulantes;

namespace Ascenso.Postulaciones.Integration.Tests.Apoyo;

/// <summary>Datos válidos para registrar perfiles en las pruebas de integración.</summary>
internal static class DatosDePrueba
{
    public static readonly DateTimeOffset Ahora = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);

    public static Postulante NuevoPerfil(
        string cuentaId,
        string? numeroIdentificacion = null,
        string telefono = "04121234567",
        Guid? universidadId = null,
        Guid? carreraId = null)
    {
        numeroIdentificacion ??= BitConverter
            .ToUInt64(Guid.NewGuid().ToByteArray(), 0)
            .ToString(CultureInfo.InvariantCulture);

        var datos = new DatosPerfilPostulante(
            Identificacion.Crear("V", numeroIdentificacion).Valor,
            DatosDeContacto.Crear("ana@correo.com", telefono, "Calle 1").Valor,
            DatosAcademicos.Crear(
                new UniversidadId(universidadId ?? Guid.NewGuid()),
                new CarreraId(carreraId ?? Guid.NewGuid()),
                "2026-I",
                CondicionAcademica.Matriculado).Valor,
            DatosSocioeconomicos.Crear(500m, 3).Valor);

        return Postulante.Registrar(CuentaId.Crear(cuentaId).Valor, datos, Ahora).Valor;
    }
}
