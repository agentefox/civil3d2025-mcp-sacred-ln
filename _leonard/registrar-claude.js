// Agrega civil3d-sacred a claude_desktop_config.json sin romper el resto
const fs = require('fs');
const [cfg, nodeExe, index] = process.argv.slice(2);
let j = {};
if (fs.existsSync(cfg)) { const t = fs.readFileSync(cfg, 'utf8').replace(/^\uFEFF/, ''); if (t.trim()) j = JSON.parse(t); }
j.mcpServers = j.mcpServers || {};
j.mcpServers['civil3d-sacred'] = { command: nodeExe, args: [index], env: { CIVIL3D_PORT: '8080', CIVIL3D_LOG_LEVEL: 'info' } };
fs.writeFileSync(cfg, JSON.stringify(j, null, 2));
console.log('   Registrado en ' + cfg);
