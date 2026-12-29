using Ascenso.Programas.Domain.Donantes;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Universidades;
using Ascenso.Programas.Domain.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Common;

/// <summary>
/// Mapeo uniforme de <see cref="Result"/> fallido a <see cref="ProblemDetails"/> (HU-26 3.3.5; HU-27 design decisión 8).
/// </summary>
public static class ResultExtensions
{
    // HU-27: errores de formato de la configuración (al guardar) → 400.
    private static readonly HashSet<string> ErroresDeFormatoDeConfiguracion =
    [
        ConfiguracionErrors.NombreDeCondicionInvalido.Codigo,
        ConfiguracionErrors.LimitesSoloParaNumeros.Codigo,
        ConfiguracionErrors.LimitesInconsistentes.Codigo,
        ConfiguracionErrors.CondicionBaseInvalida.Codigo,
        ConfiguracionErrors.CondicionRepetida.Codigo,
        ConfiguracionErrors.UniversidadInvalida.Codigo,
        ConfiguracionErrors.UniversidadRepetida.Codigo,
        ConfiguracionErrors.CarreraRepetida.Codigo,
        ConfiguracionErrors.RenovacionInvalida.Codigo,
        ConfiguracionErrors.TextoDelCompromisoDemasiadoLargo.Codigo,
        ConfiguracionErrors.CodigoPlazoInvalido
    ];

    // HU-29 (design decisión 7): datos con formato inválido del donante, del aporte o del ajuste → 400.
    private static readonly HashSet<string> ErroresDeFormatoDeDonantesYAportes =
    [
        DonanteErrors.NombreInvalido.Codigo,
        DonanteErrors.IdentificacionInvalida.Codigo,
        DonanteErrors.ContactoPersonaInvalida.Codigo,
        DonanteErrors.CorreoInvalido.Codigo,
        DonanteErrors.TelefonoInvalido.Codigo,
        AporteErrors.MontoInvalido.Codigo,
        AporteErrors.PeriodoRequerido.Codigo,
        AporteErrors.FechaRequerida.Codigo,
        AporteErrors.FechaFutura.Codigo,
        AporteErrors.ReferenciaInvalida.Codigo,
        AporteErrors.AjusteMontoInvalido.Codigo,
        AporteErrors.JustificacionInvalida.Codigo,
        "Dinero.DecimalesExcesivos"
    ];

    // HU-30 (design decisión 9): formatos inválidos de la universidad, del convenio, de la carrera y del costo → 400.
    private static readonly HashSet<string> ErroresDeFormatoDeUniversidades =
    [
        UniversidadErrors.NombreInvalido.Codigo,
        UniversidadErrors.IdentificacionInvalida.Codigo,
        UniversidadErrors.ContactoInvalido.Codigo,
        UniversidadErrors.DatosBancariosInvalidos.Codigo,
        UniversidadErrors.IntegracionInvalida.Codigo,
        ConvenioErrors.FechasInvalidas.Codigo,
        ConvenioErrors.ResumenInvalido.Codigo,
        ConvenioErrors.DocumentoInvalido.Codigo,
        CarreraErrors.NombreInvalido.Codigo,
        CostoErrors.MontoInvalido.Codigo,
        CostoErrors.PeriodoRequerido.Codigo,
        // HU-31: solicitud sin costos o corrección sin justificación válida.
        CostoErrors.SinCostos.Codigo,
        CostoErrors.JustificacionInvalida.Codigo
    ];

