# 05 · Agregados: resumen

| Agregado | Raíz | Entidades internas | Clave | Invariantes protegidas |
|---|---|---|---|---|
| Calendario de desembolsos | `CalendarioDeDesembolsos` | `Desembolso` | `BecaId` + `PeriodoAcademico` | Tope por becario y periodo, confirmación con OTP y beca habilitada, transiciones de estado, `Fallido`/`Devuelto` terminales, pago parcial. |
| Datos de pago | `DatosDePagoDelBecario` | — (`DatosBancarios` es un VO, con historial) | `BecarioId` | Registro único, formato válido, OTP al modificar, historial, máscara. |
| Revisión de suspensión (HU-46) | `RevisionDeSuspension` | — (`PoliticaDeAvisos` es un VO) | `SuspensionId` | Un aviso por día como máximo, el contador solo crece al avisar, `Resuelta` o indefinida no avisa; al posponer reinicia la cuenta. |

## Por qué estos límites

**`CalendarioDeDesembolsos` es la raíz y no `Desembolso`.** El tope por periodo (RN-18) es una suma sobre varios desembolsos. El pago parcial (HU-43 FA-3) y la reprogramación (HU-44) crean desembolsos nuevos dentro del mismo periodo. Un `Desembolso` aislado no puede garantizar esas reglas; el calendario sí, y además permite bloquear la confirmación de un desembolso sin tocar los de otras becas.

**`DatosDePagoDelBecario` es un agregado y no un VO dentro de `Desembolso`.** Tiene ciclo de vida (registro único, modificaciones con OTP, historial) y el CA-41.6 exige que un desembolso programado se pague contra los datos **vigentes al confirmar**, no contra una copia tomada al programar.

**La `Beca` no es de este contexto.** Aquí solo se conoce su `BecaId` y si habilita pagos. Su estado legal lo decide el Área 5.

## Referencias entre agregados

Solo por identidad: `CalendarioDeDesembolsos` guarda `BecaId`; `Desembolso` guarda `Destinatario` (`BecarioId` o `UniversidadId`); `DatosDePagoDelBecario` se identifica por `BecarioId`. Nunca por objeto.

## Alternativas descartadas

| Alternativa | Motivo del descarte |
|---|---|
| `Desembolso` como raíz | No puede proteger el tope por periodo ni crear la diferencia del pago parcial de forma atómica. |
| `DatosDePago` como VO del `Desembolso` | Rompe CA-41.6 y duplica datos bancarios en cada pago. |
| Un agregado único "Beca financiera" con calendario y datos de pago | Bloqueo de contención innecesario: modificar datos bancarios no debe competir con confirmar pagos. |