using System.Reflection;
using System.Text.Json;
using Ascenso.Reporteria.Domain.Bitacora;

namespace Ascenso.Reporteria.Domain.Tests.Bitacora;

public class ActorYEntidadTests
{
    [Fact]
    public void CA_70_2_UnaAccionDelSistemaExigeElNombreDelProceso()
    {
        Actor.DelSistema(" ").Error.Should().Be(BitacoraErrors.ProcesoSinNombre);

        var sistema = Actor.DelSistema("ExpiracionDeOfertas").Valor;
        sistema.Tipo.Should().Be(TipoDeActor.Sistema);
        sistema.Nombre.Should().Be("ExpiracionDeOfertas");
        sistema.Rol.Should().Be(Actor.RolDelSistema);
    }

    [Fact]
    public void Actor_UsuarioSinIdORol_SeRechaza()
    {
        Actor.DeUsuario(Guid.Empty, "Coordinador").Error.Should().Be(BitacoraErrors.ActorSinIdentificar);
        Actor.DeUsuario(Guid.NewGuid(), "").Error.Should().Be(BitacoraErrors.ActorSinRol);
        Actor.DeUsuario(Guid.NewGuid(), "Coordinador").EsExito.Should().BeTrue();
    }

    [Fact]
    public void Entidad_SinTipoOId_SeRechaza()
    {
        EntidadAfectada.Crear("Beca", null).Error.Should().Be(BitacoraErrors.EntidadSinIdentificar);
        EntidadAfectada.Crear("Beca", "b-1").Valor.Should().Be(new EntidadAfectada("Beca", "b-1"));
    }
}

public class PoliticaDeEnmascaramientoTests
{
    [Fact]
    public void CambioDeDatosDePago_LaCuentaQuedaConSusUltimos4Digitos()
    {
        var limpio = Enmascarar(new { numeroDeCuenta = "0102-0000-11-1234564821", banco = "Banco" });

        limpio.GetProperty("numeroDeCuenta").GetString().Should().Be("****4821");
        limpio.GetProperty("banco").GetString().Should().Be("Banco");
    }

    [Fact]
    public void QuitaLosDatosQueNuncaVanALaBitacora_TambienAnidados()
    {
        var limpio = Enmascarar(new
        {
            ingresoFamiliarMensual = 900,
            composicion_familiar = new[] { "madre" },
            contraseña = "x",
            codigoOtp = "123456",
            otp = "654321",
            secretoTotp = "abc",
            detalle = new { accessToken = "t", cuentaBancaria = "12345678", motivo = "ok" },
            claveDeIdempotencia = "se queda"
        });

        var texto = limpio.GetRawText();
        foreach (var prohibido in new[] { "ingreso", "composicion", "contrase", "codigoOtp", "\"otp\"", "secreto", "accessToken" })
            texto.Should().NotContain(prohibido);
        limpio.GetProperty("detalle").GetProperty("cuentaBancaria").GetString().Should().Be("****5678");
        limpio.GetProperty("detalle").GetProperty("motivo").GetString().Should().Be("ok");
        limpio.GetProperty("claveDeIdempotencia").GetString().Should().Be("se queda");
    }

    [Fact]
    public void SinDatos_QuedaUnObjetoVacio() =>
        PoliticaDeEnmascaramiento.Enmascarar((JsonElement?)null).Should().Be("{}");

    private static JsonElement Enmascarar(object datos) =>
        JsonDocument.Parse(PoliticaDeEnmascaramiento.Enmascarar(JsonSerializer.SerializeToElement(datos))).RootElement;
}

public class RegistroDeBitacoraTests
{
    [Fact]
    public void JustificacionObligatoria_SuspensionSinMotivo()
    {
        RegistroDeBitacora.Validar(Cadena.Entrada("BecaSuspendida")).Error.Codigo.Should().Be("Bitacora.JustificacionObligatoria");
        RegistroDeBitacora.Validar(Cadena.Entrada("BecaSuspendida", justificacion: "Bajo rendimiento")).EsExito.Should().BeTrue();
        RegistroDeBitacora.Validar(Cadena.Entrada("OfertaEmitida")).EsExito.Should().BeTrue();
    }

