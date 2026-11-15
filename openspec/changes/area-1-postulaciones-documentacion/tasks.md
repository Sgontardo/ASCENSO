# Tasks

## 1. Perfil de postulante

- [ ] 1.1 Modelo y persistencia del perfil con identificación única (HU-01)
- [ ] 1.2 Formulario con listas filtradas de universidades con convenio vigente y carreras elegibles (CA-01.3)
- [ ] 1.3 Validaciones de campos mínimos, ingreso y composición familiar (CA-01.2)
- [ ] 1.4 Ocultar datos socioeconómicos a usuarios sin función de evaluación o decisión (CA-01.5)
- [ ] 1.5 Eventos PerfilDePostulanteRegistrado y PerfilDePostulanteActualizado

## 2. Convocatorias

- [ ] 2.1 Publicación y edición de ciclos con validaciones de fechas, cupo, documentos y superposición (HU-03)
- [ ] 2.2 Proceso programado de apertura y cierre del ciclo (CA-03.2)
- [ ] 2.3 Bloqueo de cambios con el ciclo Abierto o Cerrado (RD-04)
- [ ] 2.4 Listado y detalle de convocatorias abiertas con indicador de elegibilidad (HU-04)

## 3. Postulaciones

- [ ] 3.1 Verificación de no doble beneficio, reglas A y B (HU-02)
- [ ] 3.2 Creación, guardado parcial y envío con hora del servidor y copia del perfil (HU-05)
- [ ] 3.3 Proceso idempotente de paso a En verificación al cierre (HU-07)
- [ ] 3.4 Vista Mis postulaciones con etapas, documentos y próxima acción (HU-12)
- [ ] 3.5 Retiro con control de concurrencia (HU-13)

## 4. Documentos

- [ ] 4.1 Carga a Firebase con validación de formato y tamaño, y versionado (HU-06)
- [ ] 4.2 Bandeja de verificación del Coordinador con aprobación y rechazo con motivo (HU-08)
- [ ] 4.3 Reemplazo de documentos rechazados dentro del plazo (HU-09)

## 5. Completitud documental

- [ ] 5.1 Proceso idempotente al vencer la subsanación (HU-10)
- [ ] 5.2 Anulación de No elegible con justificación y reapertura individual (HU-11)

## 6. Transversal

- [ ] 6.1 Registro de todos los eventos del área en la bitácora inmutable (RN-03)
- [ ] 6.2 Notificaciones por correo del área (RF-29)
- [ ] 6.3 Pruebas automatizadas, una por cada escenario CA de los specs
