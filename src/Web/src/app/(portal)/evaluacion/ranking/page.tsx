import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeRanking() {
  return (
    <GuardiaDeRuta rolesPermitidos={["MiembroDelComite", "Coordinador"]} requiereJefatura>
      <section className="flex flex-col gap-2">
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 2 · Jefatura</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Ranking y casos límite</h1>
        <p className="text-cuerpo text-neutro-texto-2">
          Módulo de ranking y casos límite del Área 2 en construcción.
        </p>
      </section>
    </GuardiaDeRuta>
  );
}
