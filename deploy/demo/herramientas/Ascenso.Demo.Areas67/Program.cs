using Ascenso.Demo.Areas67;

try
{
    if (args is ["aislado", ..])
    {
        var resumen = await EntornoAislado.EjecutarAsync();
        Console.WriteLine(Formatear(resumen, "Verificación aislada correcta"));
        return 0;
    }

    if (args is ["calendario", var rutaEnvCalendario, ..])
    {
        var (contextoCalendario, cadenasCalendario) = await CrearDemoLocalAsync(rutaEnvCalendario);
        await HerramientaAreas67.SembrarCalendarioAsync(cadenasCalendario, contextoCalendario);
        Console.WriteLine("Calendario académico del Área 7 asegurado de forma idempotente.");
        return 0;
    }

    if (args is ["sembrar", var rutaEnvSembrar, ..])
    {
        var (contextoSembrar, cadenasSembrar) = await CrearDemoLocalAsync(rutaEnvSembrar);
        await HerramientaAreas67.SembrarAsync(cadenasSembrar, contextoSembrar);
        Console.WriteLine("Semilla local de Áreas 6 y 7 aplicada de forma idempotente.");
        return 0;
    }

    if (args is ["certificar" or "verificar-certificacion", var rutaEnvCertificacion, var numeroLote])
    {
        if (!int.TryParse(numeroLote, out var lote) || lote is < 1 or > 99)
            throw new ArgumentException("Indique un lote entre 1 y 99.");
        var (contexto, cadenas) = await CrearDemoLocalAsync(rutaEnvCertificacion);
        await Certificacion67.EjecutarAsync(cadenas, contexto, lote, args[0] == "verificar-certificacion");
        return 0;
    }

    if (args is ["verificar", var rutaEnvVerificar, ..])
    {
        var (contextoVerificar, cadenasVerificar) = await CrearDemoLocalAsync(rutaEnvVerificar);
        var resumen = await HerramientaAreas67.VerificarAsync(cadenasVerificar, contextoVerificar);
        if (!resumen.EsValida)
        {
            foreach (var error in resumen.Errores) Console.Error.WriteLine(error);
            return 1;
        }
        Console.WriteLine(Formatear(resumen, "Verificación local correcta"));
        return 0;
    }

    throw new InvalidOperationException(
        "Use sembrar-areas6-7-demo.ps1 con -Aislado o -DemoLocal (-SoloCalendario y -Verificar disponibles).");
}
catch (Exception ex)
{
    Console.Error.WriteLine("ERROR: " + ex.Message);
    return 1;
}

static async Task<(ContextoAreas67 Contexto, CadenasDeConexion Cadenas)> CrearDemoLocalAsync(string rutaEnv)
{
    var valores = LectorDeEnv.Leer(Path.GetFullPath(rutaEnv));
    var contexto = await ContextoAreas67.CrearDemoLocalAsync(valores);
    return (contexto, contexto.CrearCadenasDemoLocal());
}

static string Formatear(ResumenVerificacionAreas67 resumen, string prefijo) =>
    $"{prefijo}: {resumen.Periodos} periodo(s) (Actual {resumen.PeriodoActualCodigo ?? "—"}), " +
    $"{resumen.Notificaciones} notificación(es) ({resumen.NotificacionesNoLeidas} sin leer), " +
    $"{resumen.Consultas} consulta(s), {resumen.Proyecciones} proyección(es) y " +
    $"{resumen.BitacoraRegistros} registro(s) de bitácora íntegros.";
