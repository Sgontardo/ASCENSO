# 18 · Decisiones y supuestos a confirmar

Heredados de las HU v2 (confirmar con el profesor o el grupo):

1. La evaluación del ciclo comienza con la primera asignación y ahí se congela la rúbrica (RD-06).
2. Método de consolidación: puntaje normalizado y ponderado por evaluador (0–100) y promedio simple entre evaluadores. Si cambia, solo cambian `Rubrica.CalcularPuntaje`, `Puntaje.Promedio` y los CA-18.1, CA-20.1 y CA-22.1.
3. Declaración de conflicto explícita siempre, incluso sin conflicto (D-11).
4. Puntaje mínimo de aprobación opcional por programa.
5. La lista de espera tiene vigencia fijada al emitir el ranking (P-04).
6. El sistema propone y el coordinador emite la oferta (D-06).
7. Estados del equipo: Rúbrica (Borrador, Vigente, Congelada), Evaluación (Asignada, En borrador, Enviada, Anulada), Ranking (Preliminar, Emitido).

Nuevas de este modelo de dominio:

8. **`CicloDeEvaluacion` como agregado** que agrupa rúbrica + periodo de revisión + excepciones, con el mismo Id del ciclo de postulación. Motivo: proteger juntos RN-06b y RD-06. Es un término del equipo; agregarlo al glosario del `project.md`.
9. **`Evaluacion` es un agregado por par postulación–evaluador** (no una colección dentro de la postulación), para cumplir CA-18.6 sin conflictos de concurrencia.
10. **`ListaDeEspera` es un agregado separado del `Ranking`**, porque el ranking emitido es inmutable y la lista cambia durante semanas.
11. **El monto estimado lo calcula el Área 3** (depende de cobertura y costo de matrícula de referencia) y se obtiene por el ACL `ICondicionesDelPrograma`. Acordar el contrato con quien implemente `programas-y-fondos`.
12. **Orden de presentación de empates fuera de la línea de corte:** el ranking los muestra por fecha de recepción de la postulación, solo para que el orden sea estable. No decide cupos (los empates en el corte siempre van a HU-23).
13. **Redondeo:** 2 decimales con `MidpointRounding.AwayFromZero` en puntajes y consolidados.
14. **`Dinero` como Shared Kernel** con Áreas 3 y 4: vive en un paquete común (`Ascenso.SharedKernel`) y cualquier cambio se acuerda entre los tres contextos.
15. **RD-37 (HU-14):** agregar a un miembro ya activo no lo duplica; agregar a un miembro inactivo lo reactiva conservando su historial. Regla implícita; confirmar.
16. **RD-38 (HU-14):** desactivar al miembro que es la jefatura deja el comité sin jefatura (la jefatura siempre es un miembro activo). Regla implícita; confirmar.
17. **RD-39 (HU-14):** desactivar a un miembro solo anula sus evaluaciones Asignadas o En borrador del programa de ese comité; las de otros programas y las Enviadas no cambian. Regla implícita; confirmar.
18. **RD-40 (HU-15):** una modificación inválida de una rúbrica Vigente se rechaza completa y la rúbrica conserva su versión Vigente anterior (no vuelve a Borrador). Regla implícita; confirmar.
19. **RD-41 (HU-15):** no se puede registrar la primera asignación del ciclo si la rúbrica no está Vigente, y la rúbrica se congela una sola vez. Regla implícita (el modelo ya lo suponía en 07); confirmar.
20. **RD-42 (HU-15):** nombre y descripción de cada criterio son obligatorios, y el nombre es único en la rúbrica sin distinguir mayúsculas ni espacios de los extremos. Regla implícita; confirmar.
21. **RD-43 (HU-15):** peso, límites del rango, umbral y puntaje mínimo admiten hasta 2 decimales; la suma de los pesos se compara exacta, sin tolerancia (p. ej. 33,33 + 33,33 + 33,34). Acordado con Sergio el 2026-11-19; confirmar con el grupo.
22. **RD-44 (HU-15):** guardar una rúbrica Vigente sin cambios no registra `RubricaModificada`. Regla implícita; confirmar.
23. **RD-45 (HU-15):** la copia del ciclo anterior es una **consulta**: toma la rúbrica Vigente o Congelada del ciclo más reciente del mismo programa (por fecha de apertura) e incluye criterios, pesos, rangos, umbral y **puntaje mínimo**. No crea un Borrador ni registra eventos hasta que el Coordinador guarda. Reemplaza `RubricaFactory.CopiarDe` y el comando `CopiarRubricaDelCicloAnterior` del modelo original. Acordado con Sergio el 2026-11-19.
24. **RD-46 (HU-15):** el ciclo debe pertenecer al programa de la ruta; si no, se responde como si no existiera (404), sin revelar ciclos de otros programas. Regla implícita de seguridad.
25. **Ciclo de postulación por ACL (HU-15):** Evaluación conoce el ciclo de postulación del Área 1 (existencia, programa y fecha de apertura) mediante el puerto `ICatalogoDeCiclos`, con un adaptador HTTP (`AREA1_CICLOS_URL`) y uno simulado solo en desarrollo y pruebas. Acordar el contrato `GET /ciclos/{id}` con el Área 1.
26. **`GuardarRubrica` atómico (HU-15):** se reemplazan `DefinirCriterios` + `GuardarRubrica` del modelo original por un solo `GuardarRubrica(DefinicionDeRubrica, ahora) → Result`, porque la HU guarda en un único paso y los errores esperados son `Result` (D-A2-02).
27. **RD-47 (HU-16):** la fecha límite de revisión es obligatoria en la primera asignación del ciclo y debe ser futura. Queda fija: las asignaciones posteriores no la piden ni la cambian, y una fecha enviada en ellas se ignora. Cambiar la fecha no está en la HU. Regla implícita; confirmar.
28. **RD-48 (HU-16):** solo se asignan postulaciones del ciclo indicado que están En evaluación. Regla implícita de integridad.
29. **RD-49 (HU-16):** la asignación de varias postulaciones es atómica: si una falla, no se asigna ninguna y se informa cuál y por qué. Acordado con Sergio el 2026-11-19, igual que el lote de miembros de la HU-14.
30. **RD-50 (HU-16):** un evaluador no recibe dos evaluaciones de la misma postulación, **aunque la anterior esté Anulada** (por ejemplo, un miembro desactivado y luego reactivado). Los repetidos o ya asignados se omiten (FA-6). Lo garantiza también un índice único. Acordado con Sergio el 2026-11-19.
31. **RD-51 (HU-16):** el servidor rechaza todo el lote si se elige a alguien que no es miembro activo del comité o que tiene conflicto, aunque la UI no lo ofrezca. Regla implícita de seguridad.
32. **RD-52 (HU-16):** el conflicto declarado con un postulante excluye al miembro de todas las postulaciones de ese postulante **en el mismo ciclo**; en otro ciclo vuelve a estar disponible y declara de nuevo si corresponde. Acordado con Sergio el 2026-11-19.
33. **RD-53 (HU-16):** la excepción de evaluador único se pide solo si la postulación quedaría con exactamente una evaluación válida. Hay una por postulación y ciclo; si ya existe, no se pide ni se registra otra; con ella el mínimo es 1. Una justificación enviada cuando hay dos o más se ignora. Regla implícita; confirmar.
34. **RD-54 (HU-16):** "Requiere reasignación" es una marca de la postulación (al menos una Anulada y válidas por debajo del mínimo), no de la evaluación Anulada. Reemplaza la definición de la HU-14, que mostraba las Anuladas para siempre. Regla implícita; confirmar.
35. **RD-55 (HU-16):** no se asigna con el periodo de revisión Cerrado. La precondición de la HU se protege en el agregado, para que la HU-19 solo tenga que cerrarlo.
36. **Postulaciones por ACL (HU-16):** Evaluación consulta las postulaciones En evaluación de un ciclo con el puerto `ICatalogoDePostulaciones`. Hay un adaptador HTTP (`AREA1_POSTULACIONES_URL`, `GET /ciclos/{id}/postulaciones?estado=EnEvaluacion`) y uno simulado solo para desarrollo y pruebas. Esto reemplaza, por ahora, la proyección local por eventos de 03/13, porque el transporte entre microservicios no está acordado. Acordado con Sergio el 2026-11-19; acordar el contrato con el Área 1.
37. **Conflictos antes de la HU-17:** la fuente de los conflictos son las evaluaciones Anuladas con motivo `Conflicto` (`MiembrosConConflictoCon`). La HU-17 solo tiene que producirlas.
38. **Notificación por evaluación (HU-16):** se publica un `EvaluadorAsignado` por cada evaluación, con la fecha límite. La agrupación del mensaje por evaluador le corresponde al Área 6.
39. **Firmas de `CicloDeEvaluacion` (HU-16):** `RegistrarAsignacion(FechaLimite?, ahora)` y `AutorizarEvaluadorUnico(postulacion, justificacion, coordinador, ahora)` devuelven `Result` y reciben `ahora`, no `IReloj` (D-A2-02 y 17).
40. **RD-56 (HU-17):** solo el evaluador asignado declara y ve el expediente; a cualquier otro usuario la evaluación se responde como no encontrada (404), sin revelar que existe. Acordado con Sergio el 2026-11-19.
41. **RD-57 (HU-17):** la declaración sin conflicto es única: repetirla no cambia su fecha ni registra otro evento. Regla implícita; confirmar.
42. **RD-58 (HU-17):** la declaración con conflicto es definitiva; la evaluación Anulada no admite nuevas declaraciones. Regla implícita (la HU pide confirmar que "no se puede deshacer"); confirmar.
43. **RD-59 (HU-17):** la explicación del conflicto es obligatoria para cualquier causa, no solo para "otra". Regla implícita; confirmar.
44. **RD-60 (HU-17):** la bandeja del evaluador reúne sus evaluaciones no Anuladas de todos los programas en que integra el comité. Regla implícita; confirmar.
45. **RD-61 (HU-17):** la alerta al Coordinador no incluye la causa ni la explicación del conflicto, que quedan solo en la bitácora para auditoría. La alerta se arma desde `EvaluacionAnulada` (motivo `Conflicto`). Acordado con Sergio el 2026-11-19; informar al Área 6.
46. **RD-62 (HU-17):** el vencimiento de la fecha límite no impide declarar; solo el periodo de revisión cerrado (FA-5). Regla implícita; confirmar.
47. **Expediente por ACL (HU-17):** Evaluación consulta el expediente de la postulación con el puerto `IConsultaDeExpediente` (adaptador HTTP `AREA1_EXPEDIENTES_URL`, `GET /postulaciones/{id}/expediente`, y uno simulado solo para desarrollo y pruebas). El catálogo de postulaciones suma universidad y carrera. Acordar ambos contratos con el Área 1.
48. **Bloqueo del ciclo al declarar:** resuelto: lectura con `FOR SHARE` en la HU-18 (decisión 59) y cierre con `FOR UPDATE` en la HU-19 (decisión 72).
49. **Firmas de `Evaluacion` (HU-17):** `DeclararSinConflicto(periodo, ahora)` y `DeclararConflicto(causa, explicacion, periodo, ahora)` devuelven `Result`; los `…Exception` de 08 son `Error` (D-A2-02).
50. **RD-63 (HU-18):** guardar o enviar la evaluación exige la declaración sin conflicto, igual que ver el expediente. Mismo código `Evaluacion.DeclaracionPendiente`, con un mensaje propio para evaluar. Regla implícita (precondición de la HU protegida en el servidor).
51. **RD-64 (HU-18):** el borrador admite notas parciales, pero toda puntuación ingresada debe estar dentro del rango de su criterio y ser de un criterio de la rúbrica del ciclo; el CA-18.3 vale en el borrador y en el envío. Regla implícita; confirmar.
52. **RD-65 (HU-18):** cada guardado reemplaza el borrador completo; el primero pasa la evaluación a En borrador. Guardar el borrador no registra evento en la bitácora del negocio (solo el log técnico), porque la HU solo lista `EvaluacionEnviada`. Regla implícita; confirmar con el grupo si se quiere auditar el borrador.
53. **RD-66 (HU-18):** el envío lleva todas las notas y puede hacerse desde Asignada sin borrador previo; un envío rechazado no guarda nada y la evaluación conserva su estado y su borrador anterior (CA-18.2). Regla implícita; confirmar.
54. **RD-67 (HU-18):** la puntuación admite hasta 2 decimales (como RD-43); el comentario se recorta, no puede ser solo espacios y admite hasta 2000 caracteres. Límite del equipo; confirmar.
55. **RD-68 (HU-18):** la fecha límite vencida no impide guardar ni enviar; solo el periodo de revisión cerrado (FA-4), igual que RD-62. Regla implícita; confirmar.
56. **RD-69 (HU-18):** el evaluador ve sus propias notas y su puntaje; con la revisión abierta, ninguna respuesta le muestra notas, comentarios ni puntajes ajenos, y `EvaluacionEnviada` lleva el puntaje pero no las notas (RN-08). Regla implícita.
57. **RD-70 (HU-18):** dos envíos de la misma evaluación se serializan y el segundo responde "ya fue enviada" (FA-5), aunque lleguen a la vez. Acordado con Sergio el 2026-11-20.
58. **`FOR UPDATE` de la evaluación (HU-18):** los comandos del evaluador (borrador, envío y declaraciones) toman su `Evaluacion` con `SELECT … FOR UPDATE` dentro de la transacción. Reemplaza el "falla por versión y se reintenta" de 15 para el doble envío; `xmin` queda como red de seguridad. Acordado con Sergio el 2026-11-20.
59. **`FOR SHARE` del ciclo adelantado (HU-18):** esos mismos comandos leen el `CicloDeEvaluacion` con `SELECT … FOR SHARE` (orden de bloqueo: evaluación → ciclo). Cierra la decisión 48 del lado de la lectura. Acordado con Sergio el 2026-11-20.
60. **Reloj en microsegundos (HU-18):** `RelojDelSistema` recorta `DateTimeOffset.UtcNow` a microsegundos, la precisión de `timestamptz`, para que la fecha que devuelve un comando sea la misma que se lee después. Acordado con Sergio el 2026-11-20.
61. **`PoliticaDeVisibilidad` diferida (HU-18):** con la revisión abierta nadie ve notas ajenas, y ningún endpoint las expone (la ceguera se cumple por construcción). La política de 12 se crea cuando algo se revele tras el cierre (HU-19 / HU-20). **Resuelta en la HU-19** (decisión 73).
62. **`NotaDeCriterio` parcial (HU-18):** corrige 11: `Puntuacion` y `Comentario` son opcionales para permitir el borrador; la completitud y el rango los verifica `Rubrica.VerificarNotas` y el puntaje `Rubrica.CalcularPuntaje`. Firmas de `Evaluacion.GuardarBorrador / Enviar(notas, rubrica, periodo, ahora) -> Result` (corrige 08).
63. **RD-71 (HU-19):** el avance y el cierre consideran solo las postulaciones En evaluación del ciclo según el catálogo del Área 1; las evaluaciones de postulaciones que ya no están En evaluación no impiden el cierre. Regla implícita; confirmar.
64. **RD-72 (HU-19):** son pendientes las evaluaciones Asignadas o En borrador (las Anuladas no, RD-07). El cierre informa primero las pendientes (FA-1, con postulación y evaluador) y después los mínimos (FA-2). Regla implícita; confirmar.
65. **RD-73 (HU-19):** una postulación En evaluación sin ninguna evaluación impide el cierre y se marca "Sin evaluaciones asignadas"; no es "Requiere reasignación" (RD-54 no cambia). Regla implícita; confirmar.
66. **RD-74 (HU-19):** el cierre es definitivo: no se reabre; cerrar otra vez o sin haber iniciado la revisión se rechaza. Regla implícita; confirmar.
67. **RD-75 (HU-19):** tras el cierre, el evaluador cuya evaluación está Enviada ve las notas, comentarios y puntaje de las demás Enviadas de esa postulación **con el nombre del evaluador**; las Anuladas no se muestran; con su propia evaluación Anulada se le niega (403) y una ajena responde 404 (RD-56). Identidad con nombre acordada con Sergio el 2026-11-21.
68. **RD-76 (HU-19):** el Coordinador ve solo cantidades por estado mientras la revisión esté abierta y todas las evaluaciones Enviadas, con evaluador, notas y puntaje, tras el cierre. Regla derivada de la HU (nota).
69. **RD-77 (HU-19):** la asignación de evaluadores toma el ciclo con `FOR UPDATE`, para serializarse con el cierre y con otras asignaciones del ciclo. Corrige 15.
70. **RD-78 (HU-19):** la alerta de fecha límite vencida con pendientes se registra una sola vez por ciclo (`VencimientoNotificadoEn`), con el Sistema como actor; el periodo no se cierra solo. Acordado con Sergio el 2026-11-21.
71. **RD-79 (HU-19):** `PeriodoDeRevisionCerrado` lleva `ProgramaId` y los evaluadores con evaluaciones Enviadas en el ciclo, para que el Área 6 los notifique (como la decisión 38). Corrige 13.
72. **Cierre con `FOR UPDATE` (HU-19):** el cierre consulta primero el catálogo del Área 1 (fuera del bloqueo), luego toma el ciclo con `FOR UPDATE` y cuenta las evaluaciones en la misma transacción. Cierra la decisión 48.
73. **`PoliticaDeVisibilidad` (HU-19):** servicio de dominio puro con `PuedeVerPuntuacionesCruzadas(periodo, propia) → Result` y `CoordinadorPuedeVerPuntuaciones(periodo) → bool`; el avance y las puntuaciones del comité pasan por ella. Cierra la decisión 61.
74. **Firmas de `CicloDeEvaluacion` (HU-19):** `CerrarPeriodoDeRevision(AvanceDeRevision, coordinadorId, ahora)` y `RegistrarVencimientoDeLaRevision(pendientes, ahora)` devuelven `Result` (corrige 07); `AvanceDeRevision` lleva los cuatro estados y los evaluadores (corrige 11). El proceso programado `AlertarRevisionesVencidas` corre cada hora con Hangfire.
75. **RD-80 — `Dinero` alineado con Área 3 (HU-20):** adopta `D-A3-11` del Área 3 (moneda única de la Fundación, sin campo `Moneda`, `decimal` no-negativo con máx. 2 decimales y `AwayFromZero`). Vive en `Ascenso.Evaluacion.Domain.Comun` para preservar la independencia de microservicio (`D-A2-04`). Acordado con Sergio el 2026-11-22 (actualiza decisión 14 y 11).
76. **RD-81 a RD-86 (HU-20):** puntaje mínimo separado antes del corte (RD-82); `Empate` en el corte bloquea `Emitir`, mientras `PresupuestoInsuficiente` (FA-4) es informativo/opcional (RD-84); rutas unificadas `/ranking`, `/ranking/consolidacion` (crea o recalcula `Preliminar`, rechaza `Emitido`) y `/ranking/emision` (RD-85); puertos externos (Área 1 y Área 3 vía `ICondicionesDelPrograma`) consultados antes de tomar `FOR UPDATE` sobre el ciclo (RD-86). Acordado con Sergio el 2026-11-22.

