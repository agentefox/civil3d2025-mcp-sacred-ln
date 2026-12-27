# Mejoras pendientes (se revisa al terminar cada tarea) - Ing. Leonard Natividad

Regla: si en una tarea o trabajo hubo que escribir C# a mano, repetir llamadas o corregir errores,
se anota aqui y se convierte en accion del MCP. Al cerrar cada mejora: commit, push y en la PC
`D:\MCP\ACTUALIZAR-MCPS.bat`.

## Abiertas
- [ ] Probar `civil3d_parcel inverse` con la parcela de la Sesion 6 (PC de casa). Esperado: Segment #1 N3° 48' 55"W 90.576 m; Segment #2 N24° 39' 44"E 155.545 m.
- [ ] Cota del emplazamiento (siteElevation): no esta en Site (.NET) ni en AeccSite (COM).
- [ ] Probar `civil3d_parcel create` con `points` (polilinea temporal + COM dentro de la misma transaccion).
- [ ] Accion para extraer .rar/.zip de la tarea sin .bat intermedio.

- [ ] Probar en PC v1.6.0: task_prepare sin dibujos abiertos, TIMEOUT de la cola, linework_check con la lotizacion de la Evaluacion Parcial, renumber, labels_declutter, feature_line_offset_pis (LC-12).
- [ ] Quitar vertices casi colineales de segmentos de parcela (la API .NET no edita ParcelSegment: rehacer desde polilineas).
- [ ] civil3d_health del plugin: mostrar operaciones abandonadas por TIMEOUT.

- [ ] Probar en PC v1.10.0 (no se compila en la nube): task_sheet + task_plot con PREGUNTA_NATIVIDAD_OBREGON.dwg
  (centro 312520,23922, 1:1250), from_objects con style Single-Family, segment_labels con segmento cerrado
  (`D:\MCP\prueba\prueba_ef_parcelas.dwg`) y renumber con sequence.

## Hechas
- v1.10.0: task_sheet, task_plot, from_objects en dos pasadas, segment_labels con segmentos cerrados, renumber sequence, salida y esquemas mas compactos.
- v1.6.0: cola con TIMEOUT, apertura por Idle, open/close/task_cleanup, estilo de feature_line_label_segments, feature_line_offset_pis, parcel linework_check/renumber/segment_labels/labels_declutter, from_objects con etiquetas y numeracion.
- v1.5.0: parcel from_objects (S7), create con respaldo COM, perimetro de parcelas, site displayMode/contadores por COM, drawing task_prepare y task_pack.
- v1.4.0: parcel inverse, feature_line_segments, feature_line_label_segments, generador de informes, actualizar.bat.
- v1.4.0: puerto por defecto 8081; error de estilo de etiqueta con la lista de estilos disponibles.
- v2.3.0 (civil3d2025-mcp-ln): atajos en scripts, alias de nombres ambiguos, cierre de acad zombi, NameOf robusto.
