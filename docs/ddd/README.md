# ASCENSO · Documentación DDD — índice global y Context Map

> Modelo de dominio de ASCENSO (Plataforma de Becas y Ayudas Estudiantiles, UCAB – Desarrollo de Software).
> Esta carpeta reúne las **7 áreas DDD** que se despliegan en **8 microservicios** `.NET 8` con PostgreSQL 16 (Database-per-Service), Keycloak, Firebase, Hangfire y SignalR.

## 1. Áreas DDD, microservicios y documentación

| Área DDD | Bounded context(s) | Microservicio `.sln` | Puerto local | Base de datos / esquema | Agregados principales | README y diagramas reales |
|---|---|---|---|---|---|---|
| **Área 1** · Postulación y Documentación | Postulación y Documentación | `Ascenso.Postulaciones` · `src/Postulaciones/Ascenso.Postulaciones.sln` | `:5001` | `ascenso_postulacion` · esquema `postulaciones` | `Postulante`, `CicloPostulacion`, `Postulacion` | [README](area-1/README.md) · [Context Map](area-1/03-bounded-context-y-context-map.md) · [Agregados](area-1/05-agregados-resumen.md) · [Postulante](area-1/06-agregado-postulante.md) · [Ciclo](area-1/07-agregado-ciclo-de-postulacion.md) · [Postulación](area-1/08-agregado-postulacion.md) · [Becas vigentes](area-1/10-consulta-de-becas-vigentes.md) |
| **Área 2** · Evaluación y Comité | Evaluación | `Ascenso.Evaluacion` · `src/Evaluacion/Ascenso.Evaluacion.sln` | `:5002` | `ascenso_evaluacion` · esquema `evaluacion` | `ComiteEvaluador`, `CicloDeEvaluacion`, `Evaluacion`, `Ranking`, `ListaDeEspera` | [README](area-2/README.md) · [Context Map](area-2/03-bounded-context-y-context-map.md) · [Agregados](area-2/05-agregados-resumen.md) · [Comité](area-2/06-agregado-comite-evaluador.md) · [Ciclo y rúbrica](area-2/07-agregado-ciclo-de-evaluacion.md) · [Evaluación](area-2/08-agregado-evaluacion.md) · [Ranking](area-2/09-agregado-ranking.md) · [Lista de espera](area-2/10-agregado-lista-de-espera.md) · [Hexagonal](area-2/17-arquitectura-hexagonal-y-antipatrones.md) |
| **Área 3** · Programas, Fondos y Otorgamiento | Programas y Fondos · Otorgamiento | `Ascenso.Programas` · `src/Programas/Ascenso.Programas.sln` | `:5003` | `ascenso_programas` · esquema `programas` | `ProgramaDeBeca`, `Donante`, `UniversidadAliada`, `OfertaDeBeca`, `CompromisoDelBecario`, `Becario` | [README](area-3/README.md) · [Context Map](area-3/03-bounded-context-y-context-map.md) · [Agregados](area-3/05-agregados-resumen.md) · [Programa](area-3/06-agregado-programa-de-beca.md) · [Universidad aliada](area-3/08-agregado-universidad-aliada.md) · [Oferta](area-3/09-agregado-oferta-de-beca.md) · [Compromiso](area-3/10-agregado-compromiso-del-becario.md) |
| **Área 4** · Desembolsos y Pagos | Desembolsos | `Ascenso.Desembolsos` · `src/Desembolsos/Ascenso.Desembolsos.sln` | `:5004` | `ascenso_desembolsos` · esquema `desembolsos` | `CalendarioDeDesembolsos`, `DatosDePagoDelBecario`, `RevisionDeSuspension` | [README](area-4/README.md) · [Diagramas de contexto, agregados, estados y OTP](area-4/diagramas.md) |
| **Área 5** · Gestión de la Beca | Gestión de la Beca | `Ascenso.GestionDeBecas` · `src/GestionDeBecas/Ascenso.GestionDeBecas.sln` | `:5005` | `ascenso_seguimiento` · esquema por defecto `public` (Hangfire en `hangfire_gestion_becas`) | `Beca`, `OfertaDeBeca`, `CompromisoDelBecario`, `SeguimientoAcademico` | [README](area-5/README.md) · [Diagramas de contexto, agregados, estados, conclusión y proveedores](area-5/diagramas.md) |
| **Área 6** · Comunicaciones, Reportería y Cumplimiento | Comunicaciones | `Ascenso.Comunicaciones` · `src/Comunicaciones/Ascenso.Comunicaciones.sln` | `:5006` | `ascenso_comunicaciones` · esquema `comunicaciones` | `Notificacion`, `PlantillaDeNotificacion`, `PoliticaDeComunicacion`, `Plazo`, `Consulta` | [README](area-6/README.md) · [Context Map](area-6/03-bounded-context-y-context-map.md) · [Notificación](area-6/06-agregado-notificacion.md) · [Plazo y política](area-6/07-agregado-plazo-y-politica-de-comunicacion.md) · [Consulta](area-6/08-agregado-consulta.md) · [Hexagonal](area-6/19-arquitectura-hexagonal-y-antipatrones.md) |
| **Área 6** · Reportería, Auditoría y Panel (Área 7) | Reportería e Indicadores · Auditoría y Cumplimiento · Panel de indicadores | `Ascenso.Reporteria` · `src/Reporteria/Ascenso.Reporteria.sln` | `:5008` | `ascenso_reporteria` · esquema `reporteria` | `ConsentimientoDePresentacion`, `ReporteDeImpacto`, `ProgramacionDeReporteDeImpacto`, `ExportacionDeReporte`, `RegistroDeBitacora`, `ExportacionParaAuditoria` | [README del Área 6](area-6/README.md) · [Context Map](area-6/03-bounded-context-y-context-map.md) · [Consentimiento](area-6/09-agregado-consentimiento-de-presentacion.md) · [Reporte de impacto](area-6/10-agregado-reporte-de-impacto.md) · [Exportación para auditoría](area-6/12-agregado-exportacion-para-auditoria.md) · [Hexagonal](area-6/19-arquitectura-hexagonal-y-antipatrones.md) |
| **Área 7** · Administración General | Identidad y Acceso · Calendario Académico · Panel de indicadores (modelo de lectura en Reportería) | `Ascenso.Administracion` · `src/Administracion/Ascenso.Administracion.sln` | `:5007` | `ascenso_identidad` · esquema `administracion` | `Usuario`, `TipoDeUsuario`, `CatalogoDeIncompatibilidades`, `ConflictoDeInteres`, `ResponsableAlterno`, `CalendarioAcademico` | [README](area-7/README.md) · [Context Map](area-7/03-bounded-context-y-context-map.md) · [Usuario](area-7/06-agregado-usuario.md) · [Conflicto de interés](area-7/08-agregado-conflicto-de-interes.md) · [Calendario](area-7/10-agregado-calendario-academico.md) |

