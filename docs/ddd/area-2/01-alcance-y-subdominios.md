# 01 · Alcance y subdominios

## Alcance del área

El Área 2 toma las postulaciones **En evaluación** y las deja ordenadas en un **ranking emitido**:

- **dentro de la línea de corte** → pasan a otorgamiento (Área 3);
- **en lista de espera** → esperan un cupo liberado hasta la vigencia de la lista;
- **Rechazadas** → por puntaje mínimo (al emitir) o por vencimiento de la lista de espera.

**La postulación no cambia de estado durante la evaluación.** Lo que cambia son las evaluaciones, el ranking y la lista de espera. El estado de la `Postulacion` lo sigue gobernando el contexto de Postulación (Área 1); este contexto solo publica los hechos que lo hacen cambiar.

| HU | Requirement OpenSpec | RF |
|---|---|---|
| HU-14 | Conformación del comité evaluador | RF-06 |
| HU-15 | Rúbrica de evaluación del ciclo | RF-07 |
| HU-16 | Asignación de evaluadores | RF-06 |
| HU-17 | Declaración de conflicto de interés del evaluador | RF-06 |
| HU-18 | Registro de la evaluación | RF-08 |
| HU-19 | Cierre del periodo de revisión | RF-08 |
| HU-20 | Consolidación y emisión del ranking | RF-09 |
| HU-21 | Detección de discrepancia | RF-09 |
| HU-22 | Resolución de discrepancia | RF-09 |
| HU-23 | Resolución de empates y casos límite | RF-10 |
| HU-24 | Lista de espera | RF-10 |
| HU-25 | Cierre de la lista de espera | RF-10 |

Fuera de esta área: la declaración de conflicto del **Coordinador** (RF-39, Área 7), los recordatorios al comité (RF-31, Área 6), la emisión de la oferta (RF-15, Área 3).

## Subdominios

*Pregunta guía de la clase: si esta pieza fuera igual a la de la competencia, ¿el negocio perdería algo?*

| Pieza | Tipo | Por qué | Qué hacer |
|---|---|---|---|
| Evaluación con rúbrica, consolidación, discrepancias, ranking y línea de corte | **Core** | Es la promesa de la Fundación: seleccionar con mérito, de forma imparcial y trazable, y bajar la evaluación "de semanas a días" (objetivo del PRD). Es donde están las reglas más complejas y cambiantes. | Modelo rico, rigor total de DDD, pruebas unitarias de dominio por cada CA. |
| Conflicto de interés y ceguera entre evaluadores | **Core** | Sin imparcialidad demostrable, el ranking no vale. Regla transversal del PRD. | Dentro de los agregados core. |
| Lista de espera | **Core** | Decide quién recibe un cupo liberado; afecta directamente el resultado del proceso. | Agregado propio. |
| Conformación del comité (miembros, jefatura) | **Soporte** | Necesaria, pero es casi un registro de quién participa. | Agregado chico y simple. |
| Notificaciones a evaluadores y postulantes | **Genérico** | Lo resuelve cualquier servicio de correo. | Se delega al contexto de Comunicaciones (Área 6) vía eventos. |
| Identidad, roles, 2FA | **Genérico** | Inicio de sesión con segundo factor. | Proveedor de identidad (Área 7); aquí solo se consume el token JWT. |
| Bitácora de auditoría | **Soporte** | Exigida (RF-35), pero no diferencia. | Se alimenta de los eventos de dominio de este contexto. |

> La clasificación depende de la estrategia, no de la tecnología (Clase 08, slide 8).

