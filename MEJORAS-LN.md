# civil3d2025-mcp-sacred-ln - mejoras de Ing. Leonard Natividad

Version mejorada de [Sacred-G/Civil3D-mcp](https://github.com/Sacred-G/Civil3D-mcp) (licencia MIT) para Civil 3D 2025 Metric.
El plugin se compila para `net10.0-windows` y el DLL se firma con el certificado "Ing. Leonard Natividad".

## Compilar e instalar
- `build.bat` (o `_leonard\build.ps1`): compila servidor y plugin, instala el bundle
  `%APPDATA%\Autodesk\ApplicationPlugins\Civil3dMcpSacred.bundle` con nombre de DLL versionado
  (evita el bloqueo del DLL anterior) y lo firma con `_leonard\firmar.ps1`.
- `_leonard\optimizar.bat`: compila y registra el servidor en Claude Desktop con la configuracion optimizada.
- `_leonard\reiniciar.bat`: compila, cierra Civil 3D y lo reabre con el ultimo dibujo (`D:\MCP\ultimo-dwg.txt`).
- Las referencias de Autodesk van en `C_References\` (no se suben al repositorio).

## Convivencia con civil3d2025-mcp-ln
- Puerto **8081** (el 8080 es de civil3d2025-mcp-ln).
- DLL `Civil3DMcpSacred` y comandos `C3DSACREDSTART`, `C3DSACREDSTOP`, `C3DSACREDSTATUS`.

## Herramientas nuevas
- `civil3d_grading`: `site_list`, `site_create`, `feature_line_from_object`, `feature_line_insert_pi`,
  `feature_line_insert_midpoints`, `feature_line_set_elevations`; `createFeatureLine` acepta `siteName`.
- `civil3d_drawing`: `command` (comandos o AutoLISP en la linea de comandos).
- Plugin: `SiteCommands.cs`, `FeatureLineEditCommands.cs` (InsertPIPoint tipado con respaldo por reflexion).

## Rendimiento y tokens
Variables de entorno del servidor:
- `CIVIL3D_COMPACT=true`: respuestas solo en texto, numeros a 4 decimales, sin outputSchema.
- `CIVIL3D_TOOLS`: lista de herramientas a publicar.
- `CIVIL3D_APPROVAL_MODE=disabled`: sin tokens de aprobacion.
- `CIVIL3D_PORT=8081`.

## Correcciones
- Esquemas con tuplas reemplazados por arreglos de longitud 2 (parcel, section).
- Estilo de feature line opcional.

## v1.4.0 (01/12/2026) - tareas en una sola llamada
- `civil3d_parcel` accion `inverse`: tabla del analisis inverso de Parcel Properties > Analysis
  (curso/rumbo, norte, este y longitud por segmento; curvas con radio, delta y cuerda).
  Si el dibujo tiene una sola parcela no hace falta indicar nombre.
- `civil3d_grading` accion `feature_line_segments`: todos los segmentos (linea/arco, longitud 2D,
  pendiente) y los lados rectos agrupados aunque los corten puntos de elevacion.
- `civil3d_grading` accion `feature_line_label_segments`: etiquetas de segmento con estilo de linea
  y de curva; `mode=straight_sides` pone una etiqueta al centro de cada lado recto.
- `_leonard/informe/informe.cjs`: genera el Word de la tarea desde un JSON (formato acordado).
- `_leonard/actualizar.bat`: git pull + compilar + firmar + instalar.
