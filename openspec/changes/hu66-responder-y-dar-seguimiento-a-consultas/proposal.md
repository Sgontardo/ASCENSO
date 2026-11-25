# Proposal: HU-66 Responder y dar seguimiento a las consultas

## Why

Con la HU-65, postulantes y becarios ya pueden abrir consultas ligadas a su expediente. Falta el otro lado: que el Coordinador vea las consultas de sus programas por estado, las responda, las cierre y se entere de las que llevan demasiado tiempo sin respuesta, para que ninguna duda quede sin atender (RF-32).

## What Changes

- El Coordinador abre la **bandeja de consultas**: ve solo las de sus programas, con estado (Abierta, Respondida, Cerrada), expediente asociado, último mensaje y tiempo sin respuesta; las Abiertas primero. Puede filtrar por estado y las nuevas aparecen sin recargar (CA-66.3, CA-66.4, FA-2).
- Abre una consulta, ve la conversación y un acceso al expediente asociado.
- Responde: la respuesta se agrega a la conversación, la consulta pasa a **Respondida**, se registra `ConsultaRespondida` y el solicitante la ve al instante con una notificación (CA-66.1).
- Marca la consulta como resuelta: queda **Cerrada** y se registra `ConsultaCerrada` (CA-66.2).
- Una consulta Abierta más de 2 días hábiles (configurable) se resalta y el Coordinador recibe un aviso (FA-1, CA-66.5).
- Si la consulta es sobre pagos, el Coordinador puede derivarla al Administrador financiero, que la responde; sigue ligada al mismo expediente (FA-3).
- Una respuesta vacía no se envía (FA-4).
- Un Coordinador con conflicto de interés declarado con el solicitante no ve su consulta; la recibe el responsable alterno (RN-02).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `consultas` (la crea la HU-65): se agregan la bandeja del Coordinador, responder, cerrar, consulta sin respuesta, derivar al Administrador financiero y el manejo del conflicto de interés.

## Impact

- **Trazabilidad:**
  - RF-32 (consultas).
  - HU-66: CA-66.1 a CA-66.5 y FA-1 a FA-4.
  - Reglas RN-12 (verificación en dos pasos del Coordinador), RN-03 (bitácora) y RN-02 (conflicto de interés); RNF de actualizaciones en tiempo real.
  - Bitácora: `ConsultaRespondida`, `ConsultaCerrada`.
- **Microservicios:**
  - `Ascenso.Comunicaciones` (**modificado**; lo crean las HU-62 y HU-65). Cambios en el dominio:
    - `Consulta` gana `Responder`, `CerrarPorCoordinador` y `DerivarA`.
    - `PoliticaDeComunicacion` gana `TiempoMaximoSinRespuesta` (días hábiles).
    - Servicios `DetectorDeConsultasSinRespuesta` y `CalendarioDeDiasHabiles`.
  - Identidad y Acceso (Área 7): alcance del Coordinador por programa, conflictos de interés y responsable alterno.
- **Documentación de referencia:** `docs/ddd/area-6/08-agregado-consulta.md`, `07-agregado-plazo-y-politica-de-comunicacion.md` §1, `14-servicios-fabricas-y-repositorios.md` y `docs/ddd/area-7/08-agregado-conflicto-de-interes.md`.