**Notas de verificación**

- Los puertos `:5001` a `:5008` y las bases `ascenso_*` corresponden a `docker-compose.yml` y `deploy/postgres/init.sql`; los esquemas se verificaron en los `*DbContext` de cada infraestructura (`HasDefaultSchema`), salvo `GestionDeBecas`, que usa el esquema por defecto y `hangfire_gestion_becas` para Hangfire.
- El **Área 6** se despliega en dos microservicios (`Comunicaciones` y `Reportería`) y el **Área 7** en uno (`Administración`), por lo que las 7 áreas se despliegan en 8 microservicios.
- El **Área 4** (`Desembolsos`) no tiene integración directa con Evaluación; ambas se relacionan con el resto mediante eventos y contratos internos documentados en cada área.
- Cada archivo de la columna *README y diagramas reales* contiene los diagramas Mermaid vigentes del área; los documentos de contexto, agregados y arquitectura hexagonal son la fuente para leer el modelo.

## 2. Context Map global de ASCENSO

```mermaid
flowchart LR
  A1["Área 1 · Postulaciones (:5001)"]
  A2["Área 2 · Evaluación (:5002)"]
  A3["Área 3 · Programas (:5003)"]
  A4["Área 4 · Desembolsos (:5004)"]
  A5["Área 5 · Gestión de Becas (:5005)"]
  A6A["Área 6 · Comunicaciones (:5006)"]
  A7["Área 7 · Administración (:5007)"]
  A6B["Área 6 · Reportería y Auditoría (:5008)"]
  KC[("Keycloak (:8080)")]
  UA[("Universidad Aliada · Mock Postman")]
  FB[("Firebase")]

  A1 -->|"Customer-Supplier: PostulacionEnEvaluacion, ciclo y expediente"| A2
  A2 -->|"Published Language: RankingEmitido y PostulacionRechazada"| A1
  A2 -->|"Published Language: RankingEmitido y PostulanteDeListaDeEsperaPropuesto"| A3
  A3 -->|"Customer-Supplier + OHS: condiciones de otorgamiento, cupo y presupuesto"| A2
  A3 -->|"Published Language: OfertaEmitida, OfertaRechazada, OfertaExpirada y BecaRevocada"| A2
  A3 -->|"Customer-Supplier: OfertaAceptada, CompromisoAprobado y configuración"| A5
  A5 -->|"Published Language: estado legal de la beca y renovaciones"| A4
  A4 -->|"Published Language: DesembolsoPagado, DesembolsoDevuelto y DesembolsoCancelado"| A3
  A5 -->|"Published Language: BecaOtorgada, BecaActivada, BecaRevocada y BecaConcluida"| A3
  A3 -->|"Published Language: PeriodoDeReporteAbierto y VentanaDeRenovacionAbierta"| A5

  A1 & A2 & A3 & A4 & A5 & A7 -->|"Published Language: eventos de integración por outbox"| A6A
  A1 & A2 & A3 & A4 & A5 & A6A & A7 -->|"Published Language: eventos, proyecciones y RegistroDeBitacora"| A6B
  A6A -->|"RegistroDeBitacora"| A6B

  A7 -->|"OHS + Conformist: JWT, autorización dinámica, calendario y conflictos"| A1 & A2 & A3 & A4 & A5 & A6A & A6B
  KC -->|"OIDC, JWT, JWKS, 2FA TOTP y tokens M2M client_credentials"| A1 & A2 & A3 & A4 & A5 & A6A & A6B
  KC -->|"OIDC/JWT y Admin API; Administración aplica ACL IProveedorDeIdentidad"| A7

  A5 -->|"ACL: IProveedorEstatusAcademico, FabricaDeProveedoresAcademicos y ProveedorUniversidadA/B"| UA
  A1 & A3 & A4 & A5 & A6A & A6B -->|"ACL: almacenamiento de documentos y PDF"| FB
```

