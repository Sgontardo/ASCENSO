# 01 – Alcance y subdominios

## Objetivo
Permitir que un estudiante de una universidad aliada registre su perfil, consulte convocatorias abiertas, postule dentro de la ventana, cargue sus documentos, los subsane si son rechazados y siga su estado, hasta que la postulación entre a evaluación, quede No elegible o sea retirada.

## En alcance
- Perfil de postulante, identificación única y confidencialidad socioeconómica (HU-01).
- Verificación de no doble beneficio (HU-02).
- Publicación, edición y apertura/cierre automáticos del ciclo de postulación (HU-03).
- Consulta de convocatorias abiertas (HU-04).
- Creación y envío de postulaciones (HU-05).
- Carga y versionado de documentos (HU-06).
- Paso a En verificación al cierre (HU-07).
- Aprobación/rechazo de documentos por el coordinador (HU-08).
- Reemplazo de documentos rechazados (HU-09).
- Verificación de completitud documental a la fecha límite de subsanación (HU-10).
- Anulación de No elegible (HU-11).
- Consulta de estado (HU-12) y retiro voluntario (HU-13).

## Fuera de alcance (otras áreas)
| Tema | Área |
|---|---|
| Comité, rúbrica, evaluación, ranking, lista de espera | 2 |
| Programas (configuración, vigencia, cupo, cobertura), convenios, ofertas, becas, historial | 3 |
| Desembolsos | 4 |
| Reportes académicos y renovación | 5 |
| Envío de notificaciones, recordatorios, reportería, bitácora (infraestructura) | 6 |
| Cuentas, roles, 2FA, períodos académicos, conflictos de interés | 7 |

## Subdominios
| Subdominio | Tipo | Justificación |
|---|---|---|
| Ciclo de vida de la postulación | Core | Estados estrictos, sin saltos (RN-26), snapshot al enviar (RD-03). |
| Ciclo de postulación (convocatoria) | Core | Ventanas inamovibles, cupo, solapamientos. |
| Verificación documental y subsanación | Core | Aprobación/rechazo, plazos, completitud, excepciones. |
| Registro de postulantes | Supporting | Perfil, identificación única, confidencialidad. |
| Doble beneficio | Supporting | Reglas A y B sobre becas vigentes. |
| Almacenamiento de archivos (Firebase) | Generic | Servicio ya existente (RN-13). |
| Cuentas, notificaciones, bitácora | Generic | Provistos por otras áreas. |
