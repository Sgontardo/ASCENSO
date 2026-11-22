# Design: HU-27 Configurar elegibilidad, permanencia y renovación del programa

## Context

Ver `proposal.md` (Why) y `specs/configuracion-completitud.spec.md` (requisitos). Estado actual de `src/Becas.*` (HU-26, en `develop`):

- **`ProgramaDeBeca`:** registro, modificación, cambio de Coordinador y aumento de cupo. Estados `EnConfiguracion`, `PendienteDeAprobacion` y `Vigente` (enum), pero ningún método pasa de En configuración a otro estado. No tiene configuración.
- **Autorización:**
  - `AutorizacionBehavior` exige tipo Dirección + 2FA para **todo** `ICommand`; un comando del Coordinador nunca pasaría.
  - `IUsuarioActual` lo implementa `UsuarioActualContext`, con valores fijos (Dirección, 2FA) que **no** se leen del JWT.
  - La API tiene solo la política `RequiereDireccion2FA` y el esquema de autenticación de prueba registrado en `Program.cs`.
- **Bitácora y notificación:** cada handler escribe con `IBitacora` dentro de la transacción de `TransaccionBehavior`; `INotificador` solo sabe notificar al Coordinador.
- **Persistencia:** EF Core sobre SQLite con `EnsureCreated`, sin migraciones ni token de concurrencia.
- **Universidades aliadas:** no existen todavía (HU-30).

Modelo de referencia:
- `docs/ddd/area-3/06-agregado-programa-de-beca.md` (configuración, máquina de estados, INV-PRG-08 a INV-PRG-10), `12-value-objects.md` (VO de configuración), `13-servicios-fabricas-y-repositorios.md` (`VerificadorDeCompletitud`, `IUniversidadesElegiblesReader`), `18-arquitectura-hexagonal-y-antipatrones.md` (pipeline de behaviors).
- Decisiones D-A3-09 (sin versiones de configuración) y deuda técnica en `19-decisiones-y-supuestos.md`.

## Goals / Non-Goals

**Goals:**
- Configuración del programa como parte del agregado `ProgramaDeBeca`, con completitud verificada en el dominio y probada sin base de datos.
- Envío a aprobación con todos los faltantes en una respuesta.
- Autorización por comando y alcance del Coordinador responsable, leídos del JWT.

**Non-Goals:**
- Registrar universidades, convenios, carreras y costos (HU-30, HU-31). Aquí solo se **leen** por un puerto.
- Aprobar o devolver (HU-28). `ProgramaDeBeca.Aprobar` y `Devolver` no se crean.
- Versionar la configuración de un programa Vigente para el siguiente ciclo (D-A3-09): Vigente simplemente rechaza cambios.
- Migrar a PostgreSQL, outbox, Keycloak real y mover el código a `src/Programas/` (carpeta prevista, todavía no existe) (deuda técnica de la HU-26, planificada para la HU-29).

## Decisions

### 1. La configuración vive en `ProgramaDeBeca` (no es otro agregado)

`ConfiguracionDelPrograma` es una entidad hija del programa (0..1). El envío cambia el estado del programa, así que la configuración y el estado deben ser consistentes en la misma transacción (`05-agregados-resumen.md`).

```csharp
public sealed class ConfiguracionDelPrograma
{
    public IReadOnlyList<UniversidadElegible> Universidades { get; }
    public IReadOnlyList<CondicionDePermanencia> Condiciones { get; }
    public ReglasDeRenovacion? Renovacion { get; }        // nullable: el guardado parcial lo admite
    public PlazosDelPrograma? Plazos { get; }
    public string? TextoDelCompromiso { get; }

    public static Result<ConfiguracionDelPrograma> Crear(BorradorDeConfiguracion borrador, bool exigeCompromiso);
    //  valida solo formato: nombres únicos, mínimo ≤ máximo, universidades sin repetir, enteros ≥ 0.
    //  Si !exigeCompromiso, descarta días y texto del compromiso (CA-27.5).
}

// en ProgramaDeBeca
public Result GuardarConfiguracion(ConfiguracionDelPrograma configuracion, Guid actorId, DateTimeOffset ahora); // → ConfiguracionDeProgramaGuardada
public Result EnviarAAprobacion(Guid actorId, DateTimeOffset ahora);                                         // → ConfiguracionDeProgramaEnviada
public bool EsResponsable(Guid usuarioId) => CoordinadorId == usuarioId;
```

