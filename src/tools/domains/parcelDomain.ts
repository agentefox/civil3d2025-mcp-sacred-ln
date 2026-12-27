import { z } from "zod";
import { withApplicationConnection } from "../../utils/ConnectionManager.js";
import type { DomainToolDefinition } from "../domainRuntime.js";

const GenericParcelResponseSchema = z.object({}).passthrough();

const ParcelSiteSchema = z.object({
  name: z.string().optional(),
  handle: z.string().optional(),
  parcelCount: z.number().optional(),
}).passthrough();

const ParcelSitesResponseSchema = z.object({
  sites: z.array(ParcelSiteSchema),
});

const ParcelSummarySchema = z.object({
  name: z.string(),
  handle: z.string(),
  number: z.number(),
  area: z.number(),
  perimeter: z.number(),
  style: z.string(),
});

const ParcelListResponseSchema = z.object({
  siteName: z.string(),
  parcels: z.array(ParcelSummarySchema),
  units: z.object({
    area: z.string(),
    length: z.string(),
  }),
});

const ParcelDetailResponseSchema = z.object({
  siteName: z.string().optional(),
  name: z.string().optional(),
  handle: z.string().optional(),
  number: z.number().optional(),
  area: z.number().optional(),
  perimeter: z.number().optional(),
  style: z.string().optional(),
}).passthrough();

const canonicalParcelInputShape = {
  action: z.enum([
    "list_sites",
    "list",
    "get",
    "create",
    "edit",
    "lot_line_adjust",
    "report",
    "inverse",
    "from_objects",
    "linework_check",
    "renumber",
    "segment_labels",
    "labels_declutter",
  ]),
  lineLabelStyle: z.string().optional().describe("from_objects: estilo de etiqueta de segmentos rectos (p. ej. Bearing over Distance); activa las etiquetas automaticas"),
  curveLabelStyle: z.string().optional().describe("from_objects: estilo de etiqueta de curvas (p. ej. Delta over Length and Radius)"),
  labelSegments: z.boolean().optional().describe("from_objects: etiquetar cada tramo (por defecto si se indica lineLabelStyle o curveLabelStyle)"),
  renumber: z.enum(["clockwise", "counterclockwise", "north_south"]).optional().describe("from_objects: renumerar desde 1 al terminar"),
  fix: z.boolean().optional().describe("linework_check: recortar sobresalidos, prolongar huecos y quitar vertices duplicados"),
  order: z.enum(["clockwise", "counterclockwise", "north_south"]).optional().describe("renumber: sentido (por defecto horario desde la parcela mas al norte)"),
  start: z.string().optional().describe("renumber: nombre o numero de la parcela que sera la primera"),
  startNumber: z.number().int().optional().describe("renumber: numero inicial (por defecto 1)"),
  sequence: z.array(z.string()).optional().describe("renumber: orden explicito (nombres, numeros o handles); el resto sigue despues"),
  useCommand: z.boolean().optional().describe("segment_labels: segmentos cerrados con _AddParcelSegmentLabels (por defecto true)"),
  lineStyle: z.string().optional().describe("segment_labels: estilo de linea"),
  curveStyle: z.string().optional().describe("segment_labels: estilo de curva"),
  replace: z.boolean().optional().describe("segment_labels: borrar antes las etiquetas existentes de esos segmentos"),
  annotationScale: z.string().optional().describe("labels_declutter: escala de anotacion, p. ej. 1:500"),
  step: z.number().optional().describe("labels_declutter: paso del desplazamiento (m, por defecto 6)"),
  maxOffset: z.number().optional().describe("labels_declutter: desplazamiento maximo (m, por defecto 60)"),
  types: z.array(z.enum(["parcel_segment", "general_segment"])).optional().describe("labels_declutter: tipos de etiqueta"),
  handles: z.array(z.string()).optional().describe("from_objects: handles de lineas/arcos/polilineas (por defecto todas las del modelo)"),
  layer: z.string().optional().describe("from_objects: tomar solo los objetos de esta capa"),
  eraseExisting: z.boolean().optional().describe("from_objects: borrar los objetos originales (Erase existing entities); por defecto false"),
  handle: z.string().optional().describe("Handle de la parcela (inverse)"),
  counterclockwise: z.boolean().optional().describe("inverse: recorrer en sentido antihorario"),
  startIndex: z.number().int().optional().describe("inverse: vertice de inicio (0 = punto de inicio por defecto)"),
  segments: z.number().int().optional().describe("inverse: cuantos segmentos devolver (por defecto todos)"),
  siteName: z.string().optional(),
  parcelName: z.string().optional(),
  name: z.string().optional(),
  sourceHandle: z.string().optional(),
  points: z.array(z.array(z.number()).length(2)).optional(),
  style: z.string().optional(),
  areaLabelStyle: z.string().optional(),
  newName: z.string().optional(),
  description: z.string().optional(),
  targetAreaSqFt: z.number().optional(),
  lotLineHandle: z.string().optional(),
  tolerance: z.number().optional(),
  parcelNames: z.array(z.string()).optional(),
  outputPath: z.string().optional(),
  overwrite: z.boolean().optional(),
  includeCoordinates: z.boolean().optional(),
  units: z.enum(["sqft", "acres", "sqm", "ha"]).optional(),
};

