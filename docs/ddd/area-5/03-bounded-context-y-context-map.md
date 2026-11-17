# 03 · Bounded context y context map

## La "Beca" en cada contexto

| Contexto | Qué significa `Beca` |
|---|---|
| `AcademicContext` (este) | Un compromiso con condiciones de permanencia y un estado legal con transiciones restringidas. **Es el dueño del agregado `Beca`.** |
| `DisbursementContext` (Área 4) | Una autorización de pago: `BecaId`, monto aprobado por periodo y un estado que habilita o no los pagos. |
| `ProgramContext` (Área 3) | Una oferta con monto, duración y cupo dentro de un programa con presupuesto. |

## Mapa de contextos

```text
          +---------------------------------------+
          | ProgramContext (Área 3)               |
          | Config. de permanencia · Presupuesto  |
          +----------+-----------------+----------+
        Published Language          ACL: IPresupuestoProgramaPort
        (IConfiguracionDelPrograma)         |
                     v                      v
+----------------------------------+  eventos síncronos  +---------------------------+
| AcademicContext [CORE]           | ------------------> | DisbursementContext       |
| Beca · SeguimientoAcademico      |  Customer/Supplier  | (Área 4)                  |
+----------------+-----------------+                     +---------------------------+
                 |
      ACL: Adapter + Fábrica
                 v
   API de Universidad Aliada (externo, simulado en Postman)
```

## Relaciones

| Relación | Patrón | Detalle |
|---|---|---|
| Este → `DisbursementContext` | **Customer/Supplier** (este es upstream) | Los eventos de la beca detienen, reanudan o cancelan pagos; el otro contexto consulta el estado por `IConsultaEstadoBeca`. |
| `ProgramContext` → este | **Published Language** | Condiciones de permanencia, consecuencias, mínimo de renovación, ventana, duración, pausa máxima, excepción, por `IConfiguracionDelPrograma`. |
| Este → `ProgramContext` | **ACL** | Reserva y liberación de presupuesto por `IPresupuestoProgramaPort`. |
| Este → API de universidad | **ACL (Adapter + Factory)** | Un adaptador por universidad traduce su formato a `EstatusAcademicoNormalizado`; credenciales en variables de entorno. |
| Este → Área 2 | **Customer/Supplier** | `BecaRevocada` hace que la lista de espera proponga al siguiente (HU-24). |
| Shared Kernel con Áreas 3 y 4 | **Shared Kernel** | `Dinero`, `PeriodoAcademico`, `ContextoDeDecision`, `ComprobanteOtp` (definidos en `area-4/08`). |

## ACL de universidades

El dominio define el puerto `IProveedorEstatusAcademico` y el VO `EstatusAcademicoNormalizado`. Cada universidad tiene un adaptador en `Infrastructure` que traduce su formato; una fábrica elige el adaptador según la universidad. Es el "patrón para manejar las diferentes API de las universidades" de las notas de clase. La conversión de escala vive en el VO `Promedio`, no en el adaptador.