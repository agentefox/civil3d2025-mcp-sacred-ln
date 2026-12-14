import { z } from "zod";
import * as fs from "fs";
import * as path from "path";
import { spawn } from "child_process";
import type { DomainToolDefinition } from "../domainRuntime.js";
import { buildPkt, readPkt, validateSpec, type SacSpec, type SacStep } from "../../utils/sacPackage.js";

// civil3d_sac (v1.8.0): crea y lee plantillas de Subassembly Composer (.pkt) sin usar la interfaz.
// Ing. Leonard Natividad.

const ValueSchema = z.union([z.number(), z.string()]);
const StepSchema = z.discriminatedUnion("type", [
  z.object({
    type: z.literal("point"),
    number: z.string().min(1),
    geometry: z.string().optional(),
    deltaX: ValueSchema.optional(),
    deltaY: ValueSchema.optional(),
    from: z.string().optional(),
    args: z.record(ValueSchema).optional(),
  }),
  z.object({ type: z.literal("link"), number: z.string().min(1), start: z.string().min(1), end: z.string().min(1) }),
]);

const BuildArgs = z.object({
  action: z.literal("build"),
  path: z.string().min(1),
  name: z.string().min(1),
  description: z.string().optional(),
  version: z.string().optional(),
  steps: z.array(StepSchema),
  overwrite: z.boolean().optional(),
  open: z.boolean().optional(),
});
const AddArgs = z.object({ action: z.literal("add"), path: z.string().min(1), steps: z.array(StepSchema).min(1), open: z.boolean().optional() });
const GetArgs = z.object({ action: z.literal("get"), path: z.string().min(1) });
const OpenArgs = z.object({ action: z.literal("open"), path: z.string().min(1) });

const COMPOSER_EXE = [
  "C:\\Program Files\\Autodesk\\Subassembly Composer 2025\\SubassemblyComposer.exe",
  "C:\\Program Files\\Autodesk\\Subassembly Composer 2026\\SubassemblyComposer.exe",
  "C:\\Program Files\\Autodesk\\Subassembly Composer 2024\\SubassemblyComposer.exe",
];

function openInComposer(file: string): string {
  const exe = COMPOSER_EXE.find((p) => fs.existsSync(p));
  if (!exe) throw new Error("No se encontro SubassemblyComposer.exe en Program Files\\Autodesk");
  const child = spawn(exe, [file], { detached: true, stdio: "ignore" });
  child.unref();
  return exe;
}

function summary(steps: SacStep[]) {
  return steps.map((s) => s.type === "point"
    ? `${s.number}: punto ${s.geometry ?? "DeltaXAndDeltaY"}${s.from ? ` desde ${s.from}` : ""}`
    : `${s.number}: link ${s.start} -> ${s.end}`);
}

function writeSpec(file: string, spec: SacSpec, overwrite: boolean) {
  const errors = validateSpec(spec).filter((e) => !e.startsWith("Aviso"));
  if (errors.length) throw new Error("Plantilla invalida: " + errors.join("; "));
  if (fs.existsSync(file) && !overwrite) throw new Error(`Ya existe ${file} (use overwrite=true)`);
  fs.mkdirSync(path.dirname(file), { recursive: true });
  const buf = buildPkt(spec);
  fs.writeFileSync(file, buf);
  const back = readPkt(fs.readFileSync(file)); // relectura de control
  return { path: file, bytes: buf.length, name: back.name, steps: summary(back.steps), warnings: back.warnings };
}

const Generic = z.object({}).passthrough();

export const SAC_DOMAIN_DEFINITION: DomainToolDefinition = {
  domain: "sac",
  actions: {
    build: {
      action: "build", inputSchema: BuildArgs, responseSchema: Generic, capabilities: ["create"],
      requiresActiveDrawing: false, safeForRetry: true, pluginMethods: [],
      execute: async (args) => {
        const a = args as z.infer<typeof BuildArgs>;
        const r: Record<string, unknown> = writeSpec(a.path, { name: a.name, description: a.description, version: a.version, steps: a.steps }, a.overwrite ?? false);
        if (a.open) r.openedWith = openInComposer(a.path);
        return r;
      },
    },
    add: {
      action: "add", inputSchema: AddArgs, responseSchema: Generic, capabilities: ["edit"],
      requiresActiveDrawing: false, safeForRetry: false, pluginMethods: [],
      execute: async (args) => {
        const a = args as z.infer<typeof AddArgs>;
        const cur = readPkt(fs.readFileSync(a.path));
        if (cur.otherActivities.length) {
          throw new Error(`El .pkt tiene elementos que esta herramienta aun no reescribe (${cur.otherActivities.join(", ")}): agregarlos en Composer`);
        }
        const r: Record<string, unknown> = writeSpec(a.path, { name: cur.name ?? "Subassembly1", version: cur.version, steps: [...cur.steps, ...a.steps] }, true);
        if (a.open) r.openedWith = openInComposer(a.path);
        return r;
      },
    },
    get: {
      action: "get", inputSchema: GetArgs, responseSchema: Generic, capabilities: ["query"],
      requiresActiveDrawing: false, safeForRetry: true, pluginMethods: [],
      execute: async (args) => {
        const a = args as z.infer<typeof GetArgs>;
        const r = readPkt(fs.readFileSync(a.path));
        return { ...r, summary: summary(r.steps) };
      },
    },
    open: {
      action: "open", inputSchema: OpenArgs, responseSchema: Generic, capabilities: ["manage"],
      requiresActiveDrawing: false, safeForRetry: true, pluginMethods: [],
      execute: async (args) => {
        const a = args as z.infer<typeof OpenArgs>;
        if (!fs.existsSync(a.path)) throw new Error(`No existe ${a.path}`);
        return { path: a.path, openedWith: openInComposer(a.path) };
      },
    },
  },
  exposures: [
    {
      toolName: "civil3d_sac",
      displayName: "Subassembly Composer",
      description: "Creates and reads Subassembly Composer templates (.pkt) without the UI. build writes a whole .pkt in one call from steps: point {number, geometry (default DeltaXAndDeltaY), deltaX, deltaY, from, args} and link {number, start, end}; add appends steps; get lists points/links and checks references; open launches Composer with the file (for screenshots).",
      inputShape: {
        action: z.enum(["build", "add", "get", "open"]),
        path: z.string().describe("Ruta del .pkt"),
        name: z.string().optional().describe("build: nombre del subensamblaje"),
        description: z.string().optional(),
        version: z.string().optional().describe("build: Major.Minor (por defecto 0.1)"),
        steps: z.array(StepSchema).optional().describe("build/add: pasos en orden del flujo"),
        overwrite: z.boolean().optional(),
        open: z.boolean().optional().describe("build/add: abrir en Composer al terminar"),
      },
      supportedActions: ["build", "add", "get", "open"],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
