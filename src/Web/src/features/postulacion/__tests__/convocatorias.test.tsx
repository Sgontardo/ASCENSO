import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { ContextoDeSesion } from "@/shared/auth/AuthContext";
import type { EstadoDeSesion } from "@/shared/auth/tipos";
import { ListadoDeConvocatorias, VistaDeConvocatoria } from "../Convocatorias";
import { RegistroDePerfil } from "../RegistroDePerfil";
import { DetalleDePostulacion } from "../DetalleDePostulacion";
import { MisPostulaciones } from "../MisPostulaciones";
import type { DetalleConvocatoria } from "../api";

const navegar = vi.hoisted(() => vi.fn());
vi.mock("next/navigation", () => ({ useRouter: () => ({ push: navegar }) }));
vi.mock("../DocumentosDeSoporte", () => ({ DocumentosDeSoporte: () => null }));

const detalle: DetalleConvocatoria = {
  id: "ciclo",
  programa: "Beca de mérito",
  periodo: "2026-2",
  apertura: "2026-11-30T12:00:00Z",
  cierre: "2026-12-03T16:00:00Z",
  limiteSubsanacion: "2026-12-05T16:00:00Z",
  cobertura: "Parcial",
  montoCobertura: null,
  porcentajeCobertura: 70,
  cupo: 8,
  universidades: [],
  puedePostular: null,
  requierePerfil: false,
  mensajeElegibilidad: null,
  promedioMinimo: 15,
  umbralIngreso: null,
  documentos: [{ tipoDocumento: "ConstanciaAcademica", obligatorio: true }],
};

const estadoAnonimo: EstadoDeSesion = {
  usuario: null,
  cargando: false,
  modo: "real",
  iniciarSesion: async () => {},
  cerrarSesion: () => {},
  iniciarSesionSimulada: () => {},
};
const postulante: EstadoDeSesion = {
  ...estadoAnonimo,
  usuario: {
    id: "postulante", nombre: "Ana", roles: ["Postulante"], programas: [],
    token: "token-prueba", conSegundoFactor: false, esJefaturaDelComite: false,
  },
};

afterEach(() => {
  vi.unstubAllGlobals();
  navegar.mockClear();
});

