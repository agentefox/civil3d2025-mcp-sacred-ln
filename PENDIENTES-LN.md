# Mejoras pendientes (se revisa al terminar cada tarea) - Ing. Leonard Natividad

Regla: si en una tarea o trabajo hubo que escribir C# a mano, repetir llamadas o corregir errores,
se anota aqui y se convierte en accion del MCP. Al cerrar cada mejora: commit, push y en la PC
`D:\MCP\ACTUALIZAR-MCPS.bat`.

## Abiertas
- [ ] `civil3d_parcel create` no crea parcelas (desde puntos ni desde polilinea). Revisar ParcelEditingCommands.
- [ ] Probar `civil3d_parcel inverse` con la parcela de la Sesion 6 (PC de casa). Esperado: Segment #1 N3° 48' 55"W 90.576 m; Segment #2 N24° 39' 44"E 155.545 m.
- [ ] `site_create`: displayMode y contadores de parcela devuelven null (nombres de propiedad en SiteCommands.cs).
- [ ] Accion para copiar el DWG del docente a la carpeta de entrega y abrirlo (hoy: civil3d_execute + civil3d_open).
- [ ] Accion para extraer .rar/.zip de la tarea sin .bat intermedio.

## Hechas
- v1.4.0: parcel inverse, feature_line_segments, feature_line_label_segments, generador de informes, actualizar.bat.
- v1.4.0: puerto por defecto 8081; error de estilo de etiqueta con la lista de estilos disponibles.
- v2.3.0 (civil3d2025-mcp-ln): atajos en scripts, alias de nombres ambiguos, cierre de acad zombi, NameOf robusto.
