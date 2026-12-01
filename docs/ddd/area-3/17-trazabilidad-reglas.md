# 17 · Trazabilidad: reglas → dónde se protegen

Los identificadores de reglas del Área 3 se toman de la tabla del documento de Avance (ver la nota de lectura en [19](19-decisiones-y-supuestos.md), S-A3-01).

## Reglas del negocio

| Regla | Enunciado | Dónde vive |
|---|---|---|
| RN-01 | Nunca dos becas de cobertura completa vigentes a la vez | `ServicioDeNoDobleBeneficio` (regla B) al emitir (HU-34 paso 2) y al aceptar (HU-35 paso 5); `Cobertura.EsCompleta`; `OfertaDeBeca.Aceptar` rechaza con `Oferta.DobleBeneficio` |
| RF-01 | Acumulación solo si el programa la permite | `ServicioDeNoDobleBeneficio` (regla A) + `ProgramaDeBeca.PermiteAcumulacion` |
| RN-02 | Quien tiene conflicto no decide | `AlcanceDelProgramaBehavior` + `IConflictoDeInteresPort` antes de revisar el compromiso (HU-38) |
| RN-03 | Toda decisión queda en bitácora con actor, fecha y hora y justificación; no se edita | Cada método registra su evento; la unidad de trabajo escribe la bitácora del servicio (solo inserción) en la misma transacción; los rechazos de negocio se registran aparte (D-A3-08). `Justificacion` / `Observaciones` / `MotivoDeRechazo` obligatorios donde el Avance lo pide |
| RN-04 | Ningún otorgamiento ni desembolso supera el presupuesto aprobado del programa | `ProgramaDeBeca.Reservar` (INV-PRG-04, INV-PRG-05) e `ImputarDesembolso` (INV-PRG-15) |
| RN-05 | Ofertas, becas no desembolsadas y renovaciones pendientes cuentan como comprometido | `ProgramaDeBeca.Comprometido` (reservas Vigentes − lo desembolsado); la renovación reserva al **solicitarse** (CA-32.3) |
| RN-11 | OTP para desembolsar, revocar y modificar datos de pago | Área 4. Aquí: `UniversidadAliada.CambiarDatosBancarios` exige `ComprobanteOtp` (nota de HU-30) |
| RN-12 | Verificación en dos pasos para roles con acceso financiero o de decisión | `AutorizacionBehavior` (claim `amr` con `otp`) para Dirección, Coordinador y Administrador financiero |
| RN-13 | Los documentos se guardan en Firebase | `IAlmacenDeDocumentos` (carta, convenio, compromiso) |
| RN-17 | Si el programa exige compromiso, no hay desembolsos sin compromiso Aprobado | `CompromisoDelBecario.HabilitaDesembolsos` y `HabilitaDesembolsosQuery`. La consulta verifica la obligación en la oferta aceptada. `ApiCompromisoDelBecarioTests` cubre la beca exenta, la beca desconocida y la ausencia de compromiso obligatorio. |
| RN-26 | Un solo estado a la vez, sin saltar etapas | Máquinas de estado de `ProgramaDeBeca`, `OfertaDeBeca`, `CompromisoDelBecario`, `Convenio`; la postulación y la beca las gobiernan las Áreas 1 y 5 |
| RD-01 | Formato y tamaño de archivos | `ValidacionBehavior` del comando `CargarCompromisoFirmado` (PDF, máximo definido por el Área 1) |
| RD-09 | El presupuesto total es la suma de sus aportes; no se escribe a mano | `ProgramaDeBeca.PresupuestoTotal` sin setter; DTO de entrada sin `presupuestoTotal` |
| RD-10 | Aportes y costos de matrícula no se editan ni se borran; se corrigen con un registro nuevo | `Aporte` y `AjusteDeAporte` inmutables; `CostoDeMatriculaDeReferencia` + `CorregirCosto` solo si no se usó; triggers de solo inserción en `aporte` y `ajuste_de_aporte` |
| RD-11 | La beca se crea al aceptar la oferta; la postulación queda Otorgada aunque la oferta se rechace o expire | `OfertaDeBeca.Aceptar` → `OfertaAceptada` → Área 5; rechazar y expirar no publican nada hacia la postulación |
| RD-12 | Validar y reservar presupuesto y cupo es una sola operación atómica sobre los datos transaccionales | `ProgramaDeBeca.Reservar` con el programa `FOR UPDATE`; HU-32 lee del modelo de lectura, nunca decide |
| RD-15 | Una beca Otorgada puede revocarse (compromiso no entregado) | Área 5; aquí solo `CompromisoNoEntregadoATiempo` avisa al Coordinador |