## Decisiones técnicas transversales del Área 2 (aplican a HU-14 a HU-25)

Acordadas el 2026-11-18 tras revisar la implementación de la HU-26 (Área 3) y el PRD. Cada change de OpenSpec del área las cita en su `design.md`.

| Id | Decisión | Motivo (PRD / equipo) |
|---|---|---|
| D-A2-01 | Casos de uso con **MediatR**: comandos (`IComando`) y consultas (`IConsulta`) como `IRequest<Result<T>>`, con behaviors `RegistroTecnico` → `AlcanceDelPrograma` → `Validacion` (FluentValidation) → `Transaccion`. | Mismo estilo que la HU-26; AOP y CQRS que pide el curso. |
| D-A2-02 | Errores esperados del negocio como **`Result` / `Error`** (código estable, p. ej. `Comite.MiembroNoActivo`); excepciones solo para fallos inesperados. Los nombres `…Exception` que aparecen en 06–10 se implementan como `Error` con ese significado. | Coherencia con la HU-26; el error forma parte de la firma. |
| D-A2-03 | **Bitácora propia del servicio**, de solo inserción, escrita por la unidad de trabajo **en la misma transacción** que el cambio: si falla, el cambio no se confirma. El **Área 6 la consolida después** (vía outbox) para reportes y auditoría. | RN-03, RF-35 y RNF de trazabilidad permanente; acuerdo del equipo. |
| D-A2-04 | Estructura `src/Evaluacion/` con solución propia `Ascenso.Evaluacion.sln` y proyectos `Ascenso.Evaluacion.*` (ver 17). | Cada microservicio compila y se despliega solo. |
| D-A2-05 | **PostgreSQL** (Npgsql) con **migraciones** de EF Core y concurrencia optimista (`xmin`) en cada raíz. Nunca SQLite ni `EnsureCreated`. | Stack obligatorio; RNF de consistencia bajo concurrencia. |
| D-A2-06 | **JWT de Keycloak** validado en cada endpoint: política por rol + 2FA (`amr` con `otp`) y alcance por programa en `AlcanceDelProgramaBehavior`. El esquema de autenticación de prueba existe solo en `Integration.Tests`. | Restricción del cliente (segundo factor para coordinadores y comité); seguridad en la API. |
| D-A2-07 | Confidencialidad: las consultas devuelven DTOs filtrados por `PoliticaDeVisibilidad`. | RNF de confidencialidad; RF-08 y RF-37. |
| D-A2-08 | Integración con otras áreas por **puertos y adaptadores (ACL)**; los adaptadores simulados se registran solo en `Development` y pruebas. | Evitar validaciones falsas en producción. |
| D-A2-09 | **Notificaciones y eventos de integración por outbox** + despachador Hangfire hacia el Área 6; una falla de envío no revierte la decisión. | RNF de procesamiento en segundo plano; RF-29 y RF-31. |
| D-A2-10 | **TDD**: pruebas de dominio por CA, de aplicación con NSubstitute, de integración con PostgreSQL en Testcontainers y de arquitectura con NetArchTest. | Requisito del curso. |

Pendiente con el equipo: el transporte entre microservicios (HTTP o bus) y los nombres de claims de Keycloak (Área 7). El outbox y `ClaimsDeAscenso` aíslan ambas decisiones.
