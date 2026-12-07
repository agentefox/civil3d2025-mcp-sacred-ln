// Generador de informes de tareas ICIP (formato acordado) - Ing. Leonard Natividad
// Uso: node informe.cjs spec.json
// spec: { sesion, alumno?, curso?, nivel?, imgDir, out, blocks: [
//   {h:"1. Titulo"}, {p:"Texto"}, {fig:"01.jpg", cap:"Figura 1. ..."}, {crop:[x0,y0,x1,y1]} (opcional en fig),
//   {table:[["Encabezado",...],[...]], widths:[2500,6526]} ] }
// Arial 11, titulos de figura Arial 8 cursiva, A4, margenes 2.54 cm, imagen max 600x430 px.
const fs = require('fs'), path = require('path');
const { Document, Packer, Paragraph, TextRun, ImageRun, Table, TableRow, TableCell, WidthType, AlignmentType, ShadingType, BorderStyle } = require('docx');
const spec = JSON.parse(fs.readFileSync(process.argv[2], 'utf8'));
const F = 'Arial';

function dims(buf) {
  if (buf[0] === 0x89 && buf[1] === 0x50) return { w: buf.readUInt32BE(16), h: buf.readUInt32BE(20), t: 'png' };
  let i = 2;
  while (i < buf.length) {
    if (buf[i] !== 0xFF) { i++; continue; }
    const m = buf[i + 1], len = buf.readUInt16BE(i + 2);
    if (m >= 0xC0 && m <= 0xCF && ![0xC4, 0xC8, 0xCC].includes(m)) return { h: buf.readUInt16BE(i + 5), w: buf.readUInt16BE(i + 7), t: 'jpg' };
    i += 2 + len;
  }
  throw new Error('Imagen no reconocida');
}
const P = (t, keep) => new Paragraph({ alignment: AlignmentType.JUSTIFIED, keepNext: !!keep, spacing: { after: 160, line: 276 }, children: [new TextRun({ text: t, font: F, size: 22 })] });
const H = t => new Paragraph({ spacing: { before: 280, after: 140 }, keepNext: true, children: [new TextRun({ text: t, font: F, size: 24, bold: true })] });
function fig(file, cap, crop) {
  let buf = fs.readFileSync(path.join(spec.imgDir, file));
  if (crop) {
    // recorte con Python/PIL (crop = [x0, y0, x1, y1] en pixeles)
    const out = path.join(require('os').tmpdir(), 'crop_' + path.basename(file, path.extname(file)) + '.jpg');
    require('child_process').execFileSync('python3', ['-c', 'import sys;from PIL import Image;Image.open(sys.argv[1]).convert("RGB").crop(tuple(map(int,sys.argv[2:6]))).save(sys.argv[6],quality=92)', path.join(spec.imgDir, file), ...crop.map(String), out]);
    buf = fs.readFileSync(out);
  }
  const d = dims(buf);
  const s = Math.min(600 / d.w, 430 / d.h, 1);
  return [new Paragraph({ alignment: AlignmentType.CENTER, keepNext: true, spacing: { before: 120, after: 60 }, children: [new ImageRun({ type: d.t, data: buf, transformation: { width: Math.round(d.w * s), height: Math.round(d.h * s) } })] }),
    new Paragraph({ alignment: AlignmentType.CENTER, spacing: { after: 200 }, children: [new TextRun({ text: cap, font: F, size: 16, italics: true })] })];
}
const bd = { style: BorderStyle.SINGLE, size: 4, color: '808080' }, borders = { top: bd, bottom: bd, left: bd, right: bd };
const cell = (t, w, h) => new TableCell({ borders, width: { size: w, type: WidthType.DXA }, shading: h ? { type: ShadingType.CLEAR, fill: 'D9E2F3', color: 'auto' } : undefined, margins: { top: 60, bottom: 60, left: 100, right: 100 }, children: [new Paragraph({ children: [new TextRun({ text: String(t), font: F, size: 22, bold: !!h })] })] });
const tbl = (rows, ws) => {
  ws = ws || Array(rows[0].length).fill(Math.floor(9026 / rows[0].length));
  return new Table({ width: { size: ws.reduce((a, b) => a + b), type: WidthType.DXA }, columnWidths: ws, rows: rows.map((r, i) => new TableRow({ tableHeader: i === 0, cantSplit: true, children: r.map((c, j) => cell(c, ws[j], i === 0)) })) });
};

const c = [
  new Paragraph({ alignment: AlignmentType.CENTER, spacing: { after: 240 }, children: [new TextRun({ text: `Desarrollo de Tarea – Sesión ${spec.sesion}`, font: F, size: 28, bold: true })] }),
  H('Datos generales'),
  tbl([['Campo', 'Detalle'], ['Institución', 'Instituto Científico del Pacífico (ICIP)'], ['Curso', spec.curso || 'Experto en Autodesk Civil 3D 2023'], ['Nivel', spec.nivel || 'Avanzado'], ['Sesión', String(spec.sesion)], ['Alumno', spec.alumno || 'Leonard Joel Natividad Obregón']], [2500, 6526]),
];
spec.blocks.forEach((b, i) => {
  const next = spec.blocks[i + 1] || {};
  if (b.h) c.push(H(b.h));
  else if (b.p) c.push(P(b.p, !!(next.fig || next.table)));
  else if (b.fig) c.push(...fig(b.fig, b.cap || '', b.crop));
  else if (b.table) { c.push(tbl(b.table, b.widths)); c.push(P('')); }
});
const doc = new Document({ styles: { default: { document: { run: { font: F, size: 22 } } } }, sections: [{ properties: { page: { size: { width: 11906, height: 16838 }, margin: { top: 1440, bottom: 1440, left: 1440, right: 1440 } } }, children: c }] });
Packer.toBuffer(doc).then(b => { fs.writeFileSync(spec.out, b); console.log('OK', spec.out); });
