# Proposal: HU-27 Configurar elegibilidad, permanencia y renovación del programa

- **Área:** 3 – Programas, Fondos y Otorgamiento de Becas · **RF:** RF-11 (y RF-14, RF-25, RF-26, RF-27) · **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa (responsable) · **Secundario:** Dirección de la Fundación (recibe la solicitud de aprobación)
- **Reglas:** RN-12, RN-03
- **Depende de:** HU-26 (programa En configuración). Usa las universidades aliadas de la HU-30 a través de un puerto (ver design, decisión 4).
- **Habilita:** HU-28 (aprobación) y la configuración que consumen las Áreas 1 y 5.
- **Microservicio:** programas (hoy `src/Becas.*`)

## Why

La HU-26 deja al programa con su estructura presupuestaria, pero todavía no dice **a quién** se le otorga la beca ni **qué debe cumplir** el becario para conservarla. Sin esa definición no se pueden publicar convocatorias (Área 1), evaluar la permanencia ni renovar becas (Área 5).

Esta HU permite al Coordinador responsable fijar, antes de que la Dirección apruebe el programa:

1. **Elegibilidad:** universidades aliadas con convenio Vigente y, de cada una, solo carreras de su convenio (RF-14).
2. **Permanencia:** condiciones que el becario debe cumplir (el promedio mínimo como base) y la consecuencia de incumplirlas: llamado de atención, suspensión o revocación (RF-25).
3. **Renovación:** promedio mínimo, ventana de solicitud y excepción a la conclusión automática (RF-26).
4. **Plazos:** respuesta de la oferta, entrega del compromiso (si se exige), duración máxima de una pausa (RF-27), entrega del reporte académico, antelación de recordatorios y texto de las obligaciones del compromiso.

Además protege a la Dirección: el programa solo pasa a **Pendiente de aprobación** con la configuración **completa**.

## What Changes

- El Coordinador **guarda** la configuración sin enviarla: no se exige completitud, solo formato, y el programa sigue En configuración (`ConfiguracionDeProgramaGuardada`, FA-1).
- El Coordinador **envía a aprobación**. El sistema acepta solo si la configuración está completa y devuelve **todos** los faltantes juntos:
  - al menos una universidad con al menos una carrera (FA-2);
  - al menos una condición de permanencia, exactamente una condición base de promedio mínimo, todas con consecuencia y las numéricas con límite (CA-27.4, FA-3);
  - reglas de renovación completas y todos los plazos mayores que cero (FA-4);
  - días y texto del compromiso solo si el programa lo exige (CA-27.5, FA-5).
  - Al enviar, el programa pasa a **Pendiente de aprobación**, se registra `ConfiguracionDeProgramaEnviada` y se notifica a la Dirección (CA-27.1).
- Solo se ofrecen y aceptan universidades con convenio **Vigente** y carreras **de su convenio**; el servidor lo vuelve a verificar al guardar y al enviar (CA-27.2, CA-27.3).
- La configuración solo se edita con el programa **En configuración**: Pendiente de aprobación y Vigente la rechazan (FA-6).
- Solo el **Coordinador responsable** con verificación en dos pasos guarda o envía (CA-27.6, RN-12). Para eso, la autorización deja de exigir Dirección para todos los comandos: cada comando declara su tipo de usuario y un nuevo behavior verifica el alcance del programa.
- Guardado y envío quedan en la bitácora en la misma transacción; la notificación sale fuera de ella con reintento (RN-03).

**Fuera de alcance:** registrar universidades, convenios y carreras (HU-30), aprobar o devolver (HU-28), publicar ciclos (HU-03), ejecutar consecuencias, renovaciones y pausas (Área 5) y preparar una **nueva configuración** para el siguiente ciclo de un programa Vigente (decisión 6 del design).

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `programas-y-fondos`: agrega los requisitos de configuración del programa y su envío a aprobación.

## Impact

- **Dominio (`src/Becas.Domain/Programas`):** `ConfiguracionDelPrograma` (entidad hija de `ProgramaDeBeca`), VO `UniversidadElegible`, `CondicionDePermanencia`, `ReglasDeRenovacion`, `PlazosDelPrograma`, `ResultadoDeCompletitud`; `VerificadorDeCompletitud`; métodos `GuardarConfiguracion`, `EnviarAAprobacion`, `EsResponsable`; eventos `ConfiguracionDeProgramaGuardada` y `ConfiguracionDeProgramaEnviada`; errores `Configuracion.*`.
- **Aplicación:** comandos `GuardarConfiguracionDelPrograma` y `EnviarConfiguracionAAprobacion`, consultas `ObtenerConfiguracion` y `ObtenerUniversidadesElegibles`, puerto `IUniversidadesElegiblesReader`, atributo `RequiereTipoDeUsuario`, `AutorizacionBehavior` por comando y nuevo `AlcanceDelProgramaBehavior`; `IUsuarioActual` gana el tipo de usuario.
- **Infraestructura:** mapeo EF Core de la configuración; adaptador simulado de universidades elegibles (solo `Development` y pruebas) hasta la HU-30.
- **API:** `GET /api/programas/{id}/configuracion`, `PUT /api/programas/{id}/configuracion`, `POST /api/programas/{id}/configuracion/enviar`, `GET /api/programas/{id}/universidades-elegibles`; política `RequiereCoordinador2FA`.
- **HU-26:** sus comandos declaran `[RequiereTipoDeUsuario(Direccion)]`; el comportamiento no cambia (sus pruebas deben seguir en verde).
- **Modelo de dominio:** `docs/ddd/area-3/06-agregado-programa-de-beca.md`, `12-value-objects.md`, `13-servicios-fabricas-y-repositorios.md` y `18-arquitectura-hexagonal-y-antipatrones.md`.