const ParcelListSitesArgsSchema = z.object({
  action: z.literal("list_sites"),
});

const ParcelListArgsSchema = z.object({
  action: z.literal("list"),
  siteName: z.string(),
});

const ParcelGetArgsSchema = z.object({
  action: z.literal("get"),
  siteName: z.string(),
  parcelName: z.string(),
});

const ParcelCreateArgsSchema = z.object({
  action: z.literal("create"),
  siteName: z.string(),
  name: z.string().optional(),
  sourceHandle: z.string().optional(),
  points: z.array(z.array(z.number()).length(2)).min(3).optional(),
  style: z.string().optional(),
  areaLabelStyle: z.string().optional(),
});

const ParcelEditArgsSchema = z.object({
  action: z.literal("edit"),
  siteName: z.string(),
  parcelName: z.string(),
  newName: z.string().optional(),
  style: z.string().optional(),
  areaLabelStyle: z.string().optional(),
  description: z.string().optional(),
});

const ParcelLotLineAdjustArgsSchema = z.object({
  action: z.literal("lot_line_adjust"),
  siteName: z.string(),
  parcelName: z.string(),
  targetAreaSqFt: z.number().positive(),
  lotLineHandle: z.string().optional(),
  tolerance: z.number().positive().optional(),
});

const ParcelReportArgsSchema = z.object({
  action: z.literal("report"),
  siteName: z.string(),
  parcelNames: z.array(z.string()).optional(),
  outputPath: z.string().optional(),
  overwrite: z.boolean().optional(),
  includeCoordinates: z.boolean().optional(),
  units: z.enum(["sqft", "acres", "sqm", "ha"]).optional(),
});

const ParcelInverseArgsSchema = z.object({
  action: z.literal("inverse"),
  siteName: z.string().optional(),
  parcelName: z.string().optional(),
  handle: z.string().optional(),
  counterclockwise: z.boolean().optional(),
  startIndex: z.number().int().optional(),
  segments: z.number().int().optional(),
});

const ParcelFromObjectsArgsSchema = z.object({
  action: z.literal("from_objects"),
  siteName: z.string().optional(),
  handles: z.array(z.string()).optional(),
  layer: z.string().optional(),
  eraseExisting: z.boolean().optional(),
  style: z.string().optional(),
  areaLabelStyle: z.string().optional(),
  lineLabelStyle: z.string().optional(),
  curveLabelStyle: z.string().optional(),
  labelSegments: z.boolean().optional(),
  renumber: z.enum(["clockwise", "counterclockwise", "north_south"]).optional(),
});

const ParcelLineworkCheckArgsSchema = z.object({ action: z.literal("linework_check"), layer: z.string().min(1), fix: z.boolean().optional(), tolerance: z.number().optional() });
const ParcelRenumberArgsSchema = z.object({ action: z.literal("renumber"), siteName: z.string().optional(), order: z.enum(["clockwise", "counterclockwise", "north_south"]).optional(), start: z.string().optional(), startNumber: z.number().int().optional(), sequence: z.array(z.string()).optional() });
const ParcelSegmentLabelsArgsSchema = z.object({ action: z.literal("segment_labels"), handles: z.array(z.string()).optional(), lineStyle: z.string().optional(), curveStyle: z.string().optional(), replace: z.boolean().optional(), useCommand: z.boolean().optional() });
const ParcelLabelsDeclutterArgsSchema = z.object({ action: z.literal("labels_declutter"), annotationScale: z.string().optional(), step: z.number().optional(), maxOffset: z.number().optional(), types: z.array(z.enum(["parcel_segment", "general_segment"])).optional() });

