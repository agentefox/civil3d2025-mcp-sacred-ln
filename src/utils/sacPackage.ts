// Subassembly Composer (.pkt) sin la interfaz: un .pkt es un ZIP (OPC) con un .xaml de Windows Workflow
// (Flowchart con CreatePoint / CreateLink) y archivos XML de catalogo (.atc), configuracion y vista previa.
// Formato tomado de un .pkt guardado por Subassembly Composer 2025 (13.7.1519.0), tarea S12, 13/12/2026.
// v1.9.0: punto auxiliar (CreateAuxPoint), Slope to Surface, objetivos de superficie y parametros de entrada Double,
// tomados de los .pkt de las tareas S13 y S14 (15/12/2026).
// Ing. Leonard Natividad - civil3d2025-mcp-sacred-ln v1.9.0
import { deflateRawSync, inflateRawSync } from "zlib";
import { randomUUID } from "crypto";

// ------------------------------------------------------------------ ZIP minimo (sin dependencias)
const CRC_TABLE = (() => {
  const t = new Uint32Array(256);
  for (let n = 0; n < 256; n++) {
    let c = n;
    for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
    t[n] = c >>> 0;
  }
  return t;
})();

function crc32(buf: Buffer): number {
  let c = 0xffffffff;
  for (let i = 0; i < buf.length; i++) c = CRC_TABLE[(c ^ buf[i]) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
}

export function zipWrite(files: { name: string; data: Buffer }[]): Buffer {
  const locals: Buffer[] = [];
  const centrals: Buffer[] = [];
  let offset = 0;
  for (const f of files) {
    const name = Buffer.from(f.name, "utf8");
    const comp = deflateRawSync(f.data);
    const crc = crc32(f.data);
    const lh = Buffer.alloc(30);
    lh.writeUInt32LE(0x04034b50, 0); lh.writeUInt16LE(20, 4); lh.writeUInt16LE(0, 6); lh.writeUInt16LE(8, 8);
    lh.writeUInt16LE(0, 10); lh.writeUInt16LE(0x21, 12); lh.writeUInt32LE(crc, 14);
    lh.writeUInt32LE(comp.length, 18); lh.writeUInt32LE(f.data.length, 22); lh.writeUInt16LE(name.length, 26); lh.writeUInt16LE(0, 28);
    locals.push(lh, name, comp);
    const ch = Buffer.alloc(46);
    ch.writeUInt32LE(0x02014b50, 0); ch.writeUInt16LE(20, 4); ch.writeUInt16LE(20, 6); ch.writeUInt16LE(0, 8); ch.writeUInt16LE(8, 10);
    ch.writeUInt16LE(0, 12); ch.writeUInt16LE(0x21, 14); ch.writeUInt32LE(crc, 16); ch.writeUInt32LE(comp.length, 20);
    ch.writeUInt32LE(f.data.length, 24); ch.writeUInt16LE(name.length, 28); ch.writeUInt16LE(0, 30); ch.writeUInt16LE(0, 32);
    ch.writeUInt16LE(0, 34); ch.writeUInt16LE(0, 36); ch.writeUInt32LE(0, 38); ch.writeUInt32LE(offset, 42);
    centrals.push(ch, name);
    offset += lh.length + name.length + comp.length;
  }
  const cd = Buffer.concat(centrals);
  const end = Buffer.alloc(22);
  end.writeUInt32LE(0x06054b50, 0); end.writeUInt16LE(0, 4); end.writeUInt16LE(0, 6);
  end.writeUInt16LE(files.length, 8); end.writeUInt16LE(files.length, 10);
  end.writeUInt32LE(cd.length, 12); end.writeUInt32LE(offset, 16); end.writeUInt16LE(0, 20);
  return Buffer.concat([...locals, cd, end]);
}

export function zipRead(buf: Buffer): Map<string, Buffer> {
  let eocd = -1;
  for (let i = buf.length - 22; i >= Math.max(0, buf.length - 65557); i--) {
    if (buf.readUInt32LE(i) === 0x06054b50) { eocd = i; break; }
  }
  if (eocd < 0) throw new Error("El archivo no es un .pkt valido (no es ZIP)");
  const count = buf.readUInt16LE(eocd + 10);
  let p = buf.readUInt32LE(eocd + 16);
  const out = new Map<string, Buffer>();
  for (let i = 0; i < count; i++) {
    const method = buf.readUInt16LE(p + 10);
    const csize = buf.readUInt32LE(p + 20);
    const nlen = buf.readUInt16LE(p + 28), elen = buf.readUInt16LE(p + 30), clen = buf.readUInt16LE(p + 32);
    const lho = buf.readUInt32LE(p + 42);
    const name = buf.toString("utf8", p + 46, p + 46 + nlen);
    const lnlen = buf.readUInt16LE(lho + 26), lelen = buf.readUInt16LE(lho + 28);
    const data = buf.subarray(lho + 30 + lnlen + lelen, lho + 30 + lnlen + lelen + csize);
    out.set(name, method === 8 ? inflateRawSync(data) : Buffer.from(data));
    p += 46 + nlen + elen + clen;
  }
  return out;
}

// ------------------------------------------------------------------ modelo
export type ArgValue = number | string | boolean;
export type SacPoint = {
  /** point = Point (Geometry); auxpoint = Auxiliary Point. */
  type: "point" | "auxpoint";
  number: string;
  /** Point Geometry Type (Positioning). Verificados: DeltaXAndDeltaY, SlopeToSurface. */
  geometry?: string;
  deltaX?: number | string;
  deltaY?: number | string;
  from?: string;
  /** SlopeToSurface: pendiente decimal (-0.1) o texto con % ("-10%"). */
  slope?: number | string;
  /** SlopeToSurface: nombre del objetivo de superficie (Target Parameters). */
  surface?: string;
  /** SlopeToSurface: Reverse Slope Direction. */
  reverse?: boolean;
  /** Add Link to From Point: nombre del link (AL1), false sin link. Por defecto: auxpoint con from -> AL<n>. */
  link?: string | false;
  /** Argumentos extra o de otros tipos de geometria: clave -> numero, booleano o expresion. */
  args?: Record<string, ArgValue>;
};
export type SacLink = { type: "link"; number: string; start: string; end: string };
export type SacStep = SacPoint | SacLink;
/** Input/Output Parameters: verificado Type Double, Direction Input. */
export type SacInput = { name: string; type?: "double"; default?: number; displayName?: string; description?: string };
/** Target Parameters: verificado Type Surface. */
export type SacTarget = { name: string; type?: "surface" };
export type SacSpec = { name: string; description?: string; version?: string; inputs?: SacInput[]; targets?: SacTarget[]; steps: SacStep[] };

const isPoint = (s: SacStep): s is SacPoint => s.type === "point" || s.type === "auxpoint";

function slopeValue(v: number | string): number {
  if (typeof v === "number") return v;
  const t = v.trim();
  const n = parseFloat(t.replace("%", ""));
  if (Number.isNaN(n)) throw new Error(`Pendiente no valida: ${v}`);
  return t.endsWith("%") ? n / 100 : n;
}

const XML_ESC = (s: string) => s.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;");

/** Numero tal cual o expresion VB entre corchetes (p. ej. Width -> [Width]). */
function argValue(v: ArgValue): string {
  if (typeof v === "boolean") return v ? "True" : "False";
  if (typeof v === "number") return String(v);
  const t = v.trim();
  if (/^-?\d+(\.\d+)?$/.test(t)) return t;
  return XML_ESC(t.startsWith("[") ? t : `[${t}]`);
}

export function validateSpec(spec: SacSpec): string[] {
  const errors: string[] = [];
  const points = new Set<string>();
  const names = new Set<string>();
  const ident = /^[A-Za-z_][A-Za-z0-9_]*$/;
  const params = new Set<string>(["Side"]);
  for (const p of [...(spec.inputs ?? []), ...(spec.targets ?? [])]) {
    if (!ident.test(p.name)) errors.push(`Parametro ${p.name}: solo letras, numeros y _ (sin espacios)`);
    if (params.has(p.name)) errors.push(`Parametro ${p.name} repetido`);
    params.add(p.name);
  }
  for (const p of spec.inputs ?? []) if (p.type && p.type !== "double") errors.push(`Parametro ${p.name}: solo Type double esta verificado`);
  for (const t of spec.targets ?? []) if (t.type && t.type !== "surface") errors.push(`Objetivo ${t.name}: solo Type surface esta verificado`);
  const surfaces = new Set((spec.targets ?? []).map((t) => t.name));
  spec.steps.forEach((s, i) => {
    if (names.has(s.number)) errors.push(`Paso ${i + 1}: ${s.number} esta repetido`);
    names.add(s.number);
    if (isPoint(s)) {
      if (s.from && !points.has(s.from)) errors.push(`Paso ${i + 1}: ${s.number} parte de ${s.from}, que no existe antes`);
      if ((s.geometry ?? "DeltaXAndDeltaY") === "SlopeToSurface") {
        if (!s.from) errors.push(`Paso ${i + 1}: ${s.number} (SlopeToSurface) necesita from`);
        const sf = s.surface ?? String(s.args?.SurfaceTarget3 ?? "").replace(/^\[|\]$/g, "");
        if (!sf) errors.push(`Paso ${i + 1}: ${s.number} (SlopeToSurface) necesita surface`);
        else if (!surfaces.has(sf)) errors.push(`Paso ${i + 1}: ${s.number} usa el objetivo ${sf}, que no esta en targets`);
      }
      if (typeof s.link === "string") {
        if (names.has(s.link)) errors.push(`Paso ${i + 1}: el link ${s.link} esta repetido`);
        names.add(s.link);
      }
      points.add(s.number);
    } else {
      for (const p of [s.start, s.end]) if (!points.has(p)) errors.push(`Paso ${i + 1}: ${s.number} usa el punto ${p}, que no existe antes`);
      if (s.start === s.end) errors.push(`Aviso: ${s.number} empieza y termina en ${s.start} (longitud cero)`);
    }
  });
  return errors;
}

function viewState(x: number, y: number, connectorTo?: number): string {
  const conn = connectorTo !== undefined
    ? `\n          <av:PointCollection x:Key="ConnectorLocation">${x + 100},${y + 22} ${x + 100},${connectorTo}</av:PointCollection>` : "";
  return `<sap:WorkflowViewStateService.ViewState>
        <scg:Dictionary x:TypeArguments="x:String, x:Object">
          <av:Point x:Key="ShapeLocation">${x},${y}</av:Point>
          <av:Size x:Key="ShapeSize">200,22</av:Size>${conn}
        </scg:Dictionary>
      </sap:WorkflowViewStateService.ViewState>`;
}

const EXPANDED = `<sap:WorkflowViewStateService.ViewState>
          <scg:Dictionary x:TypeArguments="x:String, x:Object">
            <x:Boolean x:Key="IsExpanded">True</x:Boolean>
          </scg:Dictionary>
        </sap:WorkflowViewStateService.ViewState>`;

const COMMON = `Geometry="[Geometry]" sap:VirtualizedContainerService.HintSize="200,22" ShowErrors="True" SubassemblyErrorCenter="[SubassemblyErrorCenter]" SubassemblyRunMode="[SubassemblyRunMode]"`;

function activityXml(s: SacStep, id: number): string {
  const n = XML_ESC(s.number);
  if (s.type === "link") {
    return `<asa1:CreateLink LinkCodes="{x:Null}" ActivityId="${id}" ApplyAOR="False" DisplayName="${n}" EndPoint="${XML_ESC(s.end)}" IsEnabled="True" LinkNumber="${n}" StartPoint="${XML_ESC(s.start)}" ${COMMON}>
        ${EXPANDED}
      </asa1:CreateLink>`;
  }
  const geometry = s.geometry ?? "DeltaXAndDeltaY";
  const args: Record<string, ArgValue> = { ...(s.args ?? {}) };
  if (geometry === "DeltaXAndDeltaY") {
    if (args.DeltaX1 === undefined) args.DeltaX1 = s.deltaX ?? 0;
    if (args.DeltaY1 === undefined) args.DeltaY1 = s.deltaY ?? 0;
  } else if (geometry === "SlopeToSurface") {
    // claves y valores por defecto como los guarda Composer 2025 (S13)
    if (s.slope !== undefined || args.Slope3 === undefined) args.Slope3 = s.slope !== undefined ? slopeValue(s.slope) : -0.02;
    if (s.reverse !== undefined || args.ReverseSlopeDirection3 === undefined) args.ReverseSlopeDirection3 = s.reverse ?? false;
    if (s.surface) args.SurfaceTarget3 = `[${s.surface}]`;
    if (args.DeltaXForLayout3 === undefined) args.DeltaXForLayout3 = 5;
    if (args.ShowErrors === undefined) args.ShowErrors = true;
  }
  const argType = (k: string, v: ArgValue) =>
    typeof v === "boolean" ? "x:Boolean" : /SurfaceTarget/.test(k) ? "asw:SurfaceTarget" : "x:Double";
  const argXml = Object.entries(args)
    .map(([k, v]) => `<InArgument x:TypeArguments="${argType(k, v)}" x:Key="${XML_ESC(k)}">${argValue(v)}</InArgument>`)
    .join("\n          ");
  const from = s.from ? `"${XML_ESC(s.from)}"` : `"{x:Null}"`;
  const tag = s.type === "auxpoint" ? "CreateAuxPoint" : "CreatePoint";
  const linkName = s.link === undefined
    ? (s.type === "auxpoint" && s.from ? "AL" + (s.number.match(/\d+$/)?.[0] ?? String(id)) : undefined)
    : s.link || undefined;
  const linkAttrs = linkName
    ? `AutoLink="True" AutoLinkGeometryName="${XML_ESC(linkName)}" DisplayName="${n}&amp;${XML_ESC(linkName)}"`
    : `AutoLink="False" AutoLinkGeometryName="{x:Null}" DisplayName="${n}"`;
  return `<asa1:${tag} AutoLinkCodes="{x:Null}" FromPoint=${from} PointCodes="{x:Null}" ActivityId="${id}" ApplyAOR="False" ${linkAttrs} PointNumber="${n}" Positioning="${XML_ESC(geometry)}" Side="[Side]" ${COMMON}>
        <asa1:${tag}.Arguments>
          ${argXml}
        </asa1:${tag}.Arguments>
        ${EXPANDED}
      </asa1:${tag}>`;
}

const ENUM_VARS: [string, number][] = [
  ["AwayFromCrown", 41], ["Left", 1], ["LeftInsideLane", 20], ["LeftInsideShoulder", 21], ["LeftOutsideLane", 22],
  ["LeftOutsideShoulder", 23], ["No", 11], ["None", -1], ["Right", 0], ["RightInsideLane", 24], ["RightInsideShoulder", 25],
  ["RightOutsideLane", 26], ["RightOutsideShoulder", 27], ["Supported", 30], ["TowardsCrown", 40], ["Unsupported", 31], ["Yes", 10],
];

export function buildXaml(spec: SacSpec): string {
  const steps = spec.steps;
  const x = 200, y0 = 129, dy = 90;
  // FlowSteps anidados (como los guarda Composer): el primero cuelga de StartNode, los demas de .Next
  let nested = "";
  for (let i = steps.length - 1; i >= 0; i--) {
    const y = y0 + i * dy;
    const next = nested ? `\n      <FlowStep.Next>\n        ${nested}\n      </FlowStep.Next>` : "";
    nested = `<FlowStep x:Name="__ReferenceID${i}">
      ${viewState(x, y, i < steps.length - 1 ? y + dy : undefined)}
      ${activityXml(steps[i], i + 1)}${next}
    </FlowStep>`;
  }
  const refs = steps.slice(1).map((_, i) => `    <x:Reference>__ReferenceID${i + 1}</x:Reference>`).join("\n");
  const vars = ENUM_VARS.map(([nm, v]) =>
    `      <Variable x:TypeArguments="asw:EnumType" Default="[new EnumType(${v}, &quot;${nm}&quot;)]" Modifiers="ReadOnly" Name="${nm}" />`).join("\n");
  const height = Math.max(636, y0 + steps.length * dy + 60);
  const prop = (nm: string, type: string) => `
    <x:Property Name="${nm}" Type="${type}">
      <x:Property.Attributes>
        <asw:EnabledFlag2Attribute EnabledFlag="True" />
      </x:Property.Attributes>
    </x:Property>`;
  const params = [
    ...(spec.inputs ?? []).map((p) => ({ head: ` this:Subassembly.${p.name}="${p.default ?? 0}"`, member: prop(p.name, "InArgument(x:Double)") })),
    ...(spec.targets ?? []).map((t) => ({
      head: ` this:Subassembly.${t.name}="[new PreviewSurfaceTarget(&quot;${t.name}&quot;, True, 1000, 0, -1000, 0)]"`,
      member: prop(t.name, "InArgument(asw:SurfaceTarget)"),
    })),
  ];
  return `﻿<Activity mc:Ignorable="sap sads" x:Class="Subassembly" this:Subassembly.Side="[new EnumType(-1, &quot;None&quot;, &quot;Side&quot;)]"${params.map((p) => p.head).join("")}
 xmlns="http://schemas.microsoft.com/netfx/2009/xaml/activities"
 xmlns:asa="clr-namespace:Autodesk.SubassemblyComposer.API;assembly=Subassembly.API"
 xmlns:asa1="clr-namespace:Autodesk.SubassemblyComposer.ActivityLibrary;assembly=Subassembly.ActivityLibrary"
 xmlns:asw="clr-namespace:Autodesk.SubassemblyComposer.WorkflowEngine;assembly=Subassembly.WorkflowEngine"
 xmlns:av="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
 xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"
 xmlns:mva="clr-namespace:Microsoft.VisualBasic.Activities;assembly=System.Activities"
 xmlns:s="clr-namespace:System;assembly=mscorlib"
 xmlns:sads="http://schemas.microsoft.com/netfx/2010/xaml/activities/debugger"
 xmlns:sap="http://schemas.microsoft.com/netfx/2009/xaml/activities/presentation"
 xmlns:scg="clr-namespace:System.Collections.Generic;assembly=mscorlib"
 xmlns:this="clr-namespace:"
 xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <x:Members>
    <x:Property Name="Geometry" Type="InOutArgument(asw:Geometry)" />
    <x:Property Name="SubassemblyErrorCenter" Type="InOutArgument(asw:SubassemblyErrorCenter)" />
    <x:Property Name="SubassemblyRunMode" Type="InOutArgument(asw:SubassemblyRunMode)" />
    <x:Property Name="Side" Type="InArgument(asw:EnumType)">
      <x:Property.Attributes>
        <asw:EnabledFlag2Attribute EnabledFlag="True" />
      </x:Property.Attributes>
    </x:Property>${params.map((p) => p.member).join("")}
  </x:Members>
  <sap:VirtualizedContainerService.HintSize>654,${height + 40}</sap:VirtualizedContainerService.HintSize>
  <mva:VisualBasic.Settings>Assembly references and imported namespaces serialized as XML namespaces</mva:VisualBasic.Settings>
  <Flowchart sap:VirtualizedContainerService.HintSize="614,${height}">
    <Flowchart.Variables>
${vars}
    </Flowchart.Variables>
    <sap:WorkflowViewStateService.ViewState>
      <scg:Dictionary x:TypeArguments="x:String, x:Object">
        <x:Boolean x:Key="IsExpanded">False</x:Boolean>
        <av:Point x:Key="ShapeLocation">270,2.5</av:Point>
        <av:Size x:Key="ShapeSize">60,75</av:Size>${steps.length ? `\n        <av:PointCollection x:Key="ConnectorLocation">300,77.5 300,${y0}</av:PointCollection>` : ""}
      </scg:Dictionary>
    </sap:WorkflowViewStateService.ViewState>${steps.length ? `
    <Flowchart.StartNode>
      <x:Reference>__ReferenceID0</x:Reference>
    </Flowchart.StartNode>
    ${nested}
${refs}` : `
    <Flowchart.StartNode>
      <x:Null />
    </Flowchart.StartNode>`}
  </Flowchart>
</Activity>`;
}

function guid(): string { return randomUUID(); }

export function buildPkt(spec: SacSpec): Buffer {
  const key = guid().replace(/-/g, "");
  const name = spec.name.replace(/[^A-Za-z0-9_]/g, "_");
  const version = spec.version ?? "0.1";
  const desc = spec.description ? XML_ESC(spec.description) : "";
  const inputs = spec.inputs ?? [];
  const paramsXml = inputs.length
    ? `<Params>\n${inputs.map((p) => `            <${p.name} DataType="double" TypeInfo="16" DisplayName="${XML_ESC(p.displayName ?? p.name)}" Description="${XML_ESC(p.description ?? p.name)}">${p.default ?? 0}</${p.name}>`).join("\n")}\n          </Params>`
    : "<Params />";
  const atc = `<?xml version="1.0"?>
<Category xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
  <ItemID idValue="{${guid()}}" />
  <Properties>
    <ItemName>Category1</ItemName>
    <Images>
      <Image cx="93" cy="123" />
    </Images>
  </Properties>
  <CustomData />
  <Source />
  <Palettes />
  <Packages />
  <Tools>
    <Tool Name="${name}">
      <ItemID idValue="{${guid()}}" />
      <Properties>
        <ItemName>${name}</ItemName>${desc ? `\n        <Description>${desc}</Description>` : ""}
        <Images>
          <Image cx="64" cy="64" />
        </Images>
        <ToolTip>Version: ${version}</ToolTip>
        <Help>
          <HelpFile />
          <HelpCommand />
          <HelpData />
        </Help>
      </Properties>
      <Source />
      <StockToolRef idValue="{7F55AAC0-0256-48D7-BFA5-914702663FDE}" />
      <Data>
        <AeccDbSubassembly>
          <GeometryGenerateMode>UseDotNet</GeometryGenerateMode>
          <DotNetClass Assembly="${key}.xaml">Subassembly.${name}</DotNetClass>
          <Version>${version}</Version>
          ${paramsXml}
        </AeccDbSubassembly>
        <Units>m</Units>
      </Data>
    </Tool>
  </Tools>
  <StockTools />
</Category>`;
  const xml = (s: string) => Buffer.from(s, "utf8");
  const cfg = `<?xml version="1.0"?>
<Configuration xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
  <CreatedWith>
    <ProductName>Autodesk Subassembly Composer</ProductName>
    <Version>ForVail</Version>
    <VersionNumber>13.7.1519.0</VersionNumber>
  </CreatedWith>
</Configuration>`;
  const cdmd = `<?xml version="1.0"?>
<CodeData xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
  <CodeItems />
</CodeData>`;
  const emd = `<?xml version="1.0"?>
<EnumData xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
  <EnumDatas>
    <Groups />
    <DefinedVariables />
  </EnumDatas>
</EnumData>`;
  const slopes = [["LeftInsideLane", -0.02], ["LeftInsideShoulder", -0.05], ["LeftOutsideLane", -0.02], ["LeftOutsideShoulder", -0.05],
    ["RightInsideLane", -0.02], ["RightInsideShoulder", -0.05], ["RightOutsideLane", -0.02], ["RightOutsideShoulder", -0.05]]
    .map(([t, s]) => `      <PreviewCrossSlope CrossSegmentType="${t}" Slope="${s}" IsDefined="true" />`).join("\n");
  const pvd = `<?xml version="1.0"?>
<PreviewData xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
  <Superelevation>
    <CrossSlopes>
${slopes}
    </CrossSlopes>
  </Superelevation>
  <Cant>
    <CantParams>
      <PreviewCantParam Name="CantPivotType" Value="CenterLine" />
      <PreviewCantParam Name="LeftRail" Value="" />
      <PreviewCantParam Name="LeftRailDeltaElevation" Value="0" />
      <PreviewCantParam Name="RightRail" Value="" />
      <PreviewCantParam Name="RightRailDeltaElevation" Value="0" />
    </CantParams>
  </Cant>
</PreviewData>`;
  const types = `﻿<?xml version="1.0" encoding="utf-8"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="atc" ContentType="" /><Default Extension="cfg" ContentType="" /><Default Extension="xaml" ContentType="" /><Default Extension="pvd" ContentType="" /><Default Extension="emd" ContentType="" /><Default Extension="cdmd" ContentType="" /></Types>`;
  return zipWrite([
    { name: `${key}.atc`, data: xml(atc) },
    { name: `${key}.xaml`, data: xml(buildXaml(spec)) },
    { name: `${key}.cfg`, data: xml(cfg) },
    { name: `${key}.pvd`, data: xml(pvd) },
    { name: `${key}.emd`, data: xml(emd) },
    { name: `${key}.cdmd`, data: xml(cdmd) },
    { name: "[Content_Types].xml", data: xml(types) },
  ]);
}

// ------------------------------------------------------------------ lectura
const attr = (tag: string, a: string) => {
  const m = tag.match(new RegExp(`\\s${a}="([^"]*)"`));
  return m && m[1] !== "{x:Null}" ? m[1].replace(/&quot;/g, '"').replace(/&amp;/g, "&") : undefined;
};

export function readPkt(buf: Buffer): { name?: string; version?: string; inputs: SacInput[]; targets: SacTarget[]; steps: SacStep[]; otherActivities: string[]; warnings: string[] } {
  const files = zipRead(buf);
  const xamlEntry = [...files.entries()].find(([n]) => n.toLowerCase().endsWith(".xaml"));
  if (!xamlEntry) throw new Error("El .pkt no tiene .xaml");
  const xaml = xamlEntry[1].toString("utf8");
  const atcEntry = [...files.entries()].find(([n]) => n.toLowerCase().endsWith(".atc"));
  const atc = atcEntry ? atcEntry[1].toString("utf8") : "";
  const steps: SacStep[] = [];
  const other = new Set<string>();
  const re = /<asa1:(\w+)\s([^>]*?)(\/?)>/g;
  let m: RegExpExecArray | null;
  while ((m = re.exec(xaml))) {
    const kind = m[1], tag = " " + m[2];
    if (kind === "CreatePoint" || kind === "CreateAuxPoint") {
      const close = xaml.indexOf(`</asa1:${kind}>`, m.index);
      const body = close > 0 ? xaml.slice(m.index, close) : "";
      const args: Record<string, ArgValue> = {};
      for (const a of body.matchAll(/<InArgument[^>]*x:Key="([^"]+)">([^<]*)</g)) {
        const v = a[2].replace(/&quot;/g, '"').replace(/&amp;/g, "&");
        args[a[1]] = v === "True" ? true : v === "False" ? false : /^-?\d+(\.\d+)?(E-?\d+)?$/i.test(v) ? Number(v) : v;
      }
      const auto = attr(tag, "AutoLink") === "True";
      const pt: SacPoint = { type: kind === "CreateAuxPoint" ? "auxpoint" : "point", number: attr(tag, "PointNumber") ?? "?", geometry: attr(tag, "Positioning"), from: attr(tag, "FromPoint"), link: auto ? attr(tag, "AutoLinkGeometryName") ?? false : false, args };
      if (pt.geometry === "SlopeToSurface") {
        if (typeof args.Slope3 === "number") pt.slope = args.Slope3;
        if (typeof args.SurfaceTarget3 === "string") pt.surface = args.SurfaceTarget3.replace(/^\[|\]$/g, "");
      }
      steps.push(pt);
    } else if (kind === "CreateLink") {
      steps.push({ type: "link", number: attr(tag, "LinkNumber") ?? "?", start: attr(tag, "StartPoint") ?? "", end: attr(tag, "EndPoint") ?? "" });
    } else if (!kind.includes(".")) {
      other.add(kind);
    }
  }
  const head = xaml.slice(0, xaml.indexOf(">"));
  const inputs: SacInput[] = [];
  const targets: SacTarget[] = [];
  for (const p of xaml.matchAll(/<x:Property Name="([^"]+)" Type="InArgument\(([^)]+)\)"/g)) {
    if (p[1] === "Side") continue;
    if (p[2] === "asw:SurfaceTarget") targets.push({ name: p[1], type: "surface" });
    else if (p[2] === "x:Double") {
      const d = head.match(new RegExp(`this:Subassembly\\.${p[1]}="([^"]*)"`))?.[1];
      const pa = atc.match(new RegExp(`<${p[1]} [^>]*DisplayName="([^"]*)" Description="([^"]*)"`));
      inputs.push({ name: p[1], type: "double", default: d !== undefined ? Number(d) : undefined, displayName: pa?.[1], description: pa?.[2] });
    } else other.add(`Parametro ${p[1]} (${p[2]})`);
  }
  const warnings = validateSpec({ name: "x", inputs, targets, steps });
  return {
    name: atc.match(/<Tool Name="([^"]+)"/)?.[1],
    version: atc.match(/<Version>([^<]+)<\/Version>/)?.[1],
    inputs,
    targets,
    steps,
    otherActivities: [...other],
    warnings,
  };
}