- `GuardarConfiguracion` y `EnviarAAprobacion` fallan con `Configuracion.ProgramaNoEditable` si el estado no es En configuración. Si el estado es Vigente, el error es `Configuracion.ProgramaVigente`, con el mensaje "el cambio requiere una nueva configuración aprobada desde el siguiente ciclo" (FA-6).
- `EnviarAAprobacion` evalúa la completitud. Si falla, devuelve `Configuracion.Incompleta` con la lista de faltantes y **no** cambia el estado (INV-PRG-08).
- `BorradorDeConfiguracion` es el DTO de dominio sin validar (como `DefinicionDeRubrica` en el Área 2).

### 2. Completitud como Specification compuesta

`VerificadorDeCompletitud` (servicio de dominio) aplica una lista de `IReglaDeCompletitud` y junta **todos** los faltantes en un `ResultadoDeCompletitud`:

| Regla | Código de faltante | Escenario |
|---|---|---|
| `TieneUniversidadConCarreras` | `Configuracion.SinUniversidades`, `Configuracion.UniversidadSinCarreras` (con `UniversidadId`) | FA-2 |
| `TieneCondiciones` | `Configuracion.SinCondiciones` | Sin condiciones |
| `TieneUnaCondicionBase` | `Configuracion.CondicionBaseRequerida` | Condición base |
| `CondicionesValidas` | `Configuracion.CondicionSinConsecuencia`, `Configuracion.CondicionNumericaSinLimite` (con el nombre) | CA-27.4, FA-3 |
| `RenovacionCompleta` | `Configuracion.RenovacionIncompleta` | FA-4 |
| `PlazosValidos` | `Configuracion.PlazoInvalido` (con el campo) | FA-4 |
| `CompromisoCoherente` | `Configuracion.CompromisoIncompleto` (solo si se exige) | CA-27.5 |

Una regla nueva es una clase nueva (abierto/cerrado). La validación de convenio Vigente y carreras **no** es una regla de dominio: necesita la HU-30 y se hace en aplicación (decisión 4).

### 3. Value Objects

| VO | Regla |
|---|---|
| `UniversidadElegible` | `UniversidadId` + `CarreraIds` (sin repetir). En el guardado puede tener 0 carreras; el envío exige ≥ 1. |
| `CondicionDePermanencia` | Nombre 3–100 caracteres; `TipoDeDato` (`Numero`, `SiNo`, `Archivo`, `Texto`); `Minimo`/`Maximo` solo si es número, mínimo ≤ máximo; `Obligatoria`; `Consecuencia?` (`LlamadoDeAtencion`, `Suspension`, `Revocacion`); `EsPromedioMinimo` (base: numérica, con mínimo entre 0 y 20). |
| `ReglasDeRenovacion` | `PromedioMinimo` (0 < x ≤ 20), `VentanaDeSolicitudEnDias` (> 0), `ExcepcionAConclusionAutomatica`. |
| `PlazosDelPrograma` | `DiasParaResponderOferta`, `DiasParaEntregarCompromiso?`, `DuracionMaximaDePausaEnDias`, `DiasParaReporteAcademico`, `DiasDeAntelacionDeRecordatorios`. |
| `ResultadoDeCompletitud` | Lista de `Faltante(codigo, elemento)`; `EstaCompleta` si está vacía. |

En el guardado parcial, la consecuencia y los límites pueden faltar (por eso son opcionales en el VO); el envío los exige. Los nombres coinciden con lo que consume el Área 5 (`IConfiguracionDelPrograma`, D-A3-05).

### 4. Elegibilidad por un puerto, verificada en el servidor

```csharp
public interface IUniversidadesElegiblesReader
{
    Task<IReadOnlyList<UniversidadConConvenioVigente>> ObtenerAsync(CancellationToken ct);  // con sus carreras
}
```

- La consulta `ObtenerUniversidadesElegibles` alimenta la interfaz (CA-27.2, CA-27.3).
- `GuardarConfiguracionHandler` y `EnviarConfiguracionHandler` vuelven a cargar la lista y rechazan, **antes** de llamar al agregado, toda universidad sin convenio Vigente (`Configuracion.ConvenioNoVigente`) y toda carrera ajena a su convenio (`Configuracion.CarreraFueraDelConvenio`). En el envío, estos errores se suman a los faltantes de completitud en la misma respuesta.
- **Adaptador hasta la HU-30:** `UniversidadesElegiblesSimuladas` en Infraestructura, con datos sembrados, registrado **solo** en `Development` y en las pruebas (D-A2-08). La HU-30 lo reemplaza por la lectura del agregado `UniversidadAliada`, sin tocar los handlers.

### 5. Autorización por comando y alcance del programa (AOP)

Corrige aquí la deuda técnica 2 de `19-decisiones-y-supuestos.md` porque esta es la primera HU con un actor distinto de la Dirección.