export const PARCEL_DOMAIN_DEFINITION: DomainToolDefinition = {
  domain: "parcel",
  actions: {
    from_objects: {
      action: "from_objects",
      inputSchema: ParcelFromObjectsArgsSchema,
      responseSchema: GenericParcelResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["parcelsFromObjects"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("parcelsFromObjects", {
          siteName: args.siteName ?? null,
          handles: args.handles ?? null,
          layer: args.layer ?? null,
          eraseExisting: args.eraseExisting ?? false,
          style: args.style ?? null,
          areaLabelStyle: args.areaLabelStyle ?? null,
          lineLabelStyle: args.lineLabelStyle ?? null,
          curveLabelStyle: args.curveLabelStyle ?? null,
          labelSegments: args.labelSegments ?? null,
          renumber: args.renumber ?? null,
        }),
      ),
    },
    linework_check: {
      action: "linework_check",
      inputSchema: ParcelLineworkCheckArgsSchema,
      responseSchema: GenericParcelResponseSchema,
      capabilities: ["query", "edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["lineworkCheck"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("lineworkCheck", { layer: args.layer, fix: args.fix ?? false, tolerance: args.tolerance ?? null }),
      ),
    },
    renumber: {
      action: "renumber",
      inputSchema: ParcelRenumberArgsSchema,
      responseSchema: GenericParcelResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["parcelRenumber"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("parcelRenumber", { siteName: args.siteName ?? null, order: args.order ?? "clockwise", start: args.start ?? null, startNumber: args.startNumber ?? 1, sequence: args.sequence ?? [] }),
      ),
    },
    segment_labels: {
      action: "segment_labels",
      inputSchema: ParcelSegmentLabelsArgsSchema,
      responseSchema: GenericParcelResponseSchema,
      capabilities: ["create", "edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["parcelSegmentLabels"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("parcelSegmentLabels", { handles: args.handles ?? [], lineStyle: args.lineStyle ?? null, curveStyle: args.curveStyle ?? null, replace: args.replace ?? false, useCommand: args.useCommand ?? true }),
      ),
    },
    labels_declutter: {
      action: "labels_declutter",
      inputSchema: ParcelLabelsDeclutterArgsSchema,
      responseSchema: GenericParcelResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["labelsDeclutter"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("labelsDeclutter", { annotationScale: args.annotationScale ?? null, step: args.step ?? null, maxOffset: args.maxOffset ?? null, types: args.types ?? [] }),
      ),
    },
    inverse: {
      action: "inverse",
      inputSchema: ParcelInverseArgsSchema,
      responseSchema: GenericParcelResponseSchema,
      capabilities: ["query", "inspect", "analyze"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["parcelInverse"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("parcelInverse", {
          siteName: args.siteName,
          parcelName: args.parcelName,
          handle: args.handle,
          counterclockwise: args.counterclockwise ?? false,
          startIndex: args.startIndex ?? 0,
          segments: args.segments,
        }),
      ),
    },
    list_sites: {
      action: "list_sites",
      inputSchema: ParcelListSitesArgsSchema,
      responseSchema: ParcelSitesResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["listParcelSites"],
      execute: async () => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("listParcelSites", {}),
      ),
    },
    list: {
      action: "list",
      inputSchema: ParcelListArgsSchema,
      responseSchema: ParcelListResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["listParcels"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("listParcels", { siteName: args.siteName }),
      ),
    },
    get: {
      action: "get",
      inputSchema: ParcelGetArgsSchema,
      responseSchema: ParcelDetailResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["getParcel"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("getParcel", {
          siteName: args.siteName,
          parcelName: args.parcelName,
        }),
      ),
    },
    create: {
      action: "create",
      inputSchema: ParcelCreateArgsSchema,
      responseSchema: GenericParcelResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createParcel"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("createParcel", {
          siteName: args.siteName,
          name: args.name ?? null,
          sourceHandle: args.sourceHandle ?? null,
          points: args.points ?? null,
          style: args.style ?? null,
          areaLabelStyle: args.areaLabelStyle ?? null,
        }),
      ),
    },
    edit: {
      action: "edit",
      inputSchema: ParcelEditArgsSchema,
      responseSchema: GenericParcelResponseSchema,
      capabilities: ["edit", "manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["editParcel"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("editParcel", {
          siteName: args.siteName,
          parcelName: args.parcelName,
          newName: args.newName ?? null,
          style: args.style ?? null,
          areaLabelStyle: args.areaLabelStyle ?? null,
          description: args.description ?? null,
        }),
      ),
    },
    lot_line_adjust: {
      action: "lot_line_adjust",
      inputSchema: ParcelLotLineAdjustArgsSchema,
      responseSchema: GenericParcelResponseSchema,
      capabilities: ["edit", "analyze"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["adjustParcelLotLine"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("adjustParcelLotLine", {
          siteName: args.siteName,
          parcelName: args.parcelName,
          targetAreaSqFt: args.targetAreaSqFt,
          lotLineHandle: args.lotLineHandle ?? null,
          tolerance: args.tolerance ?? 1.0,
        }),
      ),
    },
    report: {
      action: "report",
      inputSchema: ParcelReportArgsSchema,
      responseSchema: GenericParcelResponseSchema,
      capabilities: ["query", "analyze", "generate"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["reportParcels"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("reportParcels", {
          siteName: args.siteName,
          parcelNames: args.parcelNames ?? null,
          outputPath: args.outputPath ?? null,
          overwrite: args.overwrite ?? false,
          includeCoordinates: args.includeCoordinates ?? false,
          units: args.units ?? "sqft",
        }),
      ),
    },
  },
  exposures: [
    {
      toolName: "civil3d_parcel",
      displayName: "Civil 3D Parcel",
      description: "Parcelas y emplazamientos. inverse: tabla Analysis (curso, norte, este, longitud). from_objects: Create Parcel from Objects (handles o layer; crea el site; aplica style, areaLabelStyle, etiquetas de segmentos y renumber). linework_check: huecos, sobresalidos y duplicados (fix=true repara). renumber: horario desde la mas al norte, o sequence explicita. segment_labels: etiqueta cada tramo (segmentos cerrados por comando). labels_declutter: separa etiquetas superpuestas.",
      inputShape: canonicalParcelInputShape,
      supportedActions: ["list_sites", "list", "get", "create", "edit", "lot_line_adjust", "report", "inverse", "from_objects", "linework_check", "renumber", "segment_labels", "labels_declutter"],
      resolveAction: (rawArgs) => ({
        action: String(rawArgs.action ?? ""),
        args: rawArgs,
      }),
    },
    {
      toolName: "civil3d_parcel_create",
      displayName: "Civil 3D Parcel Create",
      description: "Creates a new Civil 3D parcel from a closed source object or a vertex list.",
      inputShape: {
        siteName: z.string(),
        name: z.string().optional(),
        sourceHandle: z.string().optional(),
        points: z.array(z.array(z.number()).length(2)).min(3).optional(),
        style: z.string().optional(),
        areaLabelStyle: z.string().optional(),
      },
      supportedActions: ["create"],
      resolveAction: (rawArgs) => ({
        action: "create",
        args: {
          action: "create",
          siteName: rawArgs.siteName,
          name: rawArgs.name,
          sourceHandle: rawArgs.sourceHandle,
          points: rawArgs.points,
          style: rawArgs.style,
          areaLabelStyle: rawArgs.areaLabelStyle,
        },
      }),
    },
    {
      toolName: "civil3d_parcel_edit",
      displayName: "Civil 3D Parcel Edit",
      description: "Edits Civil 3D parcel metadata and styles without changing geometry.",
      inputShape: {
        siteName: z.string(),
        parcelName: z.string(),
        newName: z.string().optional(),
        style: z.string().optional(),
        areaLabelStyle: z.string().optional(),
        description: z.string().optional(),
      },
      supportedActions: ["edit"],
      resolveAction: (rawArgs) => ({
        action: "edit",
        args: {
          action: "edit",
          siteName: rawArgs.siteName,
          parcelName: rawArgs.parcelName,
          newName: rawArgs.newName,
          style: rawArgs.style,
          areaLabelStyle: rawArgs.areaLabelStyle,
          description: rawArgs.description,
        },
      }),
    },
    {
      toolName: "civil3d_parcel_lot_line_adjust",
      displayName: "Civil 3D Parcel Lot Line Adjust",
      description: "Adjusts a parcel lot line until a target area is reached within tolerance.",
      inputShape: {
        siteName: z.string(),
        parcelName: z.string(),
        targetAreaSqFt: z.number().positive(),
        lotLineHandle: z.string().optional(),
        tolerance: z.number().positive().optional(),
      },
      supportedActions: ["lot_line_adjust"],
      resolveAction: (rawArgs) => ({
        action: "lot_line_adjust",
        args: {
          action: "lot_line_adjust",
          siteName: rawArgs.siteName,
          parcelName: rawArgs.parcelName,
          targetAreaSqFt: rawArgs.targetAreaSqFt,
          lotLineHandle: rawArgs.lotLineHandle,
          tolerance: rawArgs.tolerance,
        },
      }),
    },
    {
      toolName: "civil3d_parcel_report",
      displayName: "Civil 3D Parcel Report",
      description: "Generates a parcel area and dimension report for one or more parcels in a site.",
      inputShape: {
        siteName: z.string(),
        parcelNames: z.array(z.string()).optional(),
        outputPath: z.string().optional(),
        overwrite: z.boolean().optional(),
        includeCoordinates: z.boolean().optional(),
        units: z.enum(["sqft", "acres", "sqm", "ha"]).optional(),
      },
      supportedActions: ["report"],
      resolveAction: (rawArgs) => ({
        action: "report",
        args: {
          action: "report",
          siteName: rawArgs.siteName,
          parcelNames: rawArgs.parcelNames,
          outputPath: rawArgs.outputPath,
          overwrite: rawArgs.overwrite,
          includeCoordinates: rawArgs.includeCoordinates,
          units: rawArgs.units,
        },
      }),
    },
  ],
};
