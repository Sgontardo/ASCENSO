# 09 · Servicio de dominio `ServicioDeAutorizacion`

**BC:** Identidad y Acceso · **RF:** RF-37 · **HU:** HU-77
**Propósito:** entregar a cada persona solo lo que su permiso, su alcance y sus conflictos de interés le permiten, aunque intente entrar por otra vía.

Punto único de decisión de acceso. Lo llama **cada** caso de uso de **cada** contexto, en el servidor (RD-23).

## 1. Algoritmo

```text
Autorizar(contexto, permiso, recurso) → Decision
  1. Sesión válida y vigente                          → si no: Denegado(SesionInvalida)
  2. Si la clase exige 2FA: sesión verificada         → si no: Denegado(SegundoFactorRequerido)
  3. Usuario Activo                                    → si no: Denegado(SinPermiso)
  4. Externo: el recurso es propio                     → si no: Denegado(SinPermiso)
     Interno: TipoDeUsuario tiene el permiso           → si no: Denegado(SinPermiso)
  5. Interno: recurso.ProgramaId ∈ Alcance,
     o es ResponsableAlterno de ese postulante         → si no: Denegado(SinPermiso)
  6. Sin ConflictoDeInteres(usuario, recurso.Persona)   → si no: Denegado(SinPermiso)
  7. Permitido + CamposVisibles(permiso, recurso)
```

## 2. Reglas

- **Respuesta uniforme:** todo `Denegado` se presenta igual ("No tiene permiso para esta operación"), exista o no el recurso (CA-77.4). El motivo interno solo va a la bitácora.
- **Campos visibles (`PoliticaDeCamposSensibles`, RD-25):** datos socioeconómicos y documentos del expediente solo si el usuario tiene `VerDatosSocioeconomicos`, alcance en el programa y, si es evaluador, la postulación asignada. Un evaluador solo recibe **su** evaluación (CA-77.7, RN-25).
- **Registro:** cada `Denegado` sobre datos sensibles u operaciones restringidas → `AccesoDenegado` en la bitácora.
- **Permisos frescos:** tipo, permisos y alcance se leen del modelo en cada operación (con caché de pocos segundos invalidada por evento), nunca solo del token; así un cambio aplica sin cerrar sesión (CA-75.4, D-A7-06).

## 3. `DetectorDeAccesosDenegados`

10 `AccesoDenegado` de un mismo usuario en 10 minutos → `AccesosDenegadosRepetidos` → aviso a Dirección (CA-77.5).

## 4. Contrato para las demás áreas (servicio abierto)

| Operación | Respuesta |
|---|---|
| `Autorizar(sesión, permiso, recurso)` | `Permitido` + campos visibles, o `Denegado` (uniforme hacia afuera). Ya considera alcance, `ResponsableAlterno` y conflictos de interés |

Cada área lo invoca desde su capa de aplicación (o desde un comportamiento/aspecto transversal sobre los casos de uso), **antes** de cargar y modificar agregados.

## 5. Reglas de acceso de las vistas del Área 7

| Vista / acción | Quién |
|---|---|
| Usuarios, tipos de usuario, calendario | Dirección (`GestionarUsuarios`, `GestionarTiposDeUsuario`, `GestionarCalendario`) |
| Panel de indicadores | Permiso `VerPanelDeIndicadores` (base: Dirección); el detalle muestra datos socioeconómicos solo con `VerDatosSocioeconomicos` (RD-25) |
| Declarar conflicto | `DeclararConflictoDeInteres` (Coordinador, Dirección); el comité por la HU-17 |
