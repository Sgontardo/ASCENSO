# 19 · Decisiones y supuestos

## Supuestos heredados del Avance y del profesor

| Id | Supuesto | Fuente |
|---|---|---|
| S-A3-01 | **Lectura de la tabla de reglas.** En el PDF del Avance, la tabla de reglas del Área 3 sale desalineada (los Ids y los textos están desplazados). Se lee en orden: RN-01 no doble beneficio de cobertura completa · RN-03 bitácora · RN-04 presupuesto aprobado · RN-05 comprometido · RN-11 OTP (Área 4) · RN-12 2FA · RN-13 Firebase · RN-17 compromiso · RD-09 presupuesto = suma de aportes · RD-10 aportes y costos inmutables · RD-11 la beca se crea al aceptar · RD-12 reserva atómica. Coincide con las reglas citadas en cada HU. | Avance, Área 3 |
| S-A3-02 | La entidad `Becario` existe en el dominio. | Profesor, 12-nov |
| S-A3-03 | El compromiso no es firma electrónica ni lectura de PDF; basta un check tras verificar. | Profesor, 22-oct |
| S-A3-04 | El rol es un atributo del usuario; sin herencia de `Persona`. | Profesor, 22-oct |
| S-A3-05 | El actor `Sistema` es válido en HU y bitácora (reserva, expiración, vencimientos). | Profesor, 5-nov |
| S-A3-06 | La oferta tiene una fecha límite definida por el programa para aceptar o rechazar. | Profesor, 22-oct |
| S-A3-07 | Un commit (o squash) y una rama por HU. | Profesor, 14-nov |

## Decisiones del área

