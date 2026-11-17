# 07 · Agregado `DatosDePagoDelBecario`

**Raíz:** `DatosDePagoDelBecario` · **Clave:** `BecarioId` · **HU:** 40, 41.

## Estado

`BecarioId`, `Vigentes: DatosBancarios?`, `Historial[]`, `TitularTerceroConfirmado`, `Version`.

`DatosBancarios` (VO): banco, tipo de cuenta (corriente/ahorro), número de cuenta, nombre e identificación del titular.

## Comportamiento

| Método | Parámetros clave | Evento | HU |
|---|---|---|---|
| `Registrar` (fábrica estática) | `becarioId`, `DatosBancarios`, `confirmaTitularTercero?`, `ContextoDeDecision` | `DatosDePagoRegistrados` | HU-40 |
| `Modificar` | `nuevos: DatosBancarios`, `ComprobanteOtp`, `ContextoDeDecision` | `DatosDePagoModificados` | HU-41 |

## Invariantes

| ID | Invariante | Fuente |
|---|---|---|
| INV-PAG-01 | Registro único por la vía de HU-40; un segundo intento se rechaza y se ofrece modificar. | CA-40.3 |
| INV-PAG-02 | Datos completos y número de cuenta con la longitud y el formato del banco. | CA-40.2 |
| INV-PAG-03 | Si el titular no es el becario, se exige confirmación expresa de que la cuenta es de un tercero y se registra. | HU-40 FA-2 |
| INV-PAG-04 | Modificar exige `ComprobanteOtp` del **actor que hace el cambio** (becario o administrador financiero); si no se valida, los datos anteriores quedan intactos. | RN-11, HU-41 |
| INV-PAG-05 | Al modificar, los datos anteriores pasan al historial; el evento guarda solo los últimos 4 dígitos de la cuenta anterior y de la nueva. | HU-41 paso 7 |
| INV-PAG-06 | El número completo nunca se expone; coordinadores y comité ven solo la máscara (restricción aplicada en la capa de consulta). | CA-40.4 |

## Notas de implementación

- El OTP **no** se pide en el primer registro (HU-40, nota); sí al modificar.
- Los desembolsos `Programado` no se actualizan al modificar los datos: guardan el `Destinatario` y se pagan contra los datos vigentes al confirmar (CA-41.6, FA-5). Los `Pagado` no cambian.
- Los datos bancarios de la **universidad aliada** (pago directo) no están aquí; vienen del convenio del Área 3 (`IConvenioUniversidadPort`).
- El número de cuenta se guarda protegido (cifrado en reposo); nunca viaja completo en eventos, logs ni bitácora.
- Notificación: al administrador financiero al registrar; al **correo registrado del becario** en todo cambio (también cuando lo hace finanzas).