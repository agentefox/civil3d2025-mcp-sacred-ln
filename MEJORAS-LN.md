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
- v1.10.0: la salida compacta quita campos null, "", [] y {}; descripciones de parcel, grading, drawing y
  corridor acortadas; `civil3d_sac`, `civil3d_superelevation` y `civil3d_quantity_takeoff` fuera de la lista
  por defecto. Esquemas publicados: 35.5 KB -> 28.9 KB (-18 %) con las acciones nuevas incluidas.

## v1.10.0 (27/12/2026) - Evaluacion Final
- `civil3d_drawing task_sheet`: lamina en layout (A4-A1) con viewport a escala conocida (1:75 ... 1:5000,
  CustomScale = 1000/n y escala de anotacion 1:n), cajetin, tabla (fila 0 encabezado), notas, norte y escala
  grafica, en tres pasadas (layout + impresion; layout actual; contenido). Devuelve la ventana del modelo.
- `civil3d_drawing task_plot`: imprime el layout a PDF con PublishEngine (DWG To PDF, papel ISO full bleed,
  PlotType.Layout, 1:1, sin giro, BACKGROUNDPLOT=0). SetPlotOrigin/SetPlotCentered no se usan (eInvalidInput).
- `civil3d_parcel from_objects`: dos pasadas; la segunda aplica style, areaLabelStyle, etiquetas y numeracion a
  las parcelas nuevas (antes quedaban "Open Space"). Avisa si alguna no tomo el estilo.
- `civil3d_parcel segment_labels`: los segmentos cerrados (polilinea cerrada convertida) se etiquetan con
  `_AddParcelSegmentLabels` en el AreaSelectionLabelLocation de cada parcela interior (useCommand, por defecto
  true); los abiertos con ParcelSegmentLabel.Create. Un error ya no corta todo: queda en `failed`.
- `civil3d_parcel renumber`: `sequence` con el orden explicito (nombre, numero o handle); el resto sigue despues.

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

## v1.5.0 (02/12/2026) - tareas S7 y S8
- `civil3d_parcel` accion `from_objects` (= Create Parcel from Objects): convierte lineas, arcos y
  polilineas en segmentos de parcela de un emplazamiento (lo crea si no existe) y devuelve cada
  parcela nueva con area y perimetro. Por defecto toma todo el espacio modelo; filtra por `layer` o
  `handles`; `eraseExisting`, `style`, `areaLabelStyle`. Usa COM `ParcelSegments.AddFromEntity`
  (`CivilCom.cs`), porque la API .NET de 2025 no crea parcelas desde objetos.
- `civil3d_parcel create` con `sourceHandle` o `points` ya crea la parcela (respaldo COM).
- Perimetro de parcelas (`list`, `get`, `report`): se mide con `Parcel.BaseCurve` (antes null).
- `site_create` / `site_list`: modo de visualizacion y contadores de parcela por COM
  (`AeccSite.DisplayMode` 1 = UseElevation, 2 = FlattenToElevation; `NextAutoCounterParcel`,
  `NextManualCounterParcel`). La cota del emplazamiento no esta expuesta ni por COM.
- `civil3d_drawing` acciones `task_prepare` (copia el DWG del docente a la carpeta de entrega con
  el nombre pedido y lo abre) y `task_pack` (zip de la carpeta de entrega + SHA-256 para Gmail).

## v1.6.0 (07/12/2026) - Evaluacion Parcial (LC-12 y parcelas)
- Cola: vigilancia de tiempo en `CivilExecution` (105 s, variable `C3D_SACRED_TIMEOUT_S`). Una operacion
  que no responde devuelve `CIVIL3D.TIMEOUT` y libera la cola (antes `taskPrepare` quedo colgado 29 min
  y bloqueo `command`, `from_objects` y `list`).
- Sin dibujos abiertos: las acciones de dibujo fallan al instante con `CIVIL3D.NO_DRAWING`; abrir y cerrar
  documentos se hace en el contexto de aplicacion (evento Idle).
- `civil3d_drawing`: `task_prepare` abre por Idle (el dibujo ya no queda sin pestana); acciones nuevas
  `open`, `close` y `task_cleanup` (borra .bak/.dwl u otros archivos de la carpeta de entrega);
  `task_pack` limpia antes por defecto (`clean`).
- `civil3d_grading feature_line_label_segments`: si solo se pide `lineStyle` ya no cae en el estilo por
  defecto ("Bearing Only"); verifica y corrige el estilo de cada etiqueta y devuelve `appliedLineStyle`.
- `civil3d_grading feature_line_offset_pis`: mueve PI en perpendicular a la cuerda de sus vecinos
  (hacia afuera por defecto; por defecto los PI impares = los insertados en puntos medios).
- `civil3d_parcel linework_check`: huecos, sobresalidos, vertices duplicados y cruces de las lineas de
  una capa antes de crear parcelas; `fix=true` recorta, prolonga y limpia. `ready=true` = todo cerrado.