| Id | Decisión | Alternativa descartada | Impacto / estado |
|---|---|---|---|
| D-A3-01 | **Bitácora y outbox en la unidad de trabajo.** Cada evento registrado por un agregado se escribe en la bitácora del servicio (solo inserción) y en el outbox, en la misma transacción. El Área 6 consolida la bitácora. Se adopta D-A2-03 y D-A2-09 del Área 2. | Bitácora escrita en cada handler. | HU-26 publica por el mismo mecanismo de eventos en `corregir-cupo-y-vista-de-presupuesto`. |
| D-A3-02 | **Emitir una oferta es todo o nada**: reserva (programa existente) + oferta (nueva) en una transacción, con el programa bloqueado; la carta se guarda antes y se compensa si falla. Única excepción a "un agregado por transacción". | Saga reserva → oferta con compensación: deja ventanas en que hay reserva sin oferta, contra CA-34.7. | Decidido. |
| D-A3-03 | **La beca es del Área 5.** El Área 3 es dueña de `OfertaDeBeca`, `CompromisoDelBecario` y `Becario`. Al aceptar publica `OfertaAceptada` y el Área 5 crea la `Beca` Otorgada (y la activa en la misma transacción si el programa no exige compromiso, CA-35.1). Al aprobar el compromiso publica `CompromisoAprobado` y el Área 5 activa la beca. | Que el Área 3 cree la beca en su base: dos dueños del mismo agregado. | **Alto. Confirmar con el responsable de las Áreas 4 y 5** (su DDD ya dice "Otorgada → Activa la ejecuta el Área 3 y se consume como hecho"). |
| D-A3-04 | **Contrato `IPresupuestoProgramaPort`** con `ReservarMontoDeRenovacion`, `ConfirmarDesembolso`, `RevertirDesembolso` y `LiberarComprometido`, todos con `OperacionId` idempotente (firmas en [03](03-bounded-context-y-context-map.md)). | Eventos asíncronos para desembolsar: permitiría pagar sin reserva confirmada. | Cierra la decisión 10 del Área 4 y la 4 del Área 5. **Confirmar firmas.** |
| D-A3-05 | **Contrato `IConfiguracionDelPrograma`** como lenguaje publicado, con los nombres del VO `CondicionDePermanencia`, `ReglasDeRenovacion` y `PlazosDelPrograma` de [12](12-value-objects.md). | — | Cierra la decisión 3 del Área 5. **Confirmar nombres.** |
| D-A3-06 | **Nombres de eventos unificados entre las 7 áreas** (25-nov): el Área 2 define los nombres que publica o consume; si no los usa, manda el área que publica; el sobre es el del Área 2. El Área 3 usa `OfertaEmitida`, `OfertaRechazada`, `OfertaExpirada` y `OfertaAceptada`, y consume `CicloDePostulacionCerrado` y `DesembolsoPagado` ([14](14-eventos-de-dominio.md)). Reemplaza la decisión anterior, que pedía al Área 2 adoptar `OfertaDeBeca*`. | Mantener `OfertaDeBeca*` del Avance: el Área 2 ya tiene código con `OfertaEmitida`, y un evento publicado con un nombre y escuchado con otro se pierde sin error. | Decidido. |
| D-A3-07 | **Contrato `ICondicionesDelPrograma`** (cupo disponible, disponible y monto estimado) para la línea de corte del Área 2, y `IBecasVigentesPort` para el Área 1, servido desde el historial. | — | Cierra la decisión 11 del Área 2. |
| D-A3-08 | **Los rechazos de negocio también van a la bitácora.** `ReservaDePresupuestoRechazada` y `PostulacionRechazadaPorDobleBeneficio` se registran aunque la operación no se confirme: `TransaccionBehavior` revierte el cambio y luego escribe, en una transacción corta aparte, solo los eventos marcados `IEventoDeRechazo`. | Perderlos con el rollback (HU-33 FA-1 exige registrarlos). | Decidido. |
| D-A3-09 | **Programa Vigente con ciclo Abierto o becas vigentes no cambia su configuración** (HU-27 FA-6). Para la ruta mínima, cualquier cambio de configuración de un programa Vigente se rechaza (`Configuracion.ProgramaVigente`). La "nueva configuración que aplica desde el siguiente ciclo" queda como mejora (versionar `ConfiguracionDelPrograma` con `AplicaDesdeCicloId`). | Modelar ya las versiones: más complejidad sin HU que la ejerza en la ruta mínima. | Bajo. Revisar si el script de prueba del profesor lo exige. |
| D-A3-10 | **Microservicio `Ascenso.Programas`** con la estructura de [18](18-arquitectura-hexagonal-y-antipatrones.md), como el Área 2 (D-A2-04). | Seguir con `src/Becas.*` en la raíz de `src/`. | Hecho (`chore/programas-microservicio`, PR 1): `src/Programas/Ascenso.Programas.sln`. |
| D-A3-11 | **Moneda única** de la Fundación para todos los montos (`Dinero` sin código de moneda). | `Dinero` con moneda: el PRD no menciona otra. | Bajo. |
| D-A3-12 | **2FA** para Dirección, Coordinador y Administrador financiero en todas las operaciones del área; **OTP** solo donde lo pide el Avance: cambiar los datos bancarios de una universidad. Postulante y Becario sin 2FA. | OTP en todo: el PRD lo restringe a desembolsar, revocar y datos de pago. | Decidido. |
| D-A3-13 | **NetArchTest** para las pruebas de arquitectura, como la HU-26 y el Área 2. | ArchUnitNET: mismo objetivo, otro paquete; mezclar los dos complica la solución. | Bajo. Cambiar si el equipo prefiere ArchUnitNET. |
| D-A3-14 | **Fecha límite de respuesta al final del día** (23:59:59, hora de Caracas) del día de emisión + días configurados, comparada en UTC con la hora del servidor. | Fecha y hora exactas de emisión + N×24 h: CA-35.4 usa "23:59". | Decidido. |

## Deuda técnica de la HU-26

