import { z } from "zod";
import { withApplicationConnection } from "../../utils/ConnectionManager.js";
import type { DomainToolDefinition } from "../domainRuntime.js";

const Point3DSchema = z.object({
  x: z.number(),
  y: z.number(),
  z: z.number().optional().default(0),
});

const FeatureLineSummarySchema = z.object({
  name: z.string().optional(),
  handle: z.string().optional(),
  layer: z.string().optional(),
  style: z.string().nullable().optional(),
}).passthrough();

const FeatureLineListResponseSchema = z.object({
  featureLines: z.array(FeatureLineSummarySchema),
});

const FeatureLineDetailResponseSchema = z.object({
  name: z.string(),
  handle: z.string(),
  layer: z.string(),
  style: z.string().nullable(),
  length: z.number(),
  vertexCount: z.number(),
  vertices: z.array(Point3DSchema),
  minElevation: z.number(),
  maxElevation: z.number(),
  units: z.string(),
});

const GenericGradingResponseSchema = z.object({}).passthrough();

const canonicalGradingInputShape = {
  action: z.enum([
    "group_list",
    "group_get",
    "group_create",
    "group_delete",
    "group_volume",
    "group_surface_create",
    "list",
    "get",
    "create",
    "delete",
    "criteria_list",
    "feature_line_list",
    "feature_line_get",
    "feature_line_export_as_polyline",
    "feature_line_create",
    "site_list",
    "site_create",
    "feature_line_from_object",
    "feature_line_insert_pi",
    "feature_line_insert_midpoints",
    "feature_line_set_elevations",
    "feature_line_segments",
    "feature_line_label_segments",
    "feature_line_offset_pis",
  ]),
  name: z.string().optional(),
  pis: z.array(z.number().int()).optional().describe("feature_line_offset_pis: indices de PI (por defecto los impares = los insertados en puntos medios)"),
  offset: z.number().optional().describe("feature_line_offset_pis: desplazamiento perpendicular (m)"),
  mode: z.enum(["straight_sides", "segments", "all"]).optional().describe("feature_line_label_segments: straight_sides = una etiqueta al centro de cada lado recto"),
  segments: z.array(z.number().int()).optional().describe("Indices de segmento (feature_line_label_segments con mode=segments)"),
  lineStyle: z.string().optional().describe("Estilo de etiqueta de linea, p. ej. 'Grade over Distance'"),
  curveStyle: z.string().optional().describe("Estilo de etiqueta de curva"),
  elevations: z.array(z.number()).optional().describe("Cotas para los PI nuevos (uno por segmento en feature_line_insert_midpoints)"),
  updates: z.array(z.object({ index: z.number().int().optional(), x: z.number().optional(), y: z.number().optional(), elevation: z.number() })).optional().describe("Cambios de cota por indice o por x,y (feature_line_set_elevations)"),
  siteName: z.string().optional().describe("Emplazamiento (Site) destino"),
  displayMode: z.enum(["UseElevation", "FlattenToElevation"]).optional().describe("Site Display Mode"),
  siteElevation: z.number().optional(),
  nextAutoCounterParcel: z.number().int().optional(),
  nextManualCounterParcel: z.number().int().optional(),
  sourceHandle: z.string().optional().describe("Handle de la polilinea/linea/arco a convertir"),
  eraseSource: z.boolean().optional(),
  styleName: z.string().optional(),
  description: z.string().optional(),
  useProjection: z.boolean().optional(),
  surfaceName: z.string().optional(),
  groupName: z.string().optional(),
  handle: z.string().optional(),
  featureLineName: z.string().optional(),
  criteriaName: z.string().optional(),
  side: z.enum(["left", "right", "both", "outside", "inside"]).optional().describe("feature_line_offset_pis: outside (por defecto), inside, left o right"),
  targetLayer: z.string().optional(),
  points: z.array(Point3DSchema).optional(),
  layer: z.string().optional(),
};

