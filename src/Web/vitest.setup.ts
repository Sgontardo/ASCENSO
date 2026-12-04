import "@testing-library/jest-dom/vitest";
import { cleanup } from "@testing-library/react";
import { afterEach } from "vitest";

// React Testing Library no registra la limpieza automática sin globals de Vitest.
afterEach(() => cleanup());
