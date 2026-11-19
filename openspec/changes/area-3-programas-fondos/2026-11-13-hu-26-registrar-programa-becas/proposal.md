# Propuesta: HU-26 Registrar un programa de becas

- **Código:** HU-26
- **Área:** 3 – Programas, Fondos y Otorgamiento de Becas
- **RF:** RF-11
- **Prioridad:** Debe tener
- **Actor principal:** Dirección de la Fundación
- **Actor secundario:** Coordinador de programa (queda asignado como responsable)
- **Reglas aplicables:** RN-12, RD-09, RN-03
- **Estado del cambio:** Propuesto
- **Fecha:** 2026-11-13

---

## 1. Por qué (Why)

La Fundación necesita una estructura formal y presupuestada antes de poder recibir postulaciones, emitir ofertas o desembolsar fondos. Hoy no existe un punto único donde la Dirección defina **qué** beca se ofrece (tipo de cobertura, cupo, duración), **quién** la financia (donantes y aportes) y **quién** la gestiona (Coordinador responsable).

Registrar el programa resuelve tres problemas de negocio:

1. **Respaldo financiero desde el inicio.** Un programa no puede existir sin al menos un aporte mayor que cero de un donante activo, de modo que ninguna beca futura se comprometa sin fondos (base de RN-04 y HU-33).
2. **Presupuesto confiable.** El presupuesto total se **deriva** de la suma de los aportes y nunca se escribe a mano (RD-09), evitando discrepancias entre lo prometido y lo recaudado.
3. **Responsabilidad clara.** Cada programa nace con un único Coordinador responsable, el único que podrá configurarlo (HU-27), lo que delimita el alcance de acceso y la trazabilidad (RN-12, RN-03).

El programa queda en estado **En configuración**: aún no es Vigente ni admite convocatorias. Esa habilitación llega con HU-27 (configurar) y HU-28 (aprobar).

---

## 2. Requisito OpenSpec

El sistema **MUST** registrar un programa de becas solo con:

- nombre único dentro del periodo académico de inicio,
- tipo de cobertura válido,
- cupo mayor que cero,
- duración en periodos académicos mayor que cero,
- al menos un aporte mayor que cero de un donante registrado y activo,
- un Coordinador de programa responsable.

El sistema **MUST** calcular el presupuesto total como la suma de los aportes (RD-09) y **MUST NOT** permitir fijarlo manualmente.

El sistema **MUST** validar el tipo de cobertura así:

- Cobertura total: sin parámetros adicionales.
- Cobertura parcial: porcentaje entero entre 1 y 99.
- Monto fijo por periodo: monto mayor que cero.

El sistema **MUST** crear el programa en estado `En configuración`, registrar los eventos de bitácora con actor, fecha, hora y justificación (RN-03) y notificar al Coordinador responsable.

El sistema **MUST** permitir el registro únicamente a usuarios con rol Dirección que hayan iniciado sesión con verificación en dos pasos (RN-12); cualquier otro rol **MUST** recibir acceso denegado.

El sistema **MUST NOT** ofrecer donantes inactivos al agregar aportes.

El sistema **SHOULD** devolver todos los errores de validación del formulario en una sola respuesta, señalando cada campo.

En un programa **En configuración**, la Dirección **MUST** poder modificar sus datos repitiendo todas las validaciones (FA-5). En un programa **Vigente**, solo **MUST** poder agregar aportes (HU-29) y aumentar el cupo.

La Dirección **MUST** poder cambiar el Coordinador responsable; el anterior **MUST** perder acceso a las acciones del programa (FA-6).

---

## 3. Criterios de Aceptación (Gherkin)

### 3.1 Flujo principal

**Escenario CA-26.1: Registro válido de un programa de cobertura parcial**
```gherkin
DADO que la Dirección inició sesión con verificación en dos pasos
  Y existe el periodo académico "2026-2"
  Y existen dos donantes activos
  Y existe un usuario con rol Coordinador de programa
CUANDO registra un programa de cobertura parcial al 50%, cupo 10 y duración 4 periodos
  Y agrega aportes de 30.000 y 20.000
  Y asigna al Coordinador responsable
ENTONCES el programa queda en estado "En configuración"
  Y su presupuesto total es 50.000
  Y se registra el evento ProgramaDeBecaRegistrado
  Y se notifica al Coordinador responsable que debe completar la configuración
```