const GradingGroupListArgsSchema = z.object({
  action: z.literal("group_list"),
});

const GradingGroupGetArgsSchema = z.object({
  action: z.literal("group_get"),
  name: z.string(),
});

const GradingGroupCreateArgsSchema = z.object({
  action: z.literal("group_create"),
  name: z.string(),
  description: z.string().optional(),
  useProjection: z.boolean().optional(),
});

const GradingGroupDeleteArgsSchema = z.object({
  action: z.literal("group_delete"),
  name: z.string(),
});

const GradingGroupVolumeArgsSchema = z.object({
  action: z.literal("group_volume"),
  name: z.string(),
});

const GradingGroupSurfaceCreateArgsSchema = z.object({
  action: z.literal("group_surface_create"),
  name: z.string(),
  surfaceName: z.string().optional(),
});

const GradingListArgsSchema = z.object({
  action: z.literal("list"),
  groupName: z.string(),
});

const GradingGetArgsSchema = z.object({
  action: z.literal("get"),
  groupName: z.string(),
  handle: z.string(),
});

const GradingCreateArgsSchema = z.object({
  action: z.literal("create"),
  groupName: z.string(),
  featureLineName: z.string(),
  criteriaName: z.string().optional(),
  side: z.enum(["left", "right", "both"]).optional(),
});

const GradingDeleteArgsSchema = z.object({
  action: z.literal("delete"),
  groupName: z.string(),
  handle: z.string(),
});

const GradingCriteriaListArgsSchema = z.object({
  action: z.literal("criteria_list"),
});

const FeatureLineListArgsSchema = z.object({
  action: z.literal("feature_line_list"),
});

const FeatureLineGetArgsSchema = z.object({
  action: z.literal("feature_line_get"),
  name: z.string(),
});

const FeatureLineExportArgsSchema = z.object({
  action: z.literal("feature_line_export_as_polyline"),
  name: z.string(),
  targetLayer: z.string().optional(),
});

const FeatureLineCreateArgsSchema = z.object({
  action: z.literal("feature_line_create"),
  points: z.array(Point3DSchema).min(2),
  name: z.string().optional(),
  layer: z.string().optional(),
  siteName: z.string().optional(),
});

const FeatureLineInsertPiArgsSchema = z.object({
  action: z.literal("feature_line_insert_pi"),
  name: z.string(),
  points: z.array(Point3DSchema).min(1),
});

const FeatureLineInsertMidpointsArgsSchema = z.object({
  action: z.literal("feature_line_insert_midpoints"),
  name: z.string(),
  elevations: z.array(z.number()).optional(),
});

const FeatureLineSetElevationsArgsSchema = z.object({
  action: z.literal("feature_line_set_elevations"),
  name: z.string(),
  updates: z.array(z.object({
    index: z.number().int().optional(),
    x: z.number().optional(),
    y: z.number().optional(),
    elevation: z.number(),
  })).min(1),
});

const FeatureLineSegmentsArgsSchema = z.object({
  action: z.literal("feature_line_segments"),
  name: z.string().optional(),
  handle: z.string().optional(),
});

const FeatureLineLabelSegmentsArgsSchema = z.object({
  action: z.literal("feature_line_label_segments"),
  name: z.string().optional(),
  handle: z.string().optional(),
  mode: z.enum(["straight_sides", "segments", "all"]).optional(),
  segments: z.array(z.number().int()).optional(),
  lineStyle: z.string().optional(),
  curveStyle: z.string().optional(),
  layer: z.string().optional(),
});

const FeatureLineOffsetPIsArgsSchema = z.object({
  action: z.literal("feature_line_offset_pis"),
  name: z.string().optional(),
  handle: z.string().optional(),
  pis: z.array(z.number().int()).optional(),
  offset: z.number(),
  side: z.enum(["outside", "inside", "left", "right"]).optional(),
});

const SiteListArgsSchema = z.object({
  action: z.literal("site_list"),
});