- `civil3d_parcel from_objects`: `lineLabelStyle`/`curveLabelStyle` agregan las etiquetas de segmento
  (como "Automatically add segment labels") y `renumber` numera desde 1.
- `civil3d_parcel renumber` (horario/antihorario/norte-sur, desde la parcela mas al norte o `start`;
  fija el contador del emplazamiento por COM), `segment_labels` y `labels_declutter` (escala de
  anotacion y desplazamiento de etiquetas superpuestas con linea guia).

## Herramientas de entrega (12/12/2026, tareas S9.1 y S10)
- `_leonard/informe/informe.cjs`: tema del documento en Arial (sin Calibri en lineas vacias ni imagenes),
  alto maximo de figura `maxH` (280 px por defecto, dos figuras por hoja sin media hoja en blanco),
  `h2` por figura y `pdf: true` para exportar el PDF con LibreOffice (avisa si falta la fuente Arial).
- `_leonard/entregar-rar.bat`: empaqueta en `.rar` (WinRAR) el DWG, el Word y el PDF de la carpeta
  indicada en `D:\MCP\entrega.txt`, sin .bak ni .dwl; no borra nada; log en `D:\MCP\entrega.log`.

## v1.7.0 (12/12/2026) - menos llamadas y menos tokens en tareas
- `civil3d_drawing task_summary`: en una llamada, superficies, alineamientos con perfiles y vistas,
  ensamblajes, obras lineales (lineas base, regiones, frecuencia, objetivos), redes con tubos
  (tamano, material, longitud, pendiente), emplazamientos (parcelas y lineas caracteristicas) y puntos.
  Reemplaza las consultas C# escritas en cada tarea.
- `civil3d_corridor create`: Create Corridor en una llamada (name, alignment, profile, assemblyName,
  surface, style, layer, frequency, rebuild). Frecuencias y capa de la configuracion del dibujo, como el
  cuadro; objetivo de superficie en todos los subensamblajes. Probado contra el resultado del cuadro (S9.1).
- `civil3d_pipe set_part_data`: cambia un dato de Part Data (Material por
  defecto) de toda una red o de tubos indicados, con antes/despues (S10). `civil3d_pipe` pasa a
  la lista de herramientas publicadas (correr `D:\MCP\REGISTRAR-MCPS.bat` una vez).
- `civil3d_drawing task_pack`: por defecto cierra y guarda los dibujos abiertos de la carpeta, borra
  .bak/.dwl, empaqueta en .rar con WinRAR (`format: "zip"` para zip) y devuelve sha256 y
  `gmailAttachable` (hasta 7.5 MB). Ya no hace falta `entregar-rar.bat` ni abrir otro dibujo.
- `civil3d_drawing task_fonts`: copia Arial a `D:\MCP\fonts` para generar el PDF del Word con Arial real.

## v1.8.0 (13/12/2026) - civil3d_sac: Subassembly Composer sin interfaz
- Herramienta nueva `civil3d_sac` (solo servidor, sin plugin): `src/tools/domains/sacDomain.ts` y
  `src/utils/sacPackage.ts` (ZIP propio con zlib, sin dependencias).
- `build`: escribe el .pkt completo en una llamada (name, description, version, steps: point {number,
  geometry = DeltaXAndDeltaY por defecto, deltaX, deltaY (numero o expresion), from, args} y link
  {number, start, end}); valida referencias y relee el archivo. `add`: agrega pasos a un .pkt (si solo
  tiene puntos y links). `get`: lista puntos, links y otros elementos, con avisos. `open`: abre Composer.
- Formato tomado del .pkt de la S12 guardado por Composer 2025 (13.7.1519.0). Probado: el .pkt generado
  para S12 es equivalente al de Composer, y uno con P2 y P3 desde otro punto (From Point) abre en
  Composer con la vista previa y las propiedades correctas.
- Pendiente: otros tipos de geometria (Slope and Delta X, etc.), codigos, parametros de entrada y
  objetivos: hace falta un .pkt guardado por Composer con cada uno para copiar su formato.

## v1.9.0 (15/12/2026) - civil3d_sac: puntos auxiliares, objetivos y parametros
- Pasos `auxpoint` (Auxiliary Point, CreateAuxPoint) y geometria `SlopeToSurface` en point/auxpoint: `slope` (-0.1 o "-10%"), `surface`, `reverse`.
- `link`: Add Link to From Point (por defecto AL<n> en auxpoint con from).
- `targets` (Target Parameters, tipo Surface) e `inputs` (Input/Output Parameters, Double Input con default) en build y add; `get` los lista.
- Argumentos tipados (Double, Boolean, SurfaceTarget) y lectura de .pkt con puntos auxiliares.
- Verificado contra los .pkt guardados por Composer 2025 en las tareas S13 (P1, AP1 Slope to Surface -10 % a Surface) y S14 (Distancia_Horizontal Double Input 5): mismo contenido.
