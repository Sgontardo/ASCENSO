"use client";
import { useParams } from "next/navigation";
import { Alerta } from "@/shared/ui";
import { esId } from "../configuracion";
import { GestionDePago } from "./DatosDePagoDelBecario";
export function ModificacionDatosDePagoFinanzas() {
  const { becarioId } = useParams<{ becarioId: string }>();
  return esId(becarioId) ? (
    <GestionDePago key={becarioId} id={becarioId} />
  ) : (
    <Alerta tono="peligro">Identificador de becario inválido.</Alerta>
  );
}
