# 10 – Consulta de becas vigentes (doble beneficio)

El contexto no posee las becas. Consulta por identificación, en todos los programas, mediante `BecasVigentesPort` (HU-02).

**Beca vigente** = Otorgada, Activa, Suspendida o Renovada (RD-05). Concluida y Revocada no cuentan.

```mermaid
classDiagram
  class BecaVigenteResumen{ BecaId id; ProgramaBecaId programaId; PeriodoAcademicoId periodo; TipoCobertura cobertura; EstadoBeca estado }
```

## Servicio de dominio `PoliticaDobleBeneficio`

Se evalúa **primero la Regla B** (en cualquier período, **RD-106**) y luego la **Regla A** (mismo período). Si se violan ambas, el resultado informa la **Regla B** (**RD-108**). Si los puertos de becas o programas no responden, la verificación **falla cerrada** (`DobleBeneficio.VerificacionNoDisponible`, **RD-107**) sin registrar bloqueo.

| Regla | Condición | Resultado |
|---|---|---|
| B (RN-01, RD-106) | Beca vigente de cobertura **completa** (cualquier período) y el programa destino también es de cobertura completa | **Bloquear siempre**, aunque haya acumulación. |
| A (RF-01, RD-108) | Beca vigente en el mismo período del ciclo y programa **sin** acumulación | **Bloquear**: «Ya tienes una beca vigente en el periodo {periodo} en el programa {programa}; este programa no permite acumulación». |
| A con acumulación | Programa permite acumulación y no se viola B | **Permitir** y marcar `conAcumulacion` indicando la beca. |
| Sin becas vigentes | – | Permitir. |

Un bloqueo no crea postulación y registra `PostulacionBloqueadaPorDobleBeneficio` (postulante, programa destino, beca causante, regla).

La Regla B se vuelve a verificar al emitir y aceptar la oferta (Área 3), porque el postulante puede recibir otra beca entre ambos momentos.
