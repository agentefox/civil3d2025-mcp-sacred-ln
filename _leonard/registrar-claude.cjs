// Registra civil3d-sacred en claude_desktop_config.json con la configuracion optimizada (Ing. Leonard Natividad)
const fs = require('fs');
const [cfg, nodeExe, index] = process.argv.slice(2);
let j = {};
if (fs.existsSync(cfg)) { const t = fs.readFileSync(cfg, 'utf8').replace(/^\uFEFF/, ''); if (t.trim()) j = JSON.parse(t); }
j.mcpServers = j.mcpServers || {};
j.mcpServers['civil3d-sacred'] = {
  command: nodeExe,
  args: [index],
  env: {
    CIVIL3D_PORT: '8081',
    CIVIL3D_LOG_LEVEL: 'warn',
    CIVIL3D_APPROVAL_MODE: 'disabled',
    CIVIL3D_COMPACT: 'true',
    CIVIL3D_TOOLS: [
      'civil3d_health', 'civil3d_drawing', 'civil3d_surface', 'civil3d_alignment', 'civil3d_profile',
      'civil3d_corridor', 'civil3d_section', 'civil3d_assembly', 'civil3d_point', 'civil3d_grading',
      'civil3d_parcel', 'civil3d_geometry', 'civil3d_intersection', 'civil3d_pipe',
      // v1.10.0 (menos tokens): civil3d_sac, civil3d_superelevation y civil3d_quantity_takeoff quedan fuera
      // (~6 KB de esquema en cada turno). Para usarlos, agregarlos aqui y correr REGISTRAR-MCPS.
    ].join(','),
    CIVIL3D_FILE_ROOTS: 'D:\\ICIP;D:\\MCP',
  },
};
fs.writeFileSync(cfg, JSON.stringify(j, null, 2));
console.log('Registrado en ' + cfg);