```csharp
[AttributeUsage(AttributeTargets.Class)]
public sealed class RequiereTipoDeUsuarioAttribute(params string[] tipos) : Attribute { public bool Requiere2FA { get; init; } = true; }

public interface IOperacionDelPrograma { Guid ProgramaId { get; } }   // marca para el alcance
```

| Behavior | Regla |
|---|---|
| `AutorizacionBehavior` (cambia) | Lee el atributo del request. Sin atributo → acceso denegado (seguro por defecto). Tipo no incluido o sin 2FA → `Programa.AccesoDenegado`. |
| `AlcanceDelProgramaBehavior` (nuevo) | Si el request es `IOperacionDelPrograma` y el usuario es Coordinador, carga el programa y exige `EsResponsable(usuario)`; si no, `Programa.AccesoDenegado` (CA-27.6). Si el programa no existe, `Programa.NoEncontrado`. |

- Orden: `Autorizacion → AlcanceDelPrograma → Validacion → Transaccion → Handler`.
- Los comandos de la HU-26 declaran `[RequiereTipoDeUsuario("Direccion")]`, así que su comportamiento no cambia.
- Las consultas de esta HU también llevan el atributo y el alcance (el behavior se registra para `IRequest`, no solo para `ICommand`).
- **`IUsuarioActual` desde el JWT:** se reemplaza el `UsuarioActualContext` de valores fijos por `UsuarioActualDesdeClaims` en la API: `sub` → `UsuarioId`, `ClaimTypes.Role` → tipo de usuario, claim `2fa` (y `amr` con `otp`, que es lo que emitirá Keycloak) → `Tiene2FA`. Funciona igual con el esquema de prueba y con Keycloak.
- **API:** nueva política `RequiereCoordinador2FA` (tipo Coordinador + 2FA). La verificación de "responsable" la hace el behavior, porque depende de datos del programa, no del token.

### 6. Programa Vigente: rechazo sin versiones (D-A3-09)

El Avance pide, para un programa Vigente con ciclo Abierto o becas vigentes, "una nueva configuración aprobada que aplique desde el siguiente ciclo". Para la ruta mínima, cualquier cambio a la configuración de un programa Vigente se rechaza con ese mensaje. Así no hace falta consultar ciclos (Área 1) ni becas (Área 5), que todavía no existen en código. Versionar la configuración (`AplicaDesdeCicloId`) queda como mejora documentada en el DDD.

### 7. Casos de uso (MediatR, CQRS)

| Comando / consulta | Autorización | Flujo |
|---|---|---|
| `GuardarConfiguracionDelPrograma` (`IOperacionDelPrograma`) | Coordinador + 2FA + responsable | Elegibilidad (decisión 4) → `ConfiguracionDelPrograma.Crear` → `programa.GuardarConfiguracion` → bitácora |
| `EnviarConfiguracionAAprobacion` (`IOperacionDelPrograma`) | igual | Elegibilidad → `programa.EnviarAAprobacion` → bitácora → aviso a la Dirección **después** del commit |
| `ObtenerConfiguracion` | igual | DTO de la configuración y el estado del programa |
| `ObtenerUniversidadesElegibles` | Coordinador + 2FA + responsable | Lista del puerto |

- **Bitácora por eventos:** el handler no escribe la bitácora. Después de llamar al agregado publica sus eventos en proceso (`PublicadorDeEventosDeDominio` → `IPublisher.Publish`, con el actor y la justificación) y los manejadores `ConfiguracionDeProgramaGuardadaBitacoraHandler` y `ConfiguracionDeProgramaEnviadaBitacoraHandler` escriben la entrada. Como la publicación ocurre dentro de `TransaccionBehavior`, si la bitácora falla el cambio no se confirma (RN-03). El guardado registra solo los apartados modificados. La HU-29 llevará este despacho a la unidad de trabajo (outbox) para todo el servicio.
- **Notificación:** `ConfiguracionDeProgramaEnviadaNotificacionHandler` reacciona al evento y llama a `INotificador.NotificarDireccionAsync(programaId, nombrePrograma, accion)`; atrapa cualquier falla para que el aviso nunca revierta el envío, y el adaptador reintenta en segundo plano.
- El DTO de entrada **no** incluye el estado del programa.

### 8. API

| Método y ruta | Política | Respuestas |
|---|---|---|
| `GET /api/programas/{id}/universidades-elegibles` | `RequiereCoordinador2FA` | 200, 403 |
| `GET /api/programas/{id}/configuracion` | `RequiereCoordinador2FA` | 200, 403, 404 |
| `PUT /api/programas/{id}/configuracion` | `RequiereCoordinador2FA` | 204, 400 (formato), 403, 404, 409 (programa no editable), 422 (elegibilidad) |
| `POST /api/programas/{id}/configuracion/enviar` | `RequiereCoordinador2FA` | 204, 403, 404, 409, 422 (`Configuracion.Incompleta` con la lista de faltantes en `ProblemDetails.extensions.faltantes`) |

