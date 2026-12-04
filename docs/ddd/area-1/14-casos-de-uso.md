# 14 – Casos de uso

| ID | Caso de uso | Actor | HU | Agregados |
|---|---|---|---|---|
| CU-01 | Registrar o actualizar perfil | Postulante | HU-01 | Postulante |
| CU-02 | Verificar doble beneficio | Sistema | HU-02 | Servicio, BecasVigentesPort |
| CU-03 | Publicar o editar ciclo | Coordinador | HU-03 | Ciclo |
| CU-04 | Abrir y cerrar ciclo | Sistema | HU-03, HU-07 | Ciclo, Postulación |
| CU-05 | Consultar convocatorias abiertas | Postulante | HU-04 | Ciclo (lectura) |
| CU-06 | Crear postulación | Postulante | HU-05, HU-02 | Postulación |
| CU-07 | Cargar o reemplazar documento | Postulante | HU-06 | Postulación |
| CU-08 | Enviar postulación | Postulante | HU-05 | Postulación |
| CU-09 | Pasar a En verificación al cierre | Sistema | HU-07 | Ciclo, Postulación |
| CU-10 | Aprobar o rechazar documento | Coordinador | HU-08 | Postulación |
| CU-11 | Reemplazar documento rechazado | Postulante | HU-09 | Postulación |
| CU-12 | Verificar completitud documental | Sistema | HU-10 | Postulación |
| CU-13 | Anular No elegible | Coordinador | HU-11 | Postulación |
| CU-14 | Consultar estado de postulación | Postulante | HU-12 | Postulación (lectura) |
| CU-15 | Retirar postulación | Postulante | HU-13 | Postulación |

## Ejemplo: CU-06 Crear postulación
1. Verificar ciclo Abierto y que universidad y carrera del postulante son elegibles.
2. `PoliticaDobleBeneficio` (CU-02): bloquear o marcar acumulación.
3. Verificar RD-02: sin otra postulación vigente en el ciclo; si existe, llevar a la existente.
4. Crear en preparación y mostrar avance «n de m obligatorios».

## Ejemplo: CU-13 Anular No elegible
1. Coordinador responsable, con 2FA y sin conflicto de interés.
2. `RankingPort` indica que el ranking no está emitido.
3. Justificación y destino. Admitir → En evaluación. Reabrir → En verificación con fecha futura propia.
4. Evento a bitácora y notificación.

## Permisos
Postulante: solo lo propio (CU-01, 05–08, 11, 14, 15). Coordinador responsable del programa con 2FA: CU-03, 10, 13. El comité no accede a la verificación (CA-08.6). Sistema: CU-02, 04, 09, 12.
