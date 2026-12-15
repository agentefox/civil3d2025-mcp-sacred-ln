import { z } from "zod";
import * as fs from "fs";
import * as path from "path";
import { spawn } from "child_process";
import type { DomainToolDefinition } from "../domainRuntime.js";
import { buildPkt, readPkt, validateSpec, type SacSpec, type SacStep, type SacInput, type SacTarget } from "../../utils/sacPackage.js";

// civil3d_sac (v1.8.0, v1.9.0 puntos auxiliares, objetivos y parametros): crea y lee plantillas de Subassembly Composer (.pkt) sin usar la interfaz.
// Ing. Leonard Natividad.

const ValueSchema = z.union([z.number(), z.string()]);
const ArgSchema = z.union([z.number(), z.string(), z.boolean()]);
const pointShape = (t: "point" | "auxpoint") => z.object({
  type: z.literal(t),
  number: z.string().min(1),
  geometry: z.string().optional().describe("DeltaXAndDeltaY (defecto) o SlopeToSurface"),
  deltaX: ValueSchema.optional(),
  deltaY: ValueSchema.optional(),
  from: z.string().optional(),
  slope: ValueSchema.optional().describe("SlopeToSurface: -0.1 o \"-10%\""),
  surface: z.string().optional().describe("SlopeToSurface: objetivo de targets"),
  reverse: z.boolean().optional(),
  link: z.union([z.string(), z.literal(false)]).optional().describe("Add Link to From Point: nombre o false"),
  args: z.record(ArgSchema).optional(),
});
const InputSchema = z.object({
  name: z.string().min(1), type: z.literal("double").optional(), default: z.number().optional(),
  displayName: z.string().optional(), description: z.string().optional(),
});
const TargetSchema = z.object({ name: z.string().min(1), type: z.literal("surface").optional() });
const StepSchema = z.discriminatedUnion("type", [
  pointShape("point"),
  pointShape("auxpoint"),
  z.object({ type: z.literal("link"), number: z.string().min(1), start: z.string().min(1), end: z.string().min(1) }),
]);

const BuildArgs = z.object({
  action: z.literal("build"),
  path: z.string().min(1),
  name: z.string().min(1),
  description: z.string().optional(),
  version: z.string().optional(),
  inputs: z.array(InputSchema).optional(),
  targets: z.array(TargetSchema).optional(),
  steps: z.array(StepSchema).default([]),
  overwrite: z.boolean().optional(),
  open: z.boolean().optional(),
});
const AddArgs = z.object({
  action: z.literal("add"), path: z.string().min(1),
  inputs: z.array(InputSchema).optional(), targets: z.array(TargetSchema).optional(),
  steps: z.array(StepSchema).default([]), open: z.boolean().optional(),
});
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

function summary(steps: SacStep[], inputs: SacInput[] = [], targets: SacTarget[] = []) {
  return [
    ...inputs.map((p) => `${p.name}: parametro Double Input, default ${p.default ?? 0}`),
    ...targets.map((t) => `${t.name}: objetivo Surface`),
    ...steps.map((s) => {
      if (s.type === "link") return `${s.number}: link ${s.start} -> ${s.end}`;
      const kind = s.type === "auxpoint" ? "punto auxiliar" : "punto";
      const g = s.geometry ?? "DeltaXAndDeltaY";
      const extra = g === "SlopeToSurface" && s.slope !== undefined ? ` ${(Number(s.slope) * 100).toFixed(2)}% a ${s.surface}` : "";
      return `${s.number}: ${kind} ${g}${s.from ? ` desde ${s.from}` : ""}${extra}${s.link ? ` (link ${s.link})` : ""}`;
    }),
  ];
}

function writeSpec(file: string, spec: SacSpec, overwrite: boolean) {
  const errors = validateSpec(spec).filter((e) => !e.startsWith("Aviso"));
  if (errors.length) throw new Error("Plantilla invalida: " + errors.join("; "));
  if (fs.existsSync(file) && !overwrite) throw new Error(`Ya existe ${file} (use overwrite=true)`);
  fs.mkdirSync(path.dirname(file), { recursive: true });
  const buf = buildPkt(spec);
  fs.writeFileSync(file, buf);
  const back = readPkt(fs.readFileSync(file)); // relectura de control
  return { path: file, bytes: buf.length, name: back.name, summary: summary(back.steps, back.inputs, back.targets), warnings: back.warnings };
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
        const r: Record<string, unknown> = writeSpec(a.path, { name: a.name, description: a.description, version: a.version, inputs: a.inputs, targets: a.targets, steps: a.steps as SacStep[] }, a.overwrite ?? false);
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
        if (!a.steps.length && !a.inputs?.length && !a.targets?.length) throw new Error("add: indique steps, inputs o targets");
        const r: Record<string, unknown> = writeSpec(a.path, {
          name: cur.name ?? "Subassembly1", version: cur.version,
          inputs: [...cur.inputs, ...(a.inputs ?? [])], targets: [...cur.targets, ...(a.targets ?? [])],
          steps: [...cur.steps, ...(a.steps as SacStep[])],
        }, true);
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
        return { ...r, summary: summary(r.steps, r.inputs, r.targets) };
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
      description: "Creates and reads Subassembly Composer templates (.pkt) without the UI. build writes a whole .pkt in one call: inputs [{name, default}] (Input/Output Parameters, Double Input), targets [{name}] (Target Parameters, Surface), steps: point or auxpoint {number, geometry DeltaXAndDeltaY (deltaX, deltaY) or SlopeToSurface (slope -0.1 or -10%, surface), from, link} and link {number, start, end}; add appends inputs/targets/steps; get lists parameters, points and links and checks references; open launches Composer with the file (for screenshots).",
      inputShape: {
        action: z.enum(["build", "add", "get", "open"]),
        path: z.string().describe("Ruta del .pkt"),
        name: z.string().optional().describe("build: nombre del subensamblaje"),
        description: z.string().optional(),
        version: z.string().optional().describe("build: Major.Minor (por defecto 0.1)"),
        inputs: z.array(InputSchema).optional().describe("build/add: parametros de entrada Double"),
        targets: z.array(TargetSchema).optional().describe("build/add: objetivos de superficie"),
        steps: z.array(StepSchema).optional().describe("build/add: pasos en orden del flujo"),
        overwrite: z.boolean().optional(),
        open: z.boolean().optional().describe("build/add: abrir en Composer al terminar"),
      },
      supportedActions: ["build", "add", "get", "open"],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
