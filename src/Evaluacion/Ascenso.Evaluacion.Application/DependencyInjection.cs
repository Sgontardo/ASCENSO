using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Auditoria;
using Ascenso.Evaluacion.Application.Comportamientos;
using Ascenso.Evaluacion.Application.Evaluaciones.AnularPorDesactivacion;
using Ascenso.Evaluacion.Application.ListasDeEspera.Vencimiento;
using Ascenso.Evaluacion.Application.Rankings.CasosLimite;
using Ascenso.Evaluacion.Application.Rankings.Consolidar;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Domain.Visibilidad;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Evaluacion.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Registra MediatR con la cadena de behaviors en el orden de D-A2-01
    /// (RegistroTecnico → AlcanceDelPrograma → Validacion → Transaccion), los validadores y los
    /// manejadores de eventos del servicio.
    /// </summary>
    public static IServiceCollection AgregarAplicacion(this IServiceCollection services)
    {
        var ensamblado = typeof(DependencyInjection).Assembly;

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(ensamblado);
            cfg.AddOpenBehavior(typeof(RegistroTecnicoBehavior<,>));
            cfg.AddOpenBehavior(typeof(AutorizacionBehavior<,>));
            cfg.AddOpenBehavior(typeof(AlcanceDelProgramaBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidacionBehavior<,>));
            cfg.AddOpenBehavior(typeof(TransaccionBehavior<,>));
        });

        services.AddValidatorsFromAssembly(ensamblado, includeInternalTypes: true);

        services.AddScoped<IManejadorDeEvento<MiembroDesactivadoDelComite>, AnularEvaluacionesDelMiembroDesactivado>();

        // Servicios de dominio sin estado (12-servicios-fabricas-y-repositorios).
        services.AddSingleton<ServicioDeAsignacion>();
        services.AddSingleton<PoliticaDeVisibilidad>();
        services.AddSingleton<ServicioDeConsolidacion>();
        services.AddSingleton<PoliticaDeLineaDeCorte>();

        // Servicio de aplicación reutilizable por la consolidación manual y el envío adicional (HU-20 RD-86, HU-22).
        services.AddScoped<PreparacionDeLaConsolidacion>();

        // HU-23: decisor (Coordinador responsable o Jefatura activa) y conflictos por rol (RD-99, RD-100).
        services.AddScoped<ResolutorDeDecisor>();
        services.AddScoped<ResolutorDeConflictosDelDecisor>();

        // HU-25: orquestador del cierre automático de listas vencidas (RD-110).
        services.AddScoped<CerrarListasDeEsperaVencidas>();

        // Documentos de auditoría (Tarea 5.3): generador PDF determinista en C# puro.
        services.AddSingleton<GeneradorPdfAuditoria>();

        return services;
    }
}
