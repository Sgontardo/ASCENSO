# Matriz de certificación de las 80 historias

Usar la entrada y el rol de la [guía de sembrado](CERTIFICACION.md). Para cada fila, ejecutar el caso positivo, el control negativo y el caso excepcional sobre entradas separadas. Los enlaces abren la historia oficial con las precondiciones, los pasos y los resultados de cada CA, incluidos los criterios adicionales. Los valores precargados sirven como punto de partida.

Registrar por caso el lote, el rol, la fecha UTC, el resultado observado, el identificador de la operación y la evidencia. Si falta una precondición, registrar el caso como **Bloqueado** con el motivo. Evitar guardar OTP, credenciales o documentos personales en la evidencia.

| HU y RF | Positivo | Negativo | Excepcional |
|---|---|---|---|
| [HU-01](../../docs/historias-de-usuario-completas-ascenso.md#hu-01-registrar-el-perfil-de-postulante) · RF-01 | CA-01.1 Registro válido | CA-01.2 Campo mínimo faltante | CA-01.6 Copia al enviar |
| [HU-02](../../docs/historias-de-usuario-completas-ascenso.md#hu-02-verificar-el-no-doble-beneficio-al-iniciar-una-postulación) · RF-01 | CA-02.1 Sin becas vigentes | CA-02.2 Mismo periodo sin acumulación | CA-02.6 Suspendida sí cuenta |
| [HU-03](../../docs/historias-de-usuario-completas-ascenso.md#hu-03-publicar-la-convocatoria-de-un-ciclo-de-postulación) · RF-02 | CA-03.1 Publicación válida | CA-03.8 Programa no vigente | CA-03.2 Apertura y cierre automáticos |
| [HU-04](../../docs/historias-de-usuario-completas-ascenso.md#hu-04-consultar-las-convocatorias-abiertas) · RF-02 | CA-04.1 Solo abiertas | CA-04.4 Sin convocatorias | CA-04.3 Indicador de elegibilidad |
| [HU-05](../../docs/historias-de-usuario-completas-ascenso.md#hu-05-crear-y-enviar-una-postulación-dentro-de-la-ventana) · RF-02, RF-03 | CA-05.1 Envío válido | CA-05.2 Falta un obligatorio | CA-05.6 Hora del servidor |
| [HU-06](../../docs/historias-de-usuario-completas-ascenso.md#hu-06-cargar-los-documentos-de-soporte) · RF-03 | CA-06.1 Carga válida | CA-06.2 Formato no permitido | CA-06.5 Versión anterior conservada |
| [HU-07](../../docs/historias-de-usuario-completas-ascenso.md#hu-07-pasar-las-postulaciones-a-en-verificación-al-cerrar-el-ciclo) · RF-03, RF-04 | CA-07.1 Transición al cierre | CA-07.3 No enviadas | CA-07.4 Sin duplicados |
| [HU-08](../../docs/historias-de-usuario-completas-ascenso.md#hu-08-verificar-los-documentos-de-una-postulación) · RF-03 | CA-08.1 Aprobar | CA-08.3 Motivo obligatorio | CA-08.4 Fuera de plazo |
| [HU-09](../../docs/historias-de-usuario-completas-ascenso.md#hu-09-reemplazar-un-documento-rechazado) · RF-03 | CA-09.2 Reemplazo en plazo | CA-09.3 Reemplazo fuera de plazo | CA-09.4 Historial |
| [HU-10](../../docs/historias-de-usuario-completas-ascenso.md#hu-10-verificar-automáticamente-la-completitud-documental) · RF-04, RF-03 | CA-10.1 Completa pasa a evaluación | CA-10.2 Rechazado sin reemplazo | CA-10.3 Opcional rechazado no bloquea |
| [HU-11](../../docs/historias-de-usuario-completas-ascenso.md#hu-11-anular-el-resultado-no-elegible-en-un-caso-límite) · RF-04 | CA-11.2 Reabrir subsanación | CA-11.3 Justificación obligatoria | CA-11.4 Después del ranking |
| [HU-12](../../docs/historias-de-usuario-completas-ascenso.md#hu-12-consultar-el-estado-de-mi-postulación) · RF-01, RF-03, RF-04 | CA-12.1 Estado y fechas | CA-12.5 Solo lo propio | CA-12.4 Evaluaciones ocultas |
| [HU-13](../../docs/historias-de-usuario-completas-ascenso.md#hu-13-retirar-voluntariamente-una-postulación) · RF-05 | CA-13.1 Retiro permitido | CA-13.2 Retiro bloqueado | CA-13.4 Concurrencia |
| [HU-14](../../docs/historias-de-usuario-completas-ascenso.md#hu-14-conformar-el-comité-evaluador-del-programa) · RF-06 | CA-14.1 Conformación | CA-14.3 Una jefatura | CA-14.2 Advertencia de mínimo |
| [HU-15](../../docs/historias-de-usuario-completas-ascenso.md#hu-15-configurar-la-rúbrica-de-evaluación-del-ciclo) · RF-07 | CA-15.1 Rúbrica válida | CA-15.2 Suma distinta de 100 | CA-15.5 Inmutable congelada |
| [HU-16](../../docs/historias-de-usuario-completas-ascenso.md#hu-16-asignar-postulaciones-a-evaluadores) · RF-06 | CA-16.1 Asignación válida | CA-16.2 Mínimo de dos | CA-16.3 Excepción justificada |
| [HU-17](../../docs/historias-de-usuario-completas-ascenso.md#hu-17-declarar-conflicto-de-interés-antes-de-evaluar) · RF-06, RF-39 | CA-17.2 Sin conflicto | CA-17.3 Con conflicto | CA-17.4 Conflicto tras enviar |
| [HU-18](../../docs/historias-de-usuario-completas-ascenso.md#hu-18-registrar-la-evaluación-de-una-postulación) · RF-08 | CA-18.1 Envío válido | CA-18.2 Criterio faltante | CA-18.6 Concurrencia |
| [HU-19](../../docs/historias-de-usuario-completas-ascenso.md#hu-19-cerrar-el-periodo-de-revisión-del-ciclo) · RF-08 | CA-19.1 Cierre válido | CA-19.2 Pendientes bloquean | CA-19.5 Sin nuevos envíos |
| [HU-20](../../docs/historias-de-usuario-completas-ascenso.md#hu-20-consolidar-las-puntuaciones-y-emitir-el-ranking) · RF-09 | CA-20.1 Consolidado | CA-20.5 Bloqueo por discrepancia | CA-20.4 Corte por presupuesto |
| [HU-21](../../docs/historias-de-usuario-completas-ascenso.md#hu-21-detectar-discrepancia-entre-evaluadores) · RF-09 | CA-21.1 Supera el umbral | CA-21.2 Igual al umbral | CA-21.3 Tres evaluaciones |
| [HU-22](../../docs/historias-de-usuario-completas-ascenso.md#hu-22-resolver-una-discrepancia) · RF-09 | CA-22.2 Decisión justificada | CA-22.3 Sin justificación | CA-22.1 Evaluación adicional |
| [HU-23](../../docs/historias-de-usuario-completas-ascenso.md#hu-23-resolver-empates-y-casos-límite-en-la-línea-de-corte) · RF-10 | CA-23.1 Empate resuelto | CA-23.3 Justificación obligatoria | CA-23.4 Presupuesto insuficiente |
| [HU-24](../../docs/historias-de-usuario-completas-ascenso.md#hu-24-conformar-y-usar-la-lista-de-espera) · RF-10, RF-16 | CA-24.1 Conformación | CA-24.5 Sin autoasignación | CA-24.4 Salta la que no cabe |
| [HU-25](../../docs/historias-de-usuario-completas-ascenso.md#hu-25-cerrar-la-lista-de-espera-y-pasar-a-rechazada) · RF-10 | CA-25.1 Cierre | CA-25.4 Sin llamados posteriores | CA-25.3 Otorgadas intactas |
| [HU-26](../../docs/historias-de-usuario-completas-ascenso.md#hu-26-registrar-un-programa-de-becas) · RF-11 | CA-26.1 Registro válido | CA-26.3 Nombre único | CA-26.2 Sin aportes |
| [HU-27](../../docs/historias-de-usuario-completas-ascenso.md#hu-27-configurar-elegibilidad-permanencia-y-renovación-del-programa) · RF-11, RF-14, RF-25, RF-26, RF-27 | CA-27.1 Configuración completa | CA-27.2 Solo convenios vigentes | CA-27.5 Sin compromiso |
| [HU-28](../../docs/historias-de-usuario-completas-ascenso.md#hu-28-aprobar-la-configuración-del-programa) · RF-11 | CA-28.1 Aprobación | CA-28.3 Observación obligatoria | CA-28.2 Devolución |
| [HU-29](../../docs/historias-de-usuario-completas-ascenso.md#hu-29-registrar-donantes-y-sus-aportes) · RF-13 | CA-29.2 Aporte suma al presupuesto | CA-29.4 Inmutable | CA-29.5 Ajuste que no deja saldo negativo |
| [HU-30](../../docs/historias-de-usuario-completas-ascenso.md#hu-30-registrar-una-universidad-aliada-y-su-convenio) · RF-14 | CA-30.1 Registro válido | CA-30.2 Identificación única | CA-30.4 Vencimiento |
| [HU-31](../../docs/historias-de-usuario-completas-ascenso.md#hu-31-actualizar-el-costo-de-matrícula-de-referencia-por-periodo) · RF-14 | CA-31.1 Nuevo periodo | CA-31.4 Sin edición de valores usados | CA-31.5 Falta de costo |
| [HU-32](../../docs/historias-de-usuario-completas-ascenso.md#hu-32-consultar-el-presupuesto-y-el-cupo-disponibles-del-programa) · RF-12 | CA-32.1 Cálculo | CA-32.5 Alcance | CA-32.3 Renovaciones cuentan |
| [HU-33](../../docs/historias-de-usuario-completas-ascenso.md#hu-33-validar-y-reservar-presupuesto-y-cupo-antes-de-comprometer) · RF-12, RF-11 | CA-33.1 Reserva válida | CA-33.2 Monto excesivo | CA-33.4 Concurrencia |
| [HU-34](../../docs/historias-de-usuario-completas-ascenso.md#hu-34-emitir-la-oferta-y-la-carta-de-otorgamiento) · RF-15 | CA-34.1 Emisión válida | CA-34.3 Sin saltar etapas | CA-34.7 Todo o nada |
| [HU-35](../../docs/historias-de-usuario-completas-ascenso.md#hu-35-responder-la-oferta-de-beca) · RF-16 | CA-35.1 Aceptar sin compromiso | CA-35.4 Fuera de plazo | CA-35.6 Doble beneficio |
| [HU-36](../../docs/historias-de-usuario-completas-ascenso.md#hu-36-expirar-la-oferta-no-respondida) · RF-15, RF-16 | CA-36.1 Expiración | CA-36.3 Respuesta a tiempo | CA-36.4 Sin duplicados |
| [HU-37](../../docs/historias-de-usuario-completas-ascenso.md#hu-37-cargar-el-compromiso-firmado) · RF-17 | CA-37.1 Carga válida | CA-37.3 Bloqueo de desembolsos | CA-37.2 Recarga tras rechazo |
| [HU-38](../../docs/historias-de-usuario-completas-ascenso.md#hu-38-revisar-el-compromiso-firmado) · RF-17 | CA-38.1 Aprobación activa la beca | CA-38.4 Motivo obligatorio | CA-38.3 Rechazo con motivo |
| [HU-39](../../docs/historias-de-usuario-completas-ascenso.md#hu-39-consultar-el-historial-de-becas) · RF-18 | CA-39.1 Por persona | CA-39.5 Acceso denegado | CA-39.3 Beca vigente señalada |
| [HU-40](../../docs/historias-de-usuario-completas-ascenso.md#hu-40-registrar-los-datos-de-pago-del-becario) · RF-19, RF-20 | CA-40.1 Registro válido | CA-40.2 Formato inválido | CA-40.3 Un solo registro |
| [HU-41](../../docs/historias-de-usuario-completas-ascenso.md#hu-41-modificar-los-datos-de-pago-con-código-de-un-solo-uso) · Restricción del cliente (OTP) | CA-41.1 Cambio válido | CA-41.2 Sin código no hay cambio | CA-41.4 Un código, una operación |
| [HU-42](../../docs/historias-de-usuario-completas-ascenso.md#hu-42-programar-el-calendario-de-desembolsos) · RF-19 | CA-42.1 Mensual | CA-42.3 Tope | CA-42.4 Compromiso pendiente |
| [HU-43](../../docs/historias-de-usuario-completas-ascenso.md#hu-43-confirmar-un-desembolso-pagado-con-código-de-un-solo-uso) · RF-20 | CA-43.1 Confirmación exitosa | CA-43.2 Monto excedido | CA-43.3 Revocación concurrente |
| [HU-44](../../docs/historias-de-usuario-completas-ascenso.md#hu-44-registrar-un-desembolso-fallido-o-devuelto-y-reprogramarlo) · RF-20 | CA-44.3 Reprogramación | CA-44.5 Beca revocada | CA-44.1 Devolución |
| [HU-45](../../docs/historias-de-usuario-completas-ascenso.md#hu-45-suspender-una-beca) · RF-21 | CA-45.1 Suspensión válida | CA-45.4 Sin fecha ni marca | CA-45.6 Concurrencia |
| [HU-46](../../docs/historias-de-usuario-completas-ascenso.md#hu-46-alertar-la-fecha-de-revisión-de-una-suspensión) · RF-21 | CA-46.1 Aviso el día exacto | CA-46.2 Indefinida | CA-46.4 Repetición y escalamiento |
| [HU-47](../../docs/historias-de-usuario-completas-ascenso.md#hu-47-reactivar-una-beca-suspendida) · RF-21, RF-27 | CA-47.1 Reactivación | CA-47.3 Solo desde Suspendida | CA-47.4 Periodo cerrado |
| [HU-48](../../docs/historias-de-usuario-completas-ascenso.md#hu-48-revocar-una-beca-con-código-de-un-solo-uso) · RF-22 | CA-48.1 Revocación | CA-48.3 Sin código no hay revocación | CA-48.5 Concurrencia |
| [HU-49](../../docs/historias-de-usuario-completas-ascenso.md#hu-49-consultar-mi-calendario-y-el-estado-de-mis-desembolsos) · RF-19, RF-20 | CA-49.1 Calendario | CA-49.4 Solo lo propio | CA-49.2 Devuelto con acción |
| [HU-50](../../docs/historias-de-usuario-completas-ascenso.md#hu-50-generar-el-reporte-de-estado-financiero-por-programa) · RF-23 | CA-50.1 Cálculo | Vacío: el filtro sin cuotas excluye desembolsos de otros programas. | CA-50.5 Segundo plano |
| [HU-51](../../docs/historias-de-usuario-completas-ascenso.md#hu-51-entregar-el-reporte-académico-del-periodo) · RF-24 | CA-51.1 Entrega a tiempo | CA-51.3 Rango | CA-51.2 Entrega tardía |
| [HU-52](../../docs/historias-de-usuario-completas-ascenso.md#hu-52-recibir-el-reporte-académico-desde-la-universidad-aliada) · RF-24 | CA-52.1 Certificación | CA-52.4 API caída | CA-52.3 Prevalece la universidad |
| [HU-53](../../docs/historias-de-usuario-completas-ascenso.md#hu-53-alertar-el-reporte-académico-no-entregado) · RF-24 | CA-53.1 Alerta | CA-53.2 Con reporte no alerta | CA-53.4 Pausa |
| [HU-54](../../docs/historias-de-usuario-completas-ascenso.md#hu-54-evaluar-el-cumplimiento-de-las-condiciones-de-permanencia) · RF-25 | CA-54.1 Cumple | CA-54.5 Sin cambio automático grave | CA-54.3 Consecuencia más severa |
| [HU-55](../../docs/historias-de-usuario-completas-ascenso.md#hu-55-aplicar-la-consecuencia-por-incumplimiento) · RF-25 | CA-55.1 Confirmar suspensión | CA-55.5 Justificación obligatoria | CA-55.2 Confirmar revocación |
| [HU-56](../../docs/historias-de-usuario-completas-ascenso.md#hu-56-solicitar-la-renovación-de-la-beca) · RF-26 | CA-56.1 Solicitud válida | CA-56.2 Fuera de ventana | CA-56.5 Sin presupuesto |
| [HU-57](../../docs/historias-de-usuario-completas-ascenso.md#hu-57-evaluar-la-solicitud-de-renovación) · RF-26 | CA-57.1 Aprobación | CA-57.3 Sin cumplimiento no se aprueba | CA-57.4 Presupuesto |
| [HU-58](../../docs/historias-de-usuario-completas-ascenso.md#hu-58-concluir-las-becas-sin-renovación-o-con-la-duración-cumplida) · RF-26 | CA-58.2 Duración cumplida | CA-58.4 Pendiente no interrumpe | CA-58.5 Suspendida |
| [HU-59](../../docs/historias-de-usuario-completas-ascenso.md#hu-59-solicitar-una-pausa-de-la-beca) · RF-27 | CA-59.1 Solicitud válida | CA-59.2 Excede el máximo | CA-59.3 Justificante obligatorio |
| [HU-60](../../docs/historias-de-usuario-completas-ascenso.md#hu-60-evaluar-la-solicitud-de-pausa) · RF-27 | CA-60.2 Aprobación con inicio futuro | Intentar rechazar sin motivo y comprobar que la solicitud sigue pendiente. | CA-60.5 Regreso |
| [HU-61](../../docs/historias-de-usuario-completas-ascenso.md#hu-61-consultar-la-línea-de-tiempo-de-la-beca) · RF-28 | CA-61.1 Orden cronológico | CA-61.4 Solo lo propio | CA-61.3 Detalle por rol |
| [HU-62](../../docs/historias-de-usuario-completas-ascenso.md#hu-62-notificar-automáticamente-los-hitos-del-proceso) · RF-29 | CA-62.1 Contenido | CA-62.3 Falla sin reversión | CA-62.5 Sin duplicados |
| [HU-63](../../docs/historias-de-usuario-completas-ascenso.md#hu-63-enviar-recordatorios-antes-de-un-vencimiento) · RF-30 | CA-63.1 Antelación configurada | CA-63.2 Tarea cumplida | CA-63.5 Reporte de la universidad |
| [HU-64](../../docs/historias-de-usuario-completas-ascenso.md#hu-64-notificar-al-comité-sus-asignaciones-y-plazos) · RF-31 | CA-64.1 Aviso de asignación | CA-64.3 Sin pendientes | CA-64.4 Urgencia |
| [HU-65](../../docs/historias-de-usuario-completas-ascenso.md#hu-65-hacer-una-consulta-a-la-fundación) · RF-32 | CA-65.1 Asociación | CA-65.5 Solo lo propio | CA-65.3 Reabrir |
| [HU-66](../../docs/historias-de-usuario-completas-ascenso.md#hu-66-responder-y-dar-seguimiento-a-las-consultas) · RF-32 | CA-66.1 Responder | CA-66.4 Alcance | CA-66.5 Sin respuesta |
| [HU-67](../../docs/historias-de-usuario-completas-ascenso.md#hu-67-dar-o-retirar-el-consentimiento-de-presentación-al-donante) · RF-33 | CA-67.2 Otorgar | CA-67.4 Datos nunca compartidos | CA-67.3 Retirar |
| [HU-68](../../docs/historias-de-usuario-completas-ascenso.md#hu-68-generar-y-compartir-el-reporte-de-impacto-para-un-donante) · RF-33 | CA-68.1 Agregado | CA-68.2 Sin datos sensibles | CA-68.4 Grupo pequeño |
| [HU-69](../../docs/historias-de-usuario-completas-ascenso.md#hu-69-consultar-el-reporte-consolidado-institucional) · RF-34 | CA-69.1 Totales | CA-69.5 Acceso | CA-69.3 Sin afectar operaciones |
| [HU-70](../../docs/historias-de-usuario-completas-ascenso.md#hu-70-registrar-la-bitácora-de-auditoría) · RF-35 | CA-70.1 Registro completo | CA-70.3 Inmutable | CA-70.4 Todo o nada |
| [HU-71](../../docs/historias-de-usuario-completas-ascenso.md#hu-71-consultar-la-bitácora-de-auditoría) · RF-35 | CA-71.1 Por beca | CA-71.5 Acceso | CA-71.4 Alcance |
| [HU-72](../../docs/historias-de-usuario-completas-ascenso.md#hu-72-exportar-información-para-auditorías-externas) · RF-36 | CA-72.1 Contenido | CA-72.4 Datos protegidos | CA-72.3 Sin datos |
| [HU-73](../../docs/historias-de-usuario-completas-ascenso.md#hu-73-crear-mi-cuenta-e-iniciar-sesión) · RF-01, RF-37 | CA-73.1 Creación | CA-73.2 Sin verificar | CA-73.4 Bloqueo |
| [HU-74](../../docs/historias-de-usuario-completas-ascenso.md#hu-74-iniciar-sesión-con-verificación-en-dos-pasos) · RF-37 | CA-74.1 Exigido por rol | CA-74.3 Código inválido | CA-74.2 Comité externo |
| [HU-75](../../docs/historias-de-usuario-completas-ascenso.md#hu-75-gestionar-usuarios-internos-y-evaluadores-externos) · RF-37 | CA-75.1 Alta | CA-75.2 Correo duplicado | CA-75.7 Última Dirección |
| [HU-76](../../docs/historias-de-usuario-completas-ascenso.md#hu-76-gestionar-tipos-de-usuario-y-permisos) · RF-37 | CA-76.1 Cambio aplicado | CA-76.2 Incompatibles | CA-76.3 Tipo en uso |
| [HU-77](../../docs/historias-de-usuario-completas-ascenso.md#hu-77-controlar-el-acceso-a-cada-operación-y-dato) · RF-37 | Consultar el expediente propio con el rol habilitado | CA-77.2 Sin permiso | CA-77.6 Conflicto |
| [HU-78](../../docs/historias-de-usuario-completas-ascenso.md#hu-78-gestionar-el-calendario-académico) · RF-38 | CA-78.1 Crear | CA-78.2 Solapamiento | CA-78.4 Renovación en curso |
| [HU-79](../../docs/historias-de-usuario-completas-ascenso.md#hu-79-declarar-un-conflicto-de-interés-como-coordinador-o-dirección) · RF-39 | CA-79.1 Exclusión | CA-79.3 Irreversible | CA-79.5 Ciclos siguientes |
| [HU-80](../../docs/historias-de-usuario-completas-ascenso.md#hu-80-consultar-el-panel-de-indicadores) · RF-40 | CA-80.1 Indicadores | CA-80.5 Aislamiento | CA-80.6 Reconexión |