### Lectura de relaciones DDD

| Tipo de relación | Dónde aparece | Contrato o mecanismo |
|---|---|---|
| **Customer-Supplier** | Programas → Evaluación; Postulaciones → Evaluación; Programas → Gestión de Becas | El proveedor expone consultas o condiciones (`ICondicionesDelPrograma`, `ICatalogoDeCiclos`, catálogo de postulaciones) y el consumidor se adapta a su contrato. |
| **Published Language** | Evaluación → Postulaciones, Programas, Comunicaciones y Reportería; Gestión de Becas ↔ Desembolsos y Programas; todas las áreas → Comunicaciones y Reportería | Sobres y eventos de integración versionados (`RankingEmitido`, `OfertaEmitida`, `RegistroDeBitacora`, etc.) entregados al menos una vez desde el outbox e idempotentes por `eventoId`. |
| **Open Host Service + Conformist** | Administración → todas las áreas; Keycloak → todas las APIs | Cada API valida firma, emisor, audiencia, roles y 2FA del JWT; Administración ofrece el servicio abierto de autorización dinámica y el calendario académico. |
| **Anti-Corruption Layer (ACL)** | Evaluación con Postulaciones, Programas y Administración; Gestión de Becas con Universidad Aliada; Administración con Keycloak; Áreas 1, 3, 4, 5 y 6 con Firebase | Puertos y adaptadores propios (`TraductorDeProgramas`, `CatalogoDePostulacionesHttp`, `ProveedorDeIdentidadKeycloak`, `FabricaDeProveedoresAcademicos`, `AlmacenDeArchivosFirebase`) que traducen modelos externos y fallan cerrado. |
| **Shared Kernel** | Áreas 3, 4 y 5; contrato de bitácora entre todas las áreas | Value Objects compartidos como `Dinero` y el contrato de `RegistroDeBitacora` consolidado en Reportería. |

## 3. Convenciones de los diagramas

- Los diagramas usan únicamente tipos estándar soportados por GitHub: `flowchart TB`, `flowchart LR`, `stateDiagram-v2`, `classDiagram` y `sequenceDiagram`.
- Los nombres de agregados, estados, eventos, puertos, rutas y servicios provienen del código vigente bajo `src/` y de los acuerdos del repositorio; no se inventan endpoints ni estados.
- Para los diagramas de arquitectura general y de seguridad se complementa este índice con [Arquitectura general](../arquitectura/arquitectura-general.md).
