using Ascenso.Demo.Areas123;

try
{
    if (args is ["aislado", ..])
    {
        var resumen = await EntornoAislado.EjecutarAsync();
        Console.WriteLine(
            $"Verificación aislada correcta: {resumen.Programas} programa(s), {resumen.Postulaciones} postulación(es), " +
            $"{resumen.Evaluaciones} evaluación(es), {resumen.PosicionesRanking} posición(es) en ranking y " +
            $"{resumen.EntradasListaEspera} entrada(s) en lista de espera.");
        return 0;
    }

    if (args is ["sembrar" or "verificar" or "reparar-vista-programas" or "certificar" or "verificar-certificacion", var rutaEnv, ..])
    {
        var valores = LectorDeEnv.Leer(Path.GetFullPath(rutaEnv));
        var contexto = await ContextoAreas123.CrearDemoLocalAsync(valores);
        var cadenas = contexto.CrearCadenasDemoLocal();

        if (args[0] is "certificar" or "verificar-certificacion")
        {
            if (args.Length < 3 || !int.TryParse(args[2], out var lote))
                throw new ArgumentException("Indique el número de lote.");
            await EscenariosCertificacion.EjecutarAsync(cadenas, contexto, lote, args.Contains("--temporizados"),
                args.Contains("--otras-areas"), args[0] == "verificar-certificacion");
            return 0;
        }

        if (args[0] == "reparar-vista-programas")
        {
            await HerramientaAreas123.RepararVistaProgramasAsync(cadenas, contexto);
            Console.WriteLine("Vista de presupuesto de programas demo actualizada; sin volver a sembrar expedientes.");
            return 0;
        }

        if (args[0] == "sembrar")
        {
            await HerramientaAreas123.SembrarAsync(cadenas, contexto);
            Console.WriteLine("Semilla local de Áreas 1, 2 y 3 aplicada de forma idempotente.");
            return 0;
        }

        var resumen = await HerramientaAreas123.VerificarAsync(cadenas, contexto);
        if (!resumen.EsValida)
        {
            foreach (var error in resumen.Errores) Console.Error.WriteLine(error);
            return 1;
        }

        Console.WriteLine(
            $"Verificación local correcta: {resumen.Programas} programa(s), {resumen.Postulaciones} postulación(es), " +
            $"{resumen.Evaluaciones} evaluación(es), {resumen.PosicionesRanking} posición(es) en ranking y " +
            $"{resumen.EntradasListaEspera} entrada(s) en lista de espera.");
        return 0;
    }

    throw new InvalidOperationException(
        "Use sembrar-areas1-2-3-demo.ps1 con -Aislado o -DemoLocal (y -Verificar para comprobar sin mutar).");
}
catch (Exception ex)
{
    Console.Error.WriteLine("ERROR: " + ex.Message);
    return 1;
}
