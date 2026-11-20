# 04 – Event Storming

| # | Actor | Comando | Evento / bitácora | Política |
|---|---|---|---|---|
| 1 | Postulante | RegistrarPerfil | PerfilDePostulanteRegistrado | Habilita postular. |
| 2 | Postulante | ActualizarPerfil | PerfilDePostulanteActualizado | No altera postulaciones ya enviadas. |
| 3 | Coordinador | PublicarCiclo | CicloDePostulacionPublicado | Estado Programado (o Abierto si apertura inmediata). |
| 4 | Coordinador | EditarCiclo | CicloDePostulacionModificado | Solo si Programado. |
| 5 | Sistema | AbrirCiclo | CicloDePostulacionAbierto | Aparece en convocatorias. |
| 6 | Postulante | IniciarPostulacion | PostulacionBloqueadaPorDobleBeneficio (alterno) | Reglas A y B. |
| 7 | Postulante | CargarDocumento | DocumentoCargado | Valida formato y tamaño. |
| 8 | Postulante | ReemplazarDocumento | DocumentoReemplazado | Conserva versión anterior. |
| 9 | Postulante | EnviarPostulacion | PostulacionRecibida | Notifica; guarda copia del perfil. |
| 10 | Sistema | CerrarCiclo | CicloDePostulacionCerrado | Dispara paso a En verificación. |
| 11 | Sistema | PasarAVerificacion | PostulacionEnVerificacion | Notifica; las no enviadas quedan sin efecto. |
| 12 | Coordinador | AprobarDocumento | DocumentoAprobado | Si todos los obligatorios: documentación verificada. |
| 13 | Coordinador | RechazarDocumento | DocumentoRechazado | Motivo obligatorio; notifica. |
| 14 | Postulante | ReemplazarDocumentoRechazado | DocumentoReemplazado | Notifica al coordinador. |
| 15 | Sistema | VencerSubsanacion | PostulacionEnEvaluacion / PostulacionNoElegible | Completitud documental. |
| 16 | Coordinador | AnularNoElegible | ResultadoNoElegibleAnulado | Antes del ranking; admite o reabre. |
| 17 | Postulante | RetirarPostulacion | PostulacionRetirada | Solo Recibida o En verificación. |

## Hot spots
- RF-04 del PRD habla de «reglas básicas»; las HU lo limitan a completitud documental (ver D-02).
- Reabrir subsanación exige un job de verificación por postulación (ver doc 09).
- El conflicto de interés del coordinador depende de otra área (ver D-09).

## Eventos externos que consume
`RankingEmitido` (Área 2), `BecaOtorgada/Activada/Concluida/Revocada` (Área 3), `ConflictoDeInteresDeclarado`.