## Invariantes → criterio de aceptación que las prueba

*Una prueba de dominio por cada fila, con el código del CA en el nombre (`CA_33_4_Concurrencia_SoloUnaReserva`).*

| Invariante | CA |
|---|---|
| INV-PRG-01 presupuesto derivado | CA-26.1, CA-26.4, CA-29.2 |
| INV-PRG-02 al menos un aporte > 0 | CA-26.2 |
| INV-PRG-03 aportes inmutables | CA-29.4 |
| INV-PRG-04 disponible ≥ 0 | CA-29.5, CA-33.2, CA-33.6, CA-34.6 |
| INV-PRG-05 cupo ≥ 0 | CA-32.2, CA-33.3 |
| INV-PRG-06 / 11 máquina de estados del programa | CA-28.1, CA-28.2, CA-28.3, CA-28.4 |
| INV-PRG-08 / 09 / 10 configuración completa | CA-27.1, CA-27.4, CA-27.5 |
| INV-PRG-16 configuración solo En configuración | HU-27 FA-6 (Pendiente de aprobación y Vigente) |
| INV-PRG-17 versión revisada | HU-28 versión desactualizada y decisiones simultáneas |
| INV-PRG-18 historial de revisiones | HU-28 historial de dos devoluciones y una aprobación |
| INV-PRG-13 liberar una sola vez | CA-33.5, CA-35.3, CA-36.1, CA-36.4 |
| Reserva atómica bajo concurrencia | CA-33.1, CA-33.4 (`ObtenerParaReservarAsync` con `FOR UPDATE`; pruebas de integración con PostgreSQL: 2 y 10 reservas simultáneas) |
| Emisión de ofertas (INV-OFE-01, 02, 09) | CA-34.1 a CA-34.7 (`EmitirOfertaCommand`, `OfertaDeBeca.Emitir`, índice único parcial `ix_ofertas_de_beca_postulacion_vigente`, carta PDF, compensación del archivo) |
| Respuesta a la oferta (INV-OFE-03, 05, 06, 07; INV-BCR-01; INV-COM-05) | CA-35.1 a CA-35.6 (`AceptarOfertaCommand`, `RechazarOfertaCommand`, `Becario.Habilitar`, `CompromisoDelBecario.Requerir`). `ApiRespuestaDeOfertaTests` verifica el vínculo de la reserva a la beca, el desglose actualizado y el rechazo cuando la reserva se liberó. |
| Expiración de ofertas (INV-OFE-04, 08; INV-PRG-13) | CA-36.1 a CA-36.5 (`OfertaDeBeca.Expirar`, `ExpiracionDeOfertas` cada 5 minutos, una transacción por oferta, liberación idempotente) |
| Entrega del compromiso (INV-COM-01, 04, 05, 07; RD-01; RN-17) | CA-37.1 a CA-37.5 (`CompromisoDelBecario.Cargar`, versiones, `ArchivoFirmado`, `HabilitaDesembolsosQuery`, alerta diaria) |
| Revisión del compromiso (INV-COM-02, 03, 05, 06; RN-02; RN-17) | CA-38.1 a CA-38.5 (`CompromisoDelBecario.Aprobar` y `Rechazar`, `IConsultaEstadoBeca`, `IConflictosDeInteres`, `CompromisoAprobado` → Área 5) |
| Historial de becas (RF-18, RN-01, RN-12) | CA-39.1 a CA-39.5 (`HistorialDeBecasQuery`, `PoliticaDeVisibilidadDelHistorial`, proyecciones de eventos propios y de las Áreas 1, 4 y 5; becas vigentes del historial en el no doble beneficio) |
| Modelo de lectura del presupuesto | CA-32.1 a CA-32.5 (`ComprometidoPor`, `ProyectorDelPresupuesto`, `vista_presupuesto_de_programas`, `PresupuestoDelProgramaActualizado`) |
| RI-33.1 a RI-33.3 | HU-33 (design decisiones 2 y 3; `Reserva.OrigenYaReservado`, idempotencia por `OperacionId`) |
| Cálculo de comprometido y disponible | CA-32.1, CA-32.3 |
| INV-DON-02 identificación única | CA-29.1 |
| INV-UNI-02 / 03 convenio válido | CA-30.1, CA-30.3 (`UniversidadAliadaTests`, `ApiUniversidadesAliadasTests`) |
| INV-UNI-01 RIF único | CA-30.2 (consulta previa y `ix_universidades_aliadas_identificacion_normalizada`) |
| `VencerSiCorresponde` | CA-30.4 (`VencimientoDeConvenios`, lector por fecha) |
| Documento en Firebase | CA-30.5 (`IAlmacenDeDocumentos`, compensación al revertir) |
| INV-UNI-08 datos bancarios con OTP | Nota de la HU-30, RN-11 (`IServicioOtp`, huella de la operación) |
| INV-UNI-05 / 06 costos por periodo | CA-31.1 y CA-31.4 (`RegistrarCostos`, `CorregirCosto`, índice único `costos_de_matricula (universidad, carrera, periodo)`). `IUsoDeCostosDeMatricula` comprueba el uso con ofertas y constancias persistidas. `ObtenerParaCostoAsync` serializa la emisión con matrícula y la corrección. `ApiOfertasTests` verifica cobertura total, parcial y fija, emisión rechazada y concurrencia. |
| RI-31.1 a RI-31.3 | HU-31 (design decisión 1; `Carrera.NoEncontrada`, `Costo.SinCambios`) |
| Costo copiado en la oferta | CA-31.2, CA-31.3 |
| `CalculadoraDeMontoDeOferta` sin costo | CA-31.5 |
| INV-OFE-01 todo o nada | CA-34.1, CA-34.7 |
| Postulación no seleccionada | CA-34.3, CA-34.4 |
| INV-OFE-07 doble beneficio | CA-34.5, CA-35.6 |
| INV-OFE-03 plazo | CA-35.4 |
| INV-OFE-04 / 08 expiración | CA-36.1, CA-36.3, CA-36.5 |
| Aceptar con / sin compromiso | CA-35.1, CA-35.2 |
| RD-11 postulación intacta | CA-35.5 |
| INV-COM-01 / 04 carga y versiones | CA-37.1, CA-37.2 |
| INV-COM-05 bloqueo de desembolsos | CA-37.3, CA-38.2 |
| `AlertarVencimiento` | CA-37.4 |
| Sin compromiso no hay carga | CA-37.5 |
| INV-COM-02 / 03 revisión | CA-38.1, CA-38.3, CA-38.4, CA-38.5 |
| Autorización por tipo de usuario y alcance | CA-26.5, CA-26.6, CA-27.6, CA-28.5, CA-29.6, CA-32.5, CA-39.4, CA-39.5 |
| Modelo de lectura en vivo | CA-32.4 (prueba de integración con SignalR) |
| Historial | CA-39.1, CA-39.2, CA-39.3 |
| Notificaciones | CA-26.5, CA-28.1, CA-36.2 (prueba de aplicación: mensaje en el outbox) |