**Escenario CA-26.5: Responsable asignado**
```gherkin
DADO un programa recién registrado
CUANDO el Coordinador responsable consulta sus notificaciones
ENTONCES encuentra la notificación de configuración pendiente
  Y es el único Coordinador que puede configurar ese programa
```

### 3.2 Flujos alternos

**Escenario CA-26.3 / FA-1: Nombre repetido en el periodo**
```gherkin
DADO un programa "Beca Excelencia" existente en el periodo "2026-1"
CUANDO la Dirección registra otro programa llamado "Beca Excelencia" en "2026-1"
ENTONCES el sistema rechaza el registro
  Y solicita otro nombre
  Y no se crea ningún programa ni evento
```

**Escenario FA-1b: Mismo nombre en otro periodo**
```gherkin
DADO un programa "Beca Excelencia" existente en el periodo "2026-1"
CUANDO la Dirección registra "Beca Excelencia" en el periodo "2026-2"
ENTONCES el registro es válido
```

**Escenario CA-26.2 / FA-2: Sin aportes o aporte en cero**
```gherkin
DADO un programa con datos completos y sin aportes
CUANDO la Dirección elige Guardar
ENTONCES el sistema rechaza el registro
  Y indica que se requiere al menos un aporte mayor que cero
```

```gherkin
DADO un programa cuyo único aporte es 0
CUANDO la Dirección elige Guardar
ENTONCES el sistema rechaza el registro
```

**Escenario FA-3: Donante inactivo**
```gherkin
DADO un donante en estado Inactivo
CUANDO la Dirección agrega los donantes del programa
ENTONCES el sistema no ofrece al donante inactivo
```

**Escenario FA-4: Cobertura inconsistente**
```gherkin
DADO un programa de cobertura parcial
CUANDO el porcentaje es 0, 100 o mayor
ENTONCES el sistema rechaza el registro y señala el campo "porcentaje"
```

```gherkin
DADO un programa de monto fijo por periodo
CUANDO el monto está vacío o es menor o igual a cero
ENTONCES el sistema rechaza el registro y señala el campo "monto"
```

**Escenario: Cupo o duración inválidos**
```gherkin
CUANDO la Dirección registra un programa con cupo 0 o duración 0
ENTONCES el sistema rechaza el registro y señala cada campo inválido
```

**Escenario FA-5: Modificar un programa En configuración**
```gherkin
DADO un programa en estado "En configuración"
CUANDO la Dirección cambia sus datos y guarda
ENTONCES se repiten todas las validaciones
  Y se registra el evento ProgramaDeBecaModificado
```

**Escenario FA-5b: Programa Vigente con restricciones**
```gherkin
DADO un programa en estado "Vigente"
CUANDO la Dirección intenta cambiar el nombre, la cobertura o la duración
ENTONCES el sistema rechaza el cambio
```

```gherkin
DADO un programa en estado "Vigente"
CUANDO la Dirección aumenta el cupo o agrega un aporte
ENTONCES el cambio se acepta
```

```gherkin
DADO un programa en estado "Vigente" con cupo 10
CUANDO la Dirección intenta reducir el cupo a 8
ENTONCES el sistema rechaza el cambio
```

**Escenario FA-6: Cambiar el Coordinador responsable**
```gherkin
DADO un programa con Coordinador responsable "A"
CUANDO la Dirección asigna al Coordinador "B"
ENTONCES "B" queda como único responsable
  Y "A" pierde acceso a las acciones del programa
  Y se registra el evento CoordinadorDeProgramaAsignado
  Y se notifica a "B"
```

### 3.3 Flujos de excepción y seguridad

**Escenario CA-26.4: Presupuesto derivado**
```gherkin
DADO un programa con aportes de 30.000 y 20.000
CUANDO se intenta fijar el presupuesto total a mano en 60.000
ENTONCES la operación no se permite
  Y el presupuesto total sigue siendo 50.000
```

**Escenario CA-26.6: Acceso**
```gherkin
DADO un usuario sin rol de Dirección
CUANDO intenta registrar un programa
ENTONCES se le niega el acceso
  Y no se crea ningún programa
```

