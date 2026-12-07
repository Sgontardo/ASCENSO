# 01 · Alcance y subdominios

## Qué cubre

| HU | Título | RF | Prioridad | Dónde se resuelve |
|---|---|---|---|---|
| HU-34 a HU-36 | Emitir, responder y expirar ofertas | RF-15 | Debe tener | Oferta, carta, reserva y creación de la beca al aceptar |
| HU-37 y HU-38 | Cargar y revisar el compromiso | RF-16, RF-17 | Debe tener | Compromiso, versiones y activación cuando se aprueba |
| HU-39 | Consultar historial de becas | RF-18 | Debe tener | Proyección de antecedentes y beneficios |
| HU-51 | Entregar el reporte académico | RF-24 | Debe tener | `SeguimientoAcademico.RecibirReporteDelBecario` |
| HU-52 | Recibir el reporte desde la universidad aliada | RF-24 | Debe tener | `RecibirReporteCertificado` (vía ACL) |
| HU-53 | Alertar el reporte no entregado | RF-24 | Debe tener | Proceso diario |
| HU-54 | Evaluar las condiciones de permanencia | RF-25 | Debe tener | `SeguimientoAcademico.Evaluar` |
| HU-55 | Aplicar la consecuencia por incumplimiento | RF-25 | Debe tener | `Confirmar`/`Ajustar`/`DescartarConsecuencia`; si confirma suspensión o revocación, ejecuta `Beca.Suspender` / `Beca.Revocar` internamente |
| HU-56 | Solicitar la renovación | RF-26 | Debe tener | `Beca.SolicitarRenovacion` |
| HU-57 | Evaluar la solicitud de renovación | RF-26 | Debe tener | `Beca.AprobarRenovacion` / `RechazarRenovacion` |
| HU-58 | Concluir becas sin renovación o con duración cumplida | RF-26 | Debe tener | Proceso programado + `Beca.Concluir` |
| HU-59 | Solicitar una pausa | RF-27 | Debería tener | `Beca.SolicitarPausa` |
| HU-60 | Evaluar la solicitud de pausa | RF-27 | Debería tener | `Beca.AprobarPausa` / `RechazarPausa` / `AplicarPausa` (ejecuta `Beca.Suspender` con tipo pausa) |
| HU-61 | Consultar la línea de tiempo de la beca | RF-28 | Debe tener | Consulta (proyección de la bitácora) |

La aceptación coordina localmente el alta del becario y el otorgamiento. El compromiso obligatorio aprobado activa la beca. Si el compromiso es opcional, la activación es inmediata.

## Operaciones legales compartidas con el flujo de pagos

| HU | Operación de Gestión de la Beca | Efecto externo |
|---|---|---|
| HU-45 · RF-21 | Suspender la beca con motivo, acción esperada y revisión | Desembolsos detiene los pagos programados |
| HU-46 · RF-21 | Posponer la revisión de la suspensión | Desembolsos recibe el cambio de fecha. El responsable de detectar el vencimiento y escalarlo queda por cerrar |
| HU-47 · RF-21 y RF-27 | Reactivar la beca y registrar la verificación de matrícula cuando corresponde | Desembolsos reanuda los pagos detenidos según sus reglas |
| HU-48 · RF-22 | Revocar con OTP y justificación | Desembolsos cancela pendientes, Programas libera recursos y Evaluación considera el siguiente de la lista |

## Subdominios

| Subdominio | Tipo | Justificación |
|---|---|---|
| Otorgamiento, compromiso y activación | **Core** | Es el origen del estado legal de la beca. |
| Seguimiento académico, permanencia y consecuencias | **Core** | Es lo que diferencia a la Fundación: que cada beca produzca impacto académico real y que ningún caso se pierda (objetivo de negocio 4 y problema de seguimiento manual). |
| Ciclo de vida de la beca (suspensión, reactivación, revocación, renovación, pausa, conclusión) | **Core** | Es el estado legal de la beca; sus reglas son las más restrictivas del sistema. |
| Línea de tiempo (HU-61) | Soporte | Proyección de la bitácora. |
| Notificaciones, OTP, 2FA, Firebase, bitácora | **Genérico** | Se consumen por puertos. |
| Presupuesto y configuración del programa (Área 3) | Soporte, fuera de este documento | Condiciones de permanencia, ventana, duración, reserva de presupuesto. |
| Desembolsos (Área 4) | Soporte, fuera de este documento | Reacciona a los eventos de la beca y administra los pagos. |

## Fuera de alcance

- Integración automática en tiempo real con los sistemas académicos de las universidades: se modela una API simulada (Postman) con adaptador por universidad, y se mantiene la vía manual del becario como respaldo.
- Aplicación móvil nativa y portal de donantes.
- Reporte de impacto con resultados académicos (RF-33, Área 6).
- Recordatorios antes del vencimiento (RF-30, Área 6).

## Dependencias de otras áreas

- **Programas.** Configuración, convenios, costos, cupo y presupuesto. Gestión de la Beca llama a Programas para solicitar reservas y compensar fallos.
- **Evaluación y Postulaciones.** Selección, datos de postulación, lista de espera, resultados de ofertas y consulta de beneficios vigentes.
- **Desembolsos.** Lecturas de estado y detalle de beca, eventos de ciclo de vida y consulta de pagos programados.
- **Comunicaciones, Reportería e Identidad.** Envío de avisos, proyecciones y auditoría, roles y calendario académico.

El [mapa de contextos](03-bounded-context-y-context-map.md) identifica la dirección de cada integración.