    public static ActionResult ToProblemDetails(this Result result)
    {
        if (result.EsExito)
            throw new InvalidOperationException("No se puede convertir un resultado exitoso en ProblemDetails.");

        var error = result.Error;

        var statusCode = error.Codigo switch
        {
            "Programa.AccesoDenegado" => StatusCodes.Status403Forbidden,
            "Otp.NoDisponible" => StatusCodes.Status503ServiceUnavailable,
            "Otp.DemasiadasSolicitudes" => StatusCodes.Status429TooManyRequests,
            "Integracion.AutorizacionNoDisponible" or "Integracion.AdministracionNoDisponible"
                or "Periodo.NoDisponible" or "Auditoria.AlmacenNoDisponible" => StatusCodes.Status503ServiceUnavailable,
            "Periodo.FormatoInvalido" or "Auditoria.DocumentoInvalido" => StatusCodes.Status400BadRequest,
            "Periodo.NoEncontrado" or "Auditoria.DocumentoNoEncontrado" => StatusCodes.Status404NotFound,
            "Programa.NombreRepetido" => StatusCodes.Status409Conflict,
            "Validacion.Error" or "NombrePrograma.Vacio" or "NombrePrograma.DemasiadoCorto" or "NombrePrograma.DemasiadoLargo"
                => StatusCodes.Status400BadRequest,
            "Programa.NoEncontrado" => StatusCodes.Status404NotFound,
            "Otorgamiento.CicloNoEncontrado" => StatusCodes.Status404NotFound,
            "Otorgamiento.ServicioDePostulacionesNoDisponible" => StatusCodes.Status503ServiceUnavailable,
            "Configuracion.ProgramaNoEditable" or "Configuracion.ProgramaVigente" => StatusCodes.Status409Conflict,
            // HU-28: decisión sobre un programa que ya no está pendiente, versión revisada vieja o decisión simultánea.
            RevisionErrors.CodigoNoEstaPendiente or RevisionErrors.CodigoVersionDesactualizada or "Concurrencia.Conflicto"
                => StatusCodes.Status409Conflict,
            "Revision.ObservacionesRequeridas" or "Revision.ObservacionesDemasiadoLargas" or "Revision.ComentarioDemasiadoLargo"
                => StatusCodes.Status400BadRequest,
            var codigo when ErroresDeFormatoDeConfiguracion.Contains(codigo) => StatusCodes.Status400BadRequest,
            // HU-29: los demás (Donante.Inactivo, Programa.DisponibleInsuficiente, Aporte.Inexistente, Aporte.NetoNegativo,
            // Programa.DonanteNoRegistrado, Programa.PeriodoInexistente) son reglas de negocio → 422 por defecto.
            "Donante.NoEncontrado" => StatusCodes.Status404NotFound,
            "Universidad.NoEncontrada" or "Convenio.DocumentoNoEncontrado" => StatusCodes.Status404NotFound,
            // HU-33: formato de la reserva → 400; reserva inexistente → 404; origen con reserva vigente → 409.
            "Reserva.MontoInvalido" or "Reserva.OrigenInvalido" or "Reserva.OrigenRequerido" or "Reserva.PeriodoRequerido"
                => StatusCodes.Status400BadRequest,
            "Reserva.NoEncontrada" => StatusCodes.Status404NotFound,
            "Reserva.OrigenYaReservado" or "Reserva.NoVigenteParaOferta" or "Reserva.OperacionEnConflicto"
                or "Reserva.ResultadoDeLiberacionNoDisponible" => StatusCodes.Status409Conflict,
            // HU-34/HU-35: oferta inexistente → 404; ajena → 403; ya respondida u oferta vigente repetida → 409; motivo largo → 400.
            "Oferta.NoEncontrada" => StatusCodes.Status404NotFound,
            // HU-37: compromiso inexistente o ajeno → 404; archivo inválido → 400; en revisión o aprobado → 409; Firebase → 503.
            "Compromiso.NoEncontrado" or "Compromiso.BecaNoEncontrada" => StatusCodes.Status404NotFound,
            "Compromiso.ArchivoInvalido" => StatusCodes.Status400BadRequest,
            "Compromiso.EnRevision" or "Compromiso.YaAprobado" => StatusCodes.Status409Conflict,
            "Compromiso.NoEsDelBecario" or "Compromiso.ConflictoDeInteres" => StatusCodes.Status403Forbidden,
            // HU-38: no está en revisión → 409; rechazo sin motivo o demasiado largo → 400.
            "Compromiso.NoEstaEnRevision" => StatusCodes.Status409Conflict,
            "Compromiso.MotivoObligatorio" or "Compromiso.MotivoDemasiadoLargo" => StatusCodes.Status400BadRequest,
            "Compromiso.ArchivoNoGuardado" => StatusCodes.Status503ServiceUnavailable,
            "Oferta.NoEsDelPostulante" => StatusCodes.Status403Forbidden,
            "Oferta.YaRespondida" or "Oferta.YaExisteParaLaPostulacion" => StatusCodes.Status409Conflict,
            "Oferta.MotivoDemasiadoLargo" => StatusCodes.Status400BadRequest,
            // HU-31: costo inexistente → 404; costo ya usado en cálculos (CA-31.4, RD-10) → 409.
            "Costo.NoEncontrado" => StatusCodes.Status404NotFound,
            "Costo.YaUsadoEnCalculos" => StatusCodes.Status409Conflict,
            UniversidadErrors.CodigoIdentificacionDuplicada => StatusCodes.Status409Conflict,
            var codigo when ErroresDeFormatoDeUniversidades.Contains(codigo) => StatusCodes.Status400BadRequest,
            DonanteErrors.CodigoIdentificacionDuplicada => StatusCodes.Status409Conflict,
            var codigo when ErroresDeFormatoDeDonantesYAportes.Contains(codigo) => StatusCodes.Status400BadRequest,
            _ => StatusCodes.Status422UnprocessableEntity
        };

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = error.Codigo,
            Detail = error.Descripcion,
            Type = $"https://httpstatuses.com/{statusCode}"
        };

        // HU-29 (CA-29.1): el id del donante ya registrado, para que el cliente ofrezca usarlo.
        if (error.Codigo == DonanteErrors.CodigoIdentificacionDuplicada)
        {
            var existente = error.Detalles?.FirstOrDefault(d => d.Codigo == "donanteExistenteId")?.Elemento;
            if (existente is not null) problemDetails.Extensions["donanteExistenteId"] = existente;
        }
        // HU-27: todos los faltantes de completitud juntos (configuracion-completitud.spec.md §1).
        // HU-30 (CA-30.2): el id de la universidad ya registrada.
        else if (error.Codigo == UniversidadErrors.CodigoIdentificacionDuplicada)
        {
            var existente = error.Detalles?.FirstOrDefault(d => d.Codigo == "universidadExistenteId")?.Elemento;
            if (existente is not null) problemDetails.Extensions["universidadExistenteId"] = existente;
        }
        // HU-31 (FA-2): la carrera señalada por el error de costo.
        else if (error.Detalles is { Count: > 0 } detalles && detalles.All(d => d.Codigo == "carreraId"))
            problemDetails.Extensions["carreras"] = detalles.Select(d => d.Elemento).ToList();
        else if (error.Detalles is { Count: > 0 })
            problemDetails.Extensions["faltantes"] = error.Detalles
                .Select(d => new { codigo = d.Codigo, elemento = d.Elemento })
                .ToList();

        return new ObjectResult(problemDetails)
        {
            StatusCode = statusCode
        };
    }
}