const SiteCreateArgsSchema = z.object({
  action: z.literal("site_create"),
  name: z.string(),
  description: z.string().optional(),
  displayMode: z.enum(["UseElevation", "FlattenToElevation"]).optional(),
  siteElevation: z.number().optional(),
  nextAutoCounterParcel: z.number().int().optional(),
  nextManualCounterParcel: z.number().int().optional(),
});

const FeatureLineFromObjectArgsSchema = z.object({
  action: z.literal("feature_line_from_object"),
  sourceHandle: z.string(),
  siteName: z.string().optional(),
  name: z.string().optional(),
  layer: z.string().optional(),
  styleName: z.string().optional(),
  eraseSource: z.boolean().optional(),
});

export const GRADING_DOMAIN_DEFINITION: DomainToolDefinition = {
  domain: "grading",
  actions: {
    group_list: {
      action: "group_list",
      inputSchema: GradingGroupListArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["listGradingGroups"],
      execute: async () => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("listGradingGroups", {}),
      ),
    },
    group_get: {
      action: "group_get",
      inputSchema: GradingGroupGetArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["getGradingGroup"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("getGradingGroup", { name: args.name }),
      ),
    },
    group_create: {
      action: "group_create",
      inputSchema: GradingGroupCreateArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["create", "manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createGradingGroup"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("createGradingGroup", {
          name: args.name,
          description: args.description ?? "",
          useProjection: args.useProjection ?? false,
        }),
      ),
    },
    group_delete: {
      action: "group_delete",
      inputSchema: GradingGroupDeleteArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["delete", "manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["deleteGradingGroup"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("deleteGradingGroup", { name: args.name }),
      ),
    },
    group_volume: {
      action: "group_volume",
      inputSchema: GradingGroupVolumeArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["query", "analyze"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["getGradingGroupVolume"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("getGradingGroupVolume", { name: args.name }),
      ),
    },
    group_surface_create: {
      action: "group_surface_create",
      inputSchema: GradingGroupSurfaceCreateArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["create", "generate"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createSurfaceFromGradingGroup"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("createSurfaceFromGradingGroup", {
          name: args.name,
          surfaceName: args.surfaceName ?? null,
        }),
      ),
    },
    list: {
      action: "list",
      inputSchema: GradingListArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["listGradings"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("listGradings", { groupName: args.groupName }),
      ),
    },
    get: {
      action: "get",
      inputSchema: GradingGetArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["getGrading"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("getGrading", {
          groupName: args.groupName,
          handle: args.handle,
        }),
      ),
    },
    create: {
      action: "create",
      inputSchema: GradingCreateArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["create", "edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createGrading"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("createGrading", {
          groupName: args.groupName,
          featureLineName: args.featureLineName,
          criteriaName: args.criteriaName ?? null,
          side: args.side ?? "right",
        }),
      ),
    },
    delete: {
      action: "delete",
      inputSchema: GradingDeleteArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["delete", "edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["deleteGrading"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("deleteGrading", {
          groupName: args.groupName,
          handle: args.handle,
        }),
      ),
    },
    criteria_list: {
      action: "criteria_list",
      inputSchema: GradingCriteriaListArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["listGradingCriteria"],
      execute: async () => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("listGradingCriteria", {}),
      ),
    },
    feature_line_list: {
      action: "feature_line_list",
      inputSchema: FeatureLineListArgsSchema,
      responseSchema: FeatureLineListResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["listFeatureLines"],
      execute: async () => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("listFeatureLines", {}),
      ),
    },
    feature_line_get: {
      action: "feature_line_get",
      inputSchema: FeatureLineGetArgsSchema,
      responseSchema: FeatureLineDetailResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["getFeatureLine"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("getFeatureLine", { name: args.name }),
      ),
    },
    feature_line_export_as_polyline: {
      action: "feature_line_export_as_polyline",
      inputSchema: FeatureLineExportArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["query", "export"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["exportFeatureLineAsPolyline"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("exportFeatureLineAsPolyline", {
          name: args.name,
          targetLayer: args.targetLayer,
        }),
      ),
    },
    feature_line_create: {
      action: "feature_line_create",
      inputSchema: FeatureLineCreateArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createFeatureLine"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("createFeatureLine", {
          points: args.points,
          name: args.name ?? null,
          layer: args.layer ?? "0",
          siteName: args.siteName ?? null,
        }),
      ),
    },
    feature_line_insert_pi: {
      action: "feature_line_insert_pi",
      inputSchema: FeatureLineInsertPiArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["insertFeatureLinePIs"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("insertFeatureLinePIs", {
          name: args.name,
          points: args.points,
        }),
      ),
    },
    feature_line_insert_midpoints: {
      action: "feature_line_insert_midpoints",
      inputSchema: FeatureLineInsertMidpointsArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["insertFeatureLineMidpointPIs"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("insertFeatureLineMidpointPIs", {
          name: args.name,
          elevations: args.elevations ?? [],
        }),
      ),
    },
    feature_line_set_elevations: {
      action: "feature_line_set_elevations",
      inputSchema: FeatureLineSetElevationsArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["setFeatureLineElevations"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("setFeatureLineElevations", {
          name: args.name,
          updates: args.updates,
        }),
      ),
    },
    feature_line_segments: {
      action: "feature_line_segments",
      inputSchema: FeatureLineSegmentsArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["featureLineSegments"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("featureLineSegments", { name: args.name, handle: args.handle }),
      ),
    },
    feature_line_label_segments: {
      action: "feature_line_label_segments",
      inputSchema: FeatureLineLabelSegmentsArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["featureLineLabelSegments"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("featureLineLabelSegments", {
          name: args.name,
          handle: args.handle,
          mode: args.mode ?? "straight_sides",
          segments: args.segments ?? [],
          lineStyle: args.lineStyle,
          curveStyle: args.curveStyle,
          layer: args.layer,
        }),
      ),
    },
    feature_line_offset_pis: {
      action: "feature_line_offset_pis",
      inputSchema: FeatureLineOffsetPIsArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["featureLineOffsetPIs"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("featureLineOffsetPIs", {
          name: args.name,
          handle: args.handle,
          pis: args.pis ?? [],
          offset: args.offset,
          side: args.side ?? "outside",
        }),
      ),
    },
    site_list: {
      action: "site_list",
      inputSchema: SiteListArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["listSites"],
      execute: async () => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("listSites", {}),
      ),
    },
    site_create: {
      action: "site_create",
      inputSchema: SiteCreateArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createSite"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("createSite", {
          name: args.name,
          description: args.description ?? null,
          displayMode: args.displayMode ?? null,
          siteElevation: args.siteElevation ?? null,
          nextAutoCounterParcel: args.nextAutoCounterParcel ?? null,
          nextManualCounterParcel: args.nextManualCounterParcel ?? null,
        }),
      ),
    },
    feature_line_from_object: {
      action: "feature_line_from_object",
      inputSchema: FeatureLineFromObjectArgsSchema,
      responseSchema: GenericGradingResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createFeatureLineFromObject"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("createFeatureLineFromObject", {
          sourceHandle: args.sourceHandle,
          siteName: args.siteName ?? null,
          name: args.name ?? null,
          layer: args.layer ?? null,
          styleName: args.styleName ?? null,
          eraseSource: args.eraseSource ?? true,
        }),
      ),
    },
  },
  exposures: [
    {
      toolName: "civil3d_grading",
      displayName: "Civil 3D Grading",
      description: "Lists, inspects, creates, deletes, and analyzes Civil 3D sites (emplazamientos), grading groups, gradings, and feature lines through a single domain tool. site_create sets name, display mode and parcel counters; feature_line_from_object converts a polyline/line/arc (by handle) into a feature line in a site. feature_line_insert_pi adds PIs at points, feature_line_insert_midpoints adds one PI at the middle of every segment (optional elevations), feature_line_set_elevations changes vertex elevations by index or x,y. feature_line_segments lists every segment (line/arc, length, grade) and the straight sides; feature_line_label_segments adds segment labels (mode straight_sides puts one at the middle of each straight side; lineStyle e.g. Grade over Distance). feature_line_offset_pis moves PIs perpendicular to their neighbours' chord by an offset (outside by default; default PIs = the odd ones inserted at midpoints).",
      inputShape: canonicalGradingInputShape,
      supportedActions: [
        "group_list",
        "group_get",
        "group_create",
        "group_delete",
        "group_volume",
        "group_surface_create",
        "list",
        "get",
        "create",
        "delete",
        "criteria_list",
        "feature_line_list",
        "feature_line_get",
        "feature_line_export_as_polyline",
        "feature_line_create",
        "site_list",
        "site_create",
        "feature_line_from_object",
        "feature_line_insert_pi",
        "feature_line_insert_midpoints",
        "feature_line_set_elevations",
        "feature_line_segments",
        "feature_line_label_segments",
        "feature_line_offset_pis",
      ],
      resolveAction: (rawArgs) => ({
        action: String(rawArgs.action ?? ""),
        args: rawArgs,
      }),
    },
    {
      toolName: "civil3d_feature_line",
      displayName: "Civil 3D Feature Line",
      description: "Reads Civil 3D feature lines and supports exporting them as 3D polylines.",
      inputShape: {
        action: z.enum(["list", "get", "export_as_polyline"]),
        name: z.string().optional(),
        targetLayer: z.string().optional(),
      },
      supportedActions: ["feature_line_list", "feature_line_get", "feature_line_export_as_polyline"],
      operations: ["list", "get", "export_as_polyline"],
      resolveAction: (rawArgs) => ({
        action:
          rawArgs.action === "list"
            ? "feature_line_list"
            : rawArgs.action === "get"
              ? "feature_line_get"
              : "feature_line_export_as_polyline",
        args: rawArgs.action === "list"
          ? { action: "feature_line_list" }
          : rawArgs.action === "get"
            ? { action: "feature_line_get", name: rawArgs.name }
            : {
              action: "feature_line_export_as_polyline",
              name: rawArgs.name,
              targetLayer: rawArgs.targetLayer,
            },
      }),
    },
    {
      toolName: "civil3d_grading_group_list",
      displayName: "Civil 3D Grading Group List",
      description: "Lists all Civil 3D grading groups in the drawing.",
      inputShape: {},
      supportedActions: ["group_list"],
      resolveAction: () => ({ action: "group_list", args: { action: "group_list" } }),
    },
    {
      toolName: "civil3d_grading_group_get",
      displayName: "Civil 3D Grading Group Get",
      description: "Gets detailed information about a Civil 3D grading group.",
      inputShape: { name: z.string() },
      supportedActions: ["group_get"],
      resolveAction: (rawArgs) => ({ action: "group_get", args: { action: "group_get", name: rawArgs.name } }),
    },
    {
      toolName: "civil3d_grading_group_create",
      displayName: "Civil 3D Grading Group Create",
      description: "Creates a new Civil 3D grading group.",
      inputShape: {
        name: z.string(),
        description: z.string().optional(),
        useProjection: z.boolean().optional(),
      },
      supportedActions: ["group_create"],
      resolveAction: (rawArgs) => ({
        action: "group_create",
        args: {
          action: "group_create",
          name: rawArgs.name,
          description: rawArgs.description,
          useProjection: rawArgs.useProjection,
        },
      }),
    },
    {
      toolName: "civil3d_grading_group_delete",
      displayName: "Civil 3D Grading Group Delete",
      description: "Deletes a Civil 3D grading group and its gradings.",
      inputShape: { name: z.string() },
      supportedActions: ["group_delete"],
      resolveAction: (rawArgs) => ({ action: "group_delete", args: { action: "group_delete", name: rawArgs.name } }),
    },
    {
      toolName: "civil3d_grading_group_volume",
      displayName: "Civil 3D Grading Group Volume",
      description: "Gets the cut/fill volume report for a Civil 3D grading group.",
      inputShape: { name: z.string() },
      supportedActions: ["group_volume"],
      resolveAction: (rawArgs) => ({ action: "group_volume", args: { action: "group_volume", name: rawArgs.name } }),
    },
    {
      toolName: "civil3d_grading_group_surface_create",
      displayName: "Civil 3D Grading Group Surface Create",
      description: "Creates a Civil 3D surface from a grading group.",
      inputShape: { name: z.string(), surfaceName: z.string().optional() },
      supportedActions: ["group_surface_create"],
      resolveAction: (rawArgs) => ({
        action: "group_surface_create",
        args: {
          action: "group_surface_create",
          name: rawArgs.name,
          surfaceName: rawArgs.surfaceName,
        },
      }),
    },
    {
      toolName: "civil3d_grading_list",
      displayName: "Civil 3D Grading List",
      description: "Lists all grading objects within a specific Civil 3D grading group.",
      inputShape: { groupName: z.string() },
      supportedActions: ["list"],
      resolveAction: (rawArgs) => ({ action: "list", args: { action: "list", groupName: rawArgs.groupName } }),
    },
    {
      toolName: "civil3d_grading_get",
      displayName: "Civil 3D Grading Get",
      description: "Gets detailed properties of a specific grading object.",
      inputShape: { groupName: z.string(), handle: z.string() },
      supportedActions: ["get"],
      resolveAction: (rawArgs) => ({
        action: "get",
        args: {
          action: "get",
          groupName: rawArgs.groupName,
          handle: rawArgs.handle,
        },
      }),
    },
    {
      toolName: "civil3d_grading_create",
      displayName: "Civil 3D Grading Create",
      description: "Creates a new Civil 3D grading from a feature line using the specified criteria.",
      inputShape: {
        groupName: z.string(),
        featureLineName: z.string(),
        criteriaName: z.string().optional(),
        side: z.enum(["left", "right", "both"]).optional(),
      },
      supportedActions: ["create"],
      resolveAction: (rawArgs) => ({
        action: "create",
        args: {
          action: "create",
          groupName: rawArgs.groupName,
          featureLineName: rawArgs.featureLineName,
          criteriaName: rawArgs.criteriaName,
          side: rawArgs.side,
        },
      }),
    },
    {
      toolName: "civil3d_grading_delete",
      displayName: "Civil 3D Grading Delete",
      description: "Deletes a grading object from a Civil 3D grading group by handle.",
      inputShape: { groupName: z.string(), handle: z.string() },
      supportedActions: ["delete"],
      resolveAction: (rawArgs) => ({
        action: "delete",
        args: {
          action: "delete",
          groupName: rawArgs.groupName,
          handle: rawArgs.handle,
        },
      }),
    },
    {
      toolName: "civil3d_grading_criteria_list",
      displayName: "Civil 3D Grading Criteria List",
      description: "Lists the available Civil 3D grading criteria sets and criteria names.",
      inputShape: {},
      supportedActions: ["criteria_list"],
      resolveAction: () => ({ action: "criteria_list", args: { action: "criteria_list" } }),
    },
    {
      toolName: "civil3d_feature_line_create",
      displayName: "Civil 3D Feature Line Create",
      description: "Creates a new Civil 3D feature line from an ordered list of 3D points.",
      inputShape: {
        points: z.array(Point3DSchema).min(2),
        name: z.string().optional(),
        layer: z.string().optional(),
      },
      supportedActions: ["feature_line_create"],
      resolveAction: (rawArgs) => ({
        action: "feature_line_create",
        args: {
          action: "feature_line_create",
          points: rawArgs.points,
          name: rawArgs.name,
          layer: rawArgs.layer,
        },
      }),
    },
  ],
};
