# 06 – Agregado Postulante

**Raíz:** `Postulante` (HU-01)

```mermaid
classDiagram
  class Postulante{
    PostulanteId id
    CuentaId cuentaId
    Identificacion identificacion
    Contacto contacto
    DatosAcademicos academicos
    PerfilSocioeconomico socioeconomico
  }
  class DatosAcademicos{ UniversidadId; CarreraId; PeriodoAcademicoId; CondicionAcademica }
  class PerfilSocioeconomico{ Dinero ingresoFamiliar; ComposicionFamiliar composicion }
  Postulante *-- DatosAcademicos
  Postulante *-- PerfilSocioeconomico
```

## Precondiciones
Cuenta con correo verificado; existe universidad con convenio vigente; existe período académico actual.

## Invariantes
1. Campos mínimos completos: identificación (tipo y número), contacto (correo, teléfono, dirección), universidad, carrera, período, condición académica, ingreso, composición.
2. Ingreso familiar ≥ 0; composición ≥ 1 integrante.
3. Universidad aliada con convenio **vigente** y carrera elegible de ese convenio.
4. Identificación única entre perfiles; el rechazo no revela datos del otro perfil.
5. Un perfil por cuenta.
6. Ingreso y composición solo visibles para quien evalúa o decide sobre sus postulaciones.
7. Cambios de perfil no alteran postulaciones enviadas (RD-03).

## Comportamiento
| Método | Evento |
|---|---|
| `registrar(...)` (fábrica) | `PerfilDePostulanteRegistrado` |
| `actualizar(...)` | `PerfilDePostulanteActualizado` (quién, cuándo, campos cambiados) |
| `puedePostular()` | – |

## Nota de alcance
La condición matriculado/admitido se declara aquí y se respalda con un documento obligatorio del ciclo que verifica el coordinador (HU-08).