**Escenario RN-12: Sin verificación en dos pasos**
```gherkin
DADO un usuario con rol Dirección que no completó la verificación en dos pasos
CUANDO intenta registrar un programa
ENTONCES se le niega el acceso
```

**Escenario: Precondición sin Coordinador**
```gherkin
DADO que no existe ningún usuario con rol Coordinador de programa
CUANDO la Dirección intenta registrar un programa
ENTONCES el sistema rechaza el registro e indica que falta un Coordinador
```

**Escenario: Usuario asignado no es Coordinador**
```gherkin
CUANDO la Dirección asigna como responsable a un usuario sin rol Coordinador de programa
ENTONCES el sistema rechaza el registro
```

**Escenario: Periodo inexistente**
```gherkin
CUANDO la Dirección elige un periodo académico que no existe
ENTONCES el sistema rechaza el registro
```

**Escenario RN-03: Atomicidad y bitácora**
```gherkin
DADO un registro válido
CUANDO falla la escritura de la bitácora o de cualquiera de los aportes
ENTONCES no se persiste el programa ni sus aportes (todo o nada)
```

```gherkin
DADO un registro válido exitoso
ENTONCES la bitácora contiene actor, fecha, hora y justificación del evento
```

**Escenario: Falla de notificación**
```gherkin
DADO un programa registrado correctamente
CUANDO falla el envío de la notificación al Coordinador
ENTONCES el programa permanece registrado
  Y el envío se reintenta en segundo plano
```

---

## 4. Límites y Pruebas

### 4.1 Cobertura mínima

- **Cobertura de pruebas exigida: 90 %** (líneas y ramas) sobre las capas de Dominio y Aplicación de esta HU.
- Cada criterio de aceptación (CA-26.1 a CA-26.6) y cada flujo alterno (FA-1 a FA-6) **MUST** tener al menos una prueba automatizada que lo referencie por código.
- Las invariantes de dominio **MUST** probarse con pruebas unitarias sin infraestructura (sin base de datos ni red).
- Los casos de uso **MUST** probarse con dobles de prueba (mocks) de los puertos.
- La capa de infraestructura **SHOULD** contar con pruebas de integración para el repositorio y la restricción de unicidad.

### 4.2 Restricciones de DTO y datos

| Campo | Regla |
|---|---|
| `nombre` | Obligatorio, 3 a 120 caracteres, sin espacios al inicio/fin; unicidad por periodo sin distinguir mayúsculas |
| `descripcion` | Opcional, máximo 1.000 caracteres |
| `periodoAcademicoInicioId` | Obligatorio, debe existir |
| `tipoCobertura` | Enumeración: `Total`, `Parcial`, `MontoFijo` |
| `porcentaje` | Solo si `Parcial`; entero entre 1 y 99 |
| `montoFijoPorPeriodo` | Solo si `MontoFijo`; decimal mayor que 0 |
| `cupo` | Entero mayor que 0 |
| `duracionPeriodos` | Entero mayor que 0 |
| `permiteAcumulacion` | Booleano (RF-01) |
| `exigeCompromiso` | Booleano (RF-17) |
| `coordinadorId` | Obligatorio, usuario con rol Coordinador de programa |
| `aportes[]` | Mínimo 1 elemento; cada uno con `donanteId` (activo) y `monto` > 0 |

Restricciones adicionales:

- Los montos monetarios usan `decimal` con dos decimales; **no** se usa `float` ni `double`.
- El DTO de entrada **MUST NOT** incluir `presupuestoTotal` ni `estado`; son calculados por el servidor (RD-09). Si llegan en la petición se ignoran o se rechazan con error 400.
- Los DTO de entrada y salida **MUST NOT** exponer entidades de dominio.
- Los aportes creados al registrar son inmutables (RD-10); su corrección se hace con ajustes (HU-29).
- Todo registro y modificación **MUST** ejecutarse en una sola transacción.

### 4.3 Fuera de alcance

- Configuración de universidades, carreras, permanencia, renovación y plazos (HU-27).
- Aprobación del programa (HU-28).
- Alta de donantes y aportes independientes (HU-29).
- Publicación de convocatorias (HU-03).