La HU-29 corrigió lo que pertenece a su propio alcance (filas 2, 3, 4 y 8). Las piezas de infraestructura que cambian todas las HU del área (filas 1, 5 y 6) pasan a un **cambio técnico propio**, `chore/programas-microservicio` (design de la HU-29, decisión 9; change `2026-11-28-chore-programas-microservicio`), para que el commit de cada HU se pueda revisar contra su spec.

| # | Qué hay hoy | Qué debe haber | Se corrige en |
|---|---|---|---|
| 1 | `UseSqlite` y `EnsureCreated` en `DependencyInjection.cs` y `Program.cs`; la tarea 3.1.4 dice "migración" pero no hay migraciones. | PostgreSQL (Npgsql) con migraciones de EF Core. Se mantiene `VersionDeRevision` como token de concurrencia en lugar de `xmin` (design del cambio técnico, decisión 2). | Hecho (`chore/programas-microservicio`, PR 1) |
| 2 | `AutorizacionBehavior` exige Dirección para todos los `ICommand`. | Atributo por comando + `AlcanceDelProgramaBehavior`. | Hecho (HU-27 y HU-29: `[RequiereTipoDeUsuario]` con Administrador financiero) |
| 3 | `Aporte` sin periodo académico, fecha del aporte ni referencia del acuerdo; `AgregarAporte` sin evento; el error de monto inválido reutiliza `SinAportes`. | `RegistrarAporte` completo con `AporteRegistrado` y `Aporte.MontoInvalido`. | Hecho (HU-29) |
| 4 | La bitácora se escribe en los handlers; los manejadores de `EventosBitacoraHandlers.cs` nunca se publican. | D-A3-01: la unidad de trabajo escribe bitácora y outbox. | Bitácora hecha (HU-27 a HU-29: eventos publicados y manejadores en la misma transacción). Outbox: hecho (`chore/programas-microservicio`, PR 2). La HU-26 sigue escribiendo su bitácora en los handlers, con más detalle, y entrega sus eventos al outbox con `IBandejaDeSalida`. |
| 5 | Notificación al Coordinador sin outbox. | Outbox + despachador Hangfire (D-A2-09). | Hecho (`chore/programas-microservicio`, PR 2): el aviso al Coordinador sigue siendo directo; sale además como evento `ProgramaDeBecaRegistrado` para el Área 6. |
| 6 | `src/Becas.*` en la raíz; Ids como `Guid`. | `src/Programas/Ascenso.Programas.*` (D-A3-10); Ids tipados. | Carpetas: hecho (`chore/programas-microservicio`, PR 1). Ids tipados: pendiente, sin HU asignada. |
| 7 | El aumento de cupo de un programa Vigente carecía de entrada y de evento. | `Modificar` aplica el aumento y emite `ProgramaDeBecaModificado` con el cupo anterior y el nuevo. | Implementado en `corregir-cupo-y-vista-de-presupuesto`. |
| 8 | El change de la HU-26 está en `openspec/changes/area-3-programas-fondos/…`, sin `.openspec.yaml` y con `specs/bitacora-auditoria.spec.md`. | Formato del equipo: `openspec/changes/archive/2026-11-xx-hu26-…/` con `specs/programas-y-fondos/spec.md`. | Hecho (PR #11) |

## Preguntas abiertas

| # | Pregunta | Para quién |
|---|---|---|
| P-1 | ¿Las Áreas 3, 4 y 5 se despliegan como servicios separados? (Las Áreas 4 y 5 asumen el mismo servicio en su decisión 5; aquí se asume que el Área 3 es un servicio aparte.) | Equipo |
| P-2 | ¿Transporte entre microservicios (HTTP o bus) para el outbox? El outbox aísla la decisión, como en el Área 2. | Equipo |
| P-3 | ¿Tamaño máximo del compromiso firmado (RD-01)? Se usa el mismo que los documentos de postulación del Área 1. | Área 1 |
| P-4 | ¿Una beca Concluida libera su cupo? Se asume que sí, igual que la revocada (el becario deja de ocupar el programa). | Profesor / Áreas 4 y 5 |