describe("Convocatorias", () => {
  it("reintenta la consulta pública y muestra próximas aperturas si no hay abiertas", async () => {
    const enviar = vi.fn()
      .mockRejectedValueOnce(new Error("Sin conexión"))
      .mockResolvedValueOnce(Response.json({ abiertas: [], proximas: [detalle] }));
    vi.stubGlobal("fetch", enviar);
    render(<ContextoDeSesion.Provider value={estadoAnonimo}><ListadoDeConvocatorias /></ContextoDeSesion.Provider>);

    expect(await screen.findByRole("alert")).toHaveTextContent("No se pudieron cargar las convocatorias");
    await userEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(await screen.findByText("No hay convocatorias abiertas.")).toBeInTheDocument();
    expect(screen.getByText("Próximas aperturas")).toBeInTheDocument();
    expect(screen.getByText("Beca de mérito")).toBeInTheDocument();
    expect(enviar.mock.calls[1][1].headers.get("Authorization")).toBeNull();
  });

  it("envía el token y dirige a Mi perfil cuando aún falta registrarlo", async () => {
    const enviar = vi.fn().mockResolvedValue(Response.json({ ...detalle, requierePerfil: true, puedePostular: false }));
    vi.stubGlobal("fetch", enviar);
    render(<ContextoDeSesion.Provider value={postulante}><VistaDeConvocatoria id="ciclo" /></ContextoDeSesion.Provider>);

    expect(await screen.findByRole("link", { name: "Ir a Mi perfil" })).toHaveAttribute("href", "/mi-perfil?convocatoria=ciclo");
    expect(screen.getByText("Promedio mínimo de 15")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Postular" })).not.toBeInTheDocument();
    expect(enviar.mock.calls[0][1].headers.get("Authorization")).toBe("Bearer token-prueba");
  });

  it("muestra el bloqueo informado por HU-02 al elegir Postular", async () => {
    const enviar = vi.fn()
      .mockResolvedValueOnce(Response.json({ ...detalle, puedePostular: true }))
      .mockResolvedValueOnce(Response.json({ codigo: "DobleBeneficio.Bloqueado", mensaje: "Ya tienes una beca vigente." }, { status: 422 }));
    vi.stubGlobal("fetch", enviar);
    render(<ContextoDeSesion.Provider value={postulante}><VistaDeConvocatoria id="ciclo" /></ContextoDeSesion.Provider>);

    await userEvent.click(await screen.findByRole("button", { name: "Postular" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Ya tienes una beca vigente.");
    expect(enviar.mock.calls[1][0]).toBe("/api/postulaciones/ciclos/ciclo/postulaciones");
    expect(enviar.mock.calls[1][1].method).toBe("POST");
  });

  it("lleva al postulante a la postulación existente cuando un inicio se repite", async () => {
    const enviar = vi.fn()
      .mockResolvedValueOnce(Response.json({ ...detalle, puedePostular: true }))
      .mockResolvedValueOnce(Response.json({
        codigo: "Postulacion.YaExisteEnElCiclo", errores: { postulacionId: ["existente"] },
      }, { status: 409 }));
    vi.stubGlobal("fetch", enviar);
    render(<ContextoDeSesion.Provider value={postulante}><VistaDeConvocatoria id="ciclo" /></ContextoDeSesion.Provider>);

    await userEvent.click(await screen.findByRole("button", { name: "Postular" }));
    expect(navegar).toHaveBeenCalledWith("/postulacion/existente");
  });

  it("conserva el avance e informa los faltantes cuando el envío se rechaza", async () => {
    const enviar = vi.fn()
      .mockResolvedValueOnce(Response.json({
        id: "existente", estado: "EnPreparacion", estadoVisible: "No enviada",
        cierre: detalle.cierre, admiteEnvio: true, obligatorios: { cargados: 1, total: 2 },
        documentos: [
          { id: "a", tipo: "Identificación", obligatorio: true, cargado: true },
          { id: "b", tipo: "ConstanciaAcademica", obligatorio: true, cargado: false },
        ],
      }))
      .mockResolvedValueOnce(Response.json({
        codigo: "Postulacion.FaltanObligatorios", mensaje: "Faltan documentos obligatorios.",
        errores: { documentosFaltantes: ["ConstanciaAcademica"] },
      }, { status: 422 }));
    vi.stubGlobal("fetch", enviar);
    render(<ContextoDeSesion.Provider value={postulante}><DetalleDePostulacion id="existente" /></ContextoDeSesion.Provider>);

    await userEvent.click(await screen.findByRole("button", { name: "Enviar postulación" }));
    const aviso = await screen.findByRole("alert");
    expect(aviso).toHaveTextContent("Faltan documentos obligatorios.");
    expect(aviso).toHaveTextContent("Constancia de inscripción o admisión");
    expect(enviar.mock.calls[1][0]).toBe("/api/postulaciones/postulaciones/existente/envio");
  });

  it("muestra el número de recepción y retira la acción de envío al confirmar", async () => {
    const borrador = {
      id: "existente", estado: "EnPreparacion", estadoVisible: "No enviada",
      cierre: detalle.cierre, admiteEnvio: true, obligatorios: { cargados: 1, total: 1 }, documentos: [],
    };
    const recibida = {
      ...borrador, estado: "Recibida", estadoVisible: "Recibida",
      numero: "POS-2026-000001", recibidaEn: detalle.apertura,
    };
    const enviar = vi.fn().mockResolvedValueOnce(Response.json(borrador))
      .mockResolvedValueOnce(Response.json(recibida)).mockResolvedValueOnce(Response.json(recibida));
    vi.stubGlobal("fetch", enviar);
    render(<ContextoDeSesion.Provider value={postulante}><DetalleDePostulacion id="existente" /></ContextoDeSesion.Provider>);

    await userEvent.click(await screen.findByRole("button", { name: "Enviar postulación" }));
    expect(await screen.findByText("POS-2026-000001")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Enviar postulación" })).not.toBeInTheDocument();
  });

  it("enlaza a convocatorias cuando todavía no hay postulaciones", async () => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValueOnce(Response.json([])));
    render(<ContextoDeSesion.Provider value={postulante}><MisPostulaciones /></ContextoDeSesion.Provider>);
    expect(await screen.findByText("Aún no tienes postulaciones.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ver convocatorias abiertas" })).toHaveAttribute("href", "/convocatorias");
  });

  it("ofrece Continuar solo en la postulación que admite envíos", async () => {
    const fila = { id: "actual", programa: "Beca de mérito", periodo: "2026-2", estadoVisible: "No enviada",
      ultimoCambio: detalle.apertura, cierre: detalle.cierre, puedeContinuar: true };
    vi.stubGlobal("fetch", vi.fn().mockResolvedValueOnce(Response.json([fila, { ...fila, id: "vencida", puedeContinuar: false }])));
    render(<ContextoDeSesion.Provider value={postulante}><MisPostulaciones /></ContextoDeSesion.Provider>);
    expect(await screen.findByRole("link", { name: "Continuar" })).toHaveAttribute("href", "/postulacion/actual");
    expect(screen.getByRole("link", { name: "Ver detalle" })).toHaveAttribute("href", "/postulacion/vencida");
  });

  it("muestra las etapas y enlaza la oferta cuando queda otorgada", async () => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValueOnce(Response.json({
      id: "existente", estado: "Otorgada", estadoVisible: "Otorgada", cierre: detalle.cierre,
      etapas: [{ estadoVisible: "Recibida", fecha: detalle.apertura }, { estadoVisible: "En verificación", fecha: detalle.cierre }],
      proximasAcciones: [{ tipo: "ResponderOferta" }], enlaceOferta: "/programas/mi-oferta/oferta",
    })));
    render(<ContextoDeSesion.Provider value={postulante}><DetalleDePostulacion id="existente" /></ContextoDeSesion.Provider>);
    expect(await screen.findByRole("heading", { name: "Historial de estados" })).toBeInTheDocument();
    expect(screen.getByText("En verificación")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Responde la oferta de beca" })).toHaveAttribute("href", "/programas/mi-oferta/oferta");
  });

  it("permite cancelar el retiro sin solicitar un cambio", async () => {
    const datos = { id: "post", estado: "Recibida", estadoVisible: "Recibida", cierre: detalle.cierre };
    const enviar = vi.fn().mockResolvedValueOnce(Response.json(datos));
    vi.stubGlobal("fetch", enviar);
    render(<ContextoDeSesion.Provider value={postulante}><DetalleDePostulacion id="post" /></ContextoDeSesion.Provider>);
    await userEvent.click(await screen.findByRole("button", { name: "Retirar postulación" }));
    const dialogo = within(screen.getByRole("dialog"));
    expect(dialogo.getByText(/el retiro es irreversible/i)).toBeInTheDocument();
    await userEvent.click(dialogo.getByRole("button", { name: "Cancelar" }));
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Postulación recibida" })).toBeInTheDocument();
    expect(enviar).toHaveBeenCalledTimes(1);
  });

  it("reconsulta ante el cierre y requiere una nueva confirmación desde En verificación", async () => {
    const recibida = { id: "post", estado: "Recibida", estadoVisible: "Recibida", cierre: detalle.cierre };
    const verificacion = { ...recibida, estado: "EnVerificacion", estadoVisible: "En verificación" };
    const retirada = { ...recibida, estado: "Retirada", estadoVisible: "Retirada" };
    const enviar = vi.fn()
      .mockResolvedValueOnce(Response.json(recibida))
      .mockResolvedValueOnce(Response.json({ codigo: "Postulacion.EstadoCambioAntesDelRetiro",
        mensaje: "La postulación ahora está En verificación." }, { status: 409 }))
      .mockResolvedValueOnce(Response.json(verificacion))
      .mockResolvedValueOnce(Response.json({ ...retirada, ultimoCambio: detalle.cierre }))
      .mockResolvedValueOnce(Response.json(retirada));
    vi.stubGlobal("fetch", enviar);
    render(<ContextoDeSesion.Provider value={postulante}><DetalleDePostulacion id="post" /></ContextoDeSesion.Provider>);
    await userEvent.click(await screen.findByRole("button", { name: "Retirar postulación" }));
    await userEvent.click(screen.getByRole("button", { name: "Confirmar retiro" }));
    expect(await screen.findByText("La postulación ahora está En verificación.")).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    await userEvent.click(screen.getByRole("button", { name: "Retirar postulación" }));
    await userEvent.type(screen.getByLabelText("Motivo del retiro (opcional)"), "Cambié de universidad");
    await userEvent.click(screen.getByRole("button", { name: "Confirmar retiro" }));
    expect((await screen.findAllByText("Retirada"))[0]).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Retirar postulación" })).not.toBeInTheDocument();
    expect(enviar.mock.calls[1][0]).toBe("/api/postulaciones/mis-postulaciones/post/retiro");
    expect(JSON.parse(String(enviar.mock.calls[1][1].body))).toEqual({ estadoEsperado: "Recibida", motivo: null });
    expect(JSON.parse(String(enviar.mock.calls[3][1].body))).toEqual({
      estadoEsperado: "EnVerificacion", motivo: "Cambié de universidad",
    });
  });

  it("informa que comenzó la evaluación y oculta el retiro", async () => {
    const datos = { id: "post", estado: "EnEvaluacion", estadoVisible: "En evaluación", cierre: detalle.cierre };
    vi.stubGlobal("fetch", vi.fn().mockResolvedValueOnce(Response.json(datos)));
    render(<ContextoDeSesion.Provider value={postulante}><DetalleDePostulacion id="post" /></ContextoDeSesion.Provider>);
    expect(await screen.findByText(/la evaluación ya comenzó/i)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Retirar postulación" })).not.toBeInTheDocument();
  });

  it("muestra el motivo y el documento faltante de una postulación no elegible", async () => {
    const enviar = vi.fn().mockResolvedValueOnce(Response.json({
      id: "existente", estado: "NoElegible", estadoVisible: "No elegible",
      cierre: detalle.cierre, admiteEnvio: false, obligatorios: { cargados: 1, total: 1 }, documentos: [],
      motivoNoElegible: { motivo: "Documentación incompleta", documentos: ["ConstanciaAcademica"] },
    }));
    vi.stubGlobal("fetch", enviar);
    render(<ContextoDeSesion.Provider value={postulante}><DetalleDePostulacion id="existente" /></ContextoDeSesion.Provider>);

    const aviso = await screen.findByRole("alert");
    expect(aviso).toHaveTextContent("Documentación incompleta");
    expect(aviso).toHaveTextContent("Constancia de inscripción o admisión");
    expect(screen.getByText("No elegible")).toBeInTheDocument();
  });

  it("registra el perfil con los catálogos de HU-01 y mantiene la ruta de regreso", async () => {
    let perfil: Record<string, unknown> | undefined;
    const enviar = vi.fn(async (ruta: string, solicitud: RequestInit) => {
      if (ruta.endsWith("/perfil") && solicitud.method === "GET") return perfil ? Response.json(perfil) : Response.json({ codigo: "Perfil.NoEncontrado" }, { status: 404 });
      if (ruta.endsWith("/periodo-actual")) return Response.json({ codigo: "2026-2" });
      if (ruta.endsWith("/universidades")) return Response.json([{ id: "universidad", nombre: "UCAB" }]);
      if (ruta.endsWith("/carreras")) return Response.json([{ id: "carrera", nombre: "Informática" }]);
      if (ruta.endsWith("/perfil") && solicitud.method === "POST") {
        perfil = { ...JSON.parse(String(solicitud.body)), id: "perfil", periodoAcademico: "2026-2" };
        return Response.json({ id: "perfil" }, { status: 201 });
      }
      throw new Error(`Ruta inesperada ${ruta}`);
    });
    vi.stubGlobal("fetch", enviar);
    render(<ContextoDeSesion.Provider value={postulante}><RegistroDePerfil volver="/convocatorias/ciclo" /></ContextoDeSesion.Provider>);
    const usuario = userEvent.setup();

    await screen.findByRole("option", { name: "UCAB" });
    await usuario.selectOptions(screen.getByLabelText("Universidad"), "universidad");
    await screen.findByRole("option", { name: "Informática" });
    await usuario.selectOptions(screen.getByLabelText("Carrera"), "carrera");
    await usuario.type(screen.getByLabelText("Número de identificación"), "12345678");
    await usuario.type(screen.getByLabelText("Correo"), "postulante@example.test");
    await usuario.type(screen.getByLabelText("Teléfono"), "04121234567");
    await usuario.type(screen.getByLabelText("Dirección"), "Caracas");
    await usuario.type(screen.getByLabelText("Ingreso familiar"), "100");
    await usuario.type(screen.getByLabelText("Integrantes del hogar"), "2");
    await usuario.click(screen.getByRole("button", { name: "Guardar perfil" }));

    expect(await screen.findByText(/Tu perfil está registrado\. Ya puedes/)).toBeInTheDocument();
    expect(await screen.findByRole("button", { name: "Guardar cambios" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Volver a la convocatoria" })).toHaveAttribute("href", "/convocatorias/ciclo");
    const solicitud = enviar.mock.calls.find(([, opciones]) => opciones.method === "POST")?.[1];
    expect(JSON.parse(String(solicitud?.body))).toMatchObject({ carreraId: "carrera", universidadId: "universidad", integrantes: 2 });
  });
});
