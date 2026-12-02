# Mejoras pendientes (se revisa al terminar cada tarea) - Ing. Leonard Natividad

Regla: si en una tarea o trabajo hubo que escribir C# a mano, repetir llamadas o corregir errores,
se anota aqui y se convierte en accion del MCP. Al cerrar cada mejora: commit, push y en la PC
`D:\MCP\ACTUALIZAR-MCPS.bat`.

## Abiertas
- [ ] Probar `civil3d_parcel inverse` con la parcela de la Sesion 6 (PC de casa). Esperado: Segment #1 N3° 48' 55"W 90.576 m; Segment #2 N24° 39' 44"E 155.545 m.
- [ ] Cota del emplazamiento (siteElevation): no esta en Site (.NET) ni en AeccSite (COM).
- [ ] Probar `civil3d_parcel create` con `points` (polilinea temporal + COM dentro de la misma transaccion).
- [ ] Accion para extraer .rar/.zip de la tarea sin .bat intermedio.

## Hechas
- v1.5.0: parcel from_objects (S7), create con respaldo COM, perimetro de parcelas, site displayMode/contadores por COM, drawing task_prepare y task_pack.
- v1.4.0: parcel inverse, feature_line_segments, feature_line_label_segments, generador de informes, actualizar.bat.
- v1.4.0: puerto por defecto 8081; error de estilo de etiqueta con la lista de estilos disponibles.
- v2.3.0 (civil3d2025-mcp-ln): atajos en scripts, alias de nombres ambiguos, cierre de acad zombi, NameOf robusto.