### 9. Persistencia (revisada al implementar)

- `ProgramaDeBeca.Configuracion` se guarda como **documento JSON** en la columna `Configuracion` de `ProgramasDeBeca` (`ConfiguracionDelProgramaJson`: `ValueConverter` + `ValueComparer`) y se reconstruye con las fábricas del dominio (`UniversidadElegible.Crear`, `CondicionDePermanencia.Crear`, …, `ConfiguracionDelPrograma.Crear`).
- **Por qué no `OwnsOne`/`OwnsMany` como se planeó:** los VO de la configuración son inmutables, sin constructor sin parámetros ni setters y sin identidad. Mapearlos como tablas propias exigía cambiar el dominio solo para EF Core. La configuración siempre se lee y se reemplaza completa junto con su programa, así que un documento es su forma natural; en PostgreSQL (HU-29) será `jsonb`.
- La unicidad de universidades y de nombres de condición la garantiza `ConfiguracionDelPrograma.Crear` (no hay índices únicos de base de datos para ellas).
- **Limitación actual en SQLite (trade-off aceptado):** con la configuración guardada como texto JSON, SQLite no permite filtrar por SQL qué programas aceptan una universidad o una carrera específica (por ejemplo, `WHERE configuracion contiene UniversidadId = X`). Hoy ningún caso de uso lo necesita: la HU-27 siempre lee y reemplaza la configuración de **un** programa por su Id. El primero que lo necesitará es el vencimiento de convenios de la HU-30, para avisar a los Coordinadores de los programas afectados.
- **Cómo se resuelve al migrar a PostgreSQL (HU-29):** la columna pasa a `jsonb` y se consulta con sus operadores (`configuracion @> '{"universidades":[{"universidadId":"…"}]}'`) apoyados en un índice GIN, sin cambiar el dominio ni el convertidor. Alternativa si se prefiere SQL relacional: una proyección de lectura `universidades_elegibles_por_programa` alimentada por `ConfiguracionDeProgramaGuardada` (CQRS).
- Sigue sobre SQLite y `EnsureCreated` (deuda técnica 1, HU-29). Al migrar a PostgreSQL se agrega `xmin` como token de concurrencia.

## Risks / Trade-offs

- **[Adaptador simulado de universidades]** → Sin la HU-30 no hay convenios reales. El adaptador solo se registra en `Development` y pruebas, y una prueba de integración verifica que en `Production` no se registra. Si la HU-30 se atrasa, la HU-27 no puede usarse en producción.
- **[Configuración en JSON]** → No se puede consultar con SQL "qué programas aceptan la universidad X" sin funciones JSON. Lo necesitará el vencimiento de convenios (HU-30) para avisar a los Coordinadores; en PostgreSQL se resuelve con un índice GIN sobre `jsonb` o con una proyección de lectura.
- **[Sin token de concurrencia]** → Dos sesiones del mismo Coordinador pueden pisarse (gana el último guardado). Es el mismo riesgo de la HU-26 y se cierra con `xmin` en la HU-29.
- **[Cambiar `AutorizacionBehavior` afecta a la HU-26]** → Todas sus pruebas deben seguir en verde; se agrega una prueba de arquitectura que exige el atributo en todo comando y consulta.
- **[`Vigente` rechaza todo cambio]** → Es más estricto que el Avance (que lo prohíbe con ciclo Abierto o becas vigentes). Para un programa Vigente sin ciclos ni becas no se puede corregir la configuración; la Dirección no tiene forma de devolverlo (HU-28 solo devuelve desde Pendiente). Ver Open Questions.

## Migration Plan

- `EnsureCreated` crea la columna nueva solo en bases vacías: hay que borrar el `becas.db` local de desarrollo. Las pruebas de API usan una base temporal por ejecución (`ApiDePrueba`). No hay datos de producción.
- Configuración nueva: ninguna. `.env.example` sin cambios.
- Rollback: revertir el commit de la HU.

## Open Questions

- ¿Un programa Vigente **sin** ciclos ni becas puede volver a configurarse? Hoy no (decisión 6). Si el script de prueba lo pide, se resuelve junto con la HU-28 o con el versionado.
- ¿La escala del promedio mínimo es siempre 0–20? Se asume que sí (escala venezolana); la conversión de otras escalas es del Área 5 (`Promedio`).
- ¿Límite del texto de obligaciones? Se usan 10.000 caracteres, texto plano.
