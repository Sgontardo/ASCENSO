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