    [Fact]
    public void CA_70_1_ElRegistroGuardaQuienCuandoQueYPorQue()
    {
        var coordinador = Guid.NewGuid();
        var entrada = Cadena.Entrada("BecaRevocada", justificacion: "Información falsa", actor: Actor.DeUsuario(coordinador, "Coordinador").Valor)
            with { EstadoAnterior = "Activa", EstadoNuevo = "Revocada" };

        var registro = RegistroDeBitacora.Sellar(entrada, 1, RegistroDeBitacora.HashDeOrigen, DateTimeOffset.UtcNow);

        registro.ActorUsuarioId.Should().Be(coordinador);
        registro.ActorRol.Should().Be("Coordinador");
        registro.Accion.Should().Be("BecaRevocada");
        registro.EntidadTipo.Should().Be("Beca");
        (registro.EstadoAnterior, registro.EstadoNuevo).Should().Be(("Activa", "Revocada"));
        registro.Justificacion.Should().Be("Información falsa");
        registro.HashAnterior.Should().Be(RegistroDeBitacora.HashDeOrigen);
        registro.Hash.Should().HaveLength(64).And.Be(registro.CalcularHash());
    }

    [Fact]
    public void Registrar_VariosRegistros_EncadenaElSelloDelAnterior()
    {
        var cadena = Cadena.De(3);

        cadena[1].HashAnterior.Should().Be(cadena[0].Hash);
        cadena[2].HashAnterior.Should().Be(cadena[1].Hash);
        cadena.Select(r => r.Hash).Distinct().Should().HaveCount(3);
    }
}

public class VerificadorDeIntegridadTests
{
    [Fact]
    public void CadenaIntegra_NoHayFalla()
    {
        var verificador = new VerificadorDeIntegridad();

        verificador.Verificar(Cadena.De(3).Take(2)).Should().BeTrue();
        verificador.UltimaSecuencia.Should().Be(2);
        verificador.Falla.Should().BeNull();
    }

    [Fact]
    public void TramosSucesivos_SeVerificanComoUnaSolaCadena()
    {
        var cadena = Cadena.De(4);
        var verificador = new VerificadorDeIntegridad();

        verificador.Verificar(cadena.Take(2)).Should().BeTrue();
        verificador.Verificar(cadena.Skip(2)).Should().BeTrue();
        verificador.Verificados.Should().Be(4);
    }

    [Fact]
    public void CA_70_5_UnRegistroAlteradoRompeLaCadena()
    {
        var cadena = Cadena.De(3);
        typeof(RegistroDeBitacora).GetProperty(nameof(RegistroDeBitacora.Justificacion))!
            .SetValue(cadena[1], "otra cosa", BindingFlags.NonPublic | BindingFlags.Instance, null, null, null);

        var verificador = new VerificadorDeIntegridad();
        verificador.Verificar(cadena).Should().BeFalse();

        verificador.Falla!.Secuencia.Should().Be(2);
        verificador.Falla.RegistroId.Should().Be(cadena[1].Id);
    }

    [Fact]
    public void UnRegistroBorrado_DejaUnHueco()
    {
        var cadena = Cadena.De(3);

        var verificador = new VerificadorDeIntegridad();
        verificador.Verificar(new[] { cadena[0], cadena[2] }).Should().BeFalse();

        verificador.Falla!.Secuencia.Should().Be(2);
        verificador.Falla.Motivo.Should().Contain("Falta");
    }
}

internal static class Cadena
{
    public static EntradaDeBitacora Entrada(string accion, string? justificacion = null, Actor? actor = null) =>
        new(Guid.NewGuid(), "Ascenso.Pruebas", DateTimeOffset.UtcNow, actor ?? Actor.DelSistema("Pruebas").Valor, accion,
            new EntidadAfectada("Beca", Guid.NewGuid().ToString()), Guid.NewGuid(), Guid.NewGuid(), null, null,
            justificacion, "{\"valor\":1}", "correlacion");

    public static List<RegistroDeBitacora> De(int cantidad)
    {
        var registros = new List<RegistroDeBitacora>();
        var anterior = RegistroDeBitacora.HashDeOrigen;
        for (var i = 1; i <= cantidad; i++)
        {
            var registro = RegistroDeBitacora.Sellar(Entrada("OfertaEmitida"), i, anterior, DateTimeOffset.UtcNow);
            registros.Add(registro);
            anterior = registro.Hash;
        }
        return registros;
    }
}
