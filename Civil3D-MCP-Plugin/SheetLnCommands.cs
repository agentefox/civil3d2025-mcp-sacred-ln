using System.Text.Json.Nodes;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.PlottingServices;
using App = Autodesk.AutoCAD.ApplicationServices.Application;
using AcTable = Autodesk.AutoCAD.DatabaseServices.Table;

namespace Civil3DMcpPlugin;

/// <summary>
/// v1.10.0 (Evaluacion Final, 12/2026) - laminas hechas como en el curso: layout con viewport a una escala
/// conocida, cajetin, tabla, notas, norte y escala grafica (task_sheet), e impresion del layout a PDF con
/// PublishEngine (task_plot). Todo verificado antes con civil3d_execute en Civil 3D 2025.
/// civil3d2025-mcp-sacred-ln - Ing. Leonard Natividad.
/// </summary>
public static class SheetLnCommands
{
  private static readonly int[] Scales = { 75, 100, 125, 200, 250, 500, 750, 1000, 1250, 2000, 2500, 5000 };

  private static (double W, double H, string Media) Paper(string? paper) => (paper ?? "A3").ToUpperInvariant() switch
  {
    "A4" => (297, 210, "ISO_full_bleed_A4_(297.00_x_210.00_MM)"),
    "A2" => (594, 420, "ISO_full_bleed_A2_(594.00_x_420.00_MM)"),
    "A1" => (841, 594, "ISO_full_bleed_A1_(841.00_x_594.00_MM)"),
    _ => (420, 297, "ISO_full_bleed_A3_(420.00_x_297.00_MM)"),
  };

  private const string Device = "DWG To PDF.pc3";
  private const string TextStyleName = "Arial-Lamina";

  // ------------------------------------------------------------------ taskSheet
  // { layout = "L-01", center: [x,y] (modelo), scale: n (1:n), paper = A3, title?, subtitle?, author?, sheet?, date?,
  //   tableTitle?, table?: string[][] (fila 0 = encabezado), notes?: string[], north = true, scaleBar = true, replace = true }
  public static async Task<object?> TaskSheetAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetOptionalString(parameters, "layout") ?? "L-01";
    var scale = PluginRuntime.GetRequiredInt(parameters, "scale");
    if (!Scales.Contains(scale))
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Escala 1:{scale} no permitida. Use: {string.Join(", ", Scales)}.");
    if (PluginRuntime.GetParameter(parameters, "center") is not JsonArray ca || ca.Count != 2)
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "center debe ser [x, y] del modelo.");
    var center = new Point2d(ca[0]!.GetValue<double>(), ca[1]!.GetValue<double>());
    var paperName = (PluginRuntime.GetOptionalString(parameters, "paper") ?? "A3").ToUpperInvariant();
    var (W, H, media) = Paper(paperName);
    var replace = PluginRuntime.GetOptionalBool(parameters, "replace") ?? true;
    var title = PluginRuntime.GetOptionalString(parameters, "title");
    var subtitle = PluginRuntime.GetOptionalString(parameters, "subtitle");
    var author = PluginRuntime.GetOptionalString(parameters, "author");
    var sheet = PluginRuntime.GetOptionalString(parameters, "sheet") ?? name;
    var date = PluginRuntime.GetOptionalString(parameters, "date") ?? DateTime.Now.ToString("dd/MM/yyyy");
    var tableTitle = PluginRuntime.GetOptionalString(parameters, "tableTitle");
    var north = PluginRuntime.GetOptionalBool(parameters, "north") ?? true;
    var scaleBar = PluginRuntime.GetOptionalBool(parameters, "scaleBar") ?? true;
    var rows = new List<List<string>>();
    if (PluginRuntime.GetParameter(parameters, "table") is JsonArray ta)
      foreach (var r in ta.OfType<JsonArray>()) rows.Add(r.Select(c => c?.ToString() ?? "").ToList());
    var notes = new List<string>();
    if (PluginRuntime.GetParameter(parameters, "notes") is JsonArray na)
      foreach (var n in na) { var t = n?.ToString(); if (!string.IsNullOrWhiteSpace(t)) notes.Add(t); }

    var warnings = new List<string>();

    // 1) layout y configuracion de impresion (dispositivo, papel, 1:1, sin giro)
    await CivilExecution.WriteAsync<object?>((doc, civilDoc, db, tr) =>
    {
      var lm = LayoutManager.Current;
      if (lm.LayoutExists(name))
      {
        if (!replace) throw new JsonRpcDispatchException("CIVIL3D.CONFLICT", $"El layout '{name}' ya existe (replace=false).");
        if (string.Equals(lm.CurrentLayout, name, StringComparison.OrdinalIgnoreCase)) lm.CurrentLayout = "Model";
        lm.DeleteLayout(name);
      }
      var layId = lm.CreateLayout(name);
      var lay = (Layout)tr.GetObject(layId, OpenMode.ForWrite);
      ApplyPlotSettings(lay, media, Device, warnings);
      return null;
    });

    // 2) el layout tiene que ser el actual para crear y encender el viewport (si no: eNotInPaperspace)
    await CivilExecution.WriteAsync<object?>((doc, civilDoc, db, tr) => { LayoutManager.Current.CurrentLayout = name; return null; });

    // 3) contenido de la lamina en milimetros desde la esquina del papel
    return await CivilExecution.WriteAsync<object?>((doc, civilDoc, db, tr) =>
    {
      var k = W / 420.0;
      var m = 10 * k;
      var band = 35 * k;
      var panelX = 280 * k;
      var lay = (Layout)tr.GetObject(LayoutManager.Current.GetLayoutId(name), OpenMode.ForRead);
      var btr = (BlockTableRecord)tr.GetObject(lay.BlockTableRecordId, OpenMode.ForWrite);

      // borrar lo que el layout traiga (viewport por defecto), menos el viewport del espacio papel
      var firstVp = true;
      foreach (ObjectId id in btr)
      {
        var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
        if (e is Viewport && firstVp) { firstVp = false; continue; }
        e.UpgradeOpen(); e.Erase();
      }

      var styleId = EnsureTextStyle(db, tr);
      void Add(Entity e) { e.Layer = "0"; btr.AppendEntity(e); tr.AddNewlyCreatedDBObject(e, true); }
      void Rect(double x0, double y0, double x1, double y1, double width = 0)
      {
        var pl = new Polyline();
        pl.AddVertexAt(0, new Point2d(x0, y0), 0, width, width);
        pl.AddVertexAt(1, new Point2d(x1, y0), 0, width, width);
        pl.AddVertexAt(2, new Point2d(x1, y1), 0, width, width);
        pl.AddVertexAt(3, new Point2d(x0, y1), 0, width, width);
        pl.Closed = true;
        Add(pl);
      }
      void Line2(double x0, double y0, double x1, double y1) => Add(new Line(new Point3d(x0, y0, 0), new Point3d(x1, y1, 0)));
      void Txt(string s, double x, double y, double h, double width, AttachmentPoint at = AttachmentPoint.TopLeft)
      {
        var mt = new MText { Contents = s, Location = new Point3d(x, y, 0), TextHeight = h, Width = width, Attachment = at, TextStyleId = styleId };
        Add(mt);
      }

      // marco, cajetin y panel derecho
      Rect(m, m, W - m, H - m, 0.5 * k);
      Line2(m, m + band, W - m, m + band);
      var c1 = 200 * k; var c2 = 330 * k;
      Line2(c1, m, c1, m + band);
      Line2(c2, m, c2, m + band);
      Line2(panelX, m + band, panelX, H - m);

      var pad = 3 * k;
      Txt((title ?? "LÁMINA") + (string.IsNullOrWhiteSpace(subtitle) ? "" : "\\P{\\H0.7x;" + subtitle + "}"), m + pad, m + band - pad, 5 * k, c1 - m - 2 * pad);
      Txt((string.IsNullOrWhiteSpace(author) ? "" : author + "\\P") + "Fecha: " + date, c1 + pad, m + band - pad, 3 * k, c2 - c1 - 2 * pad);
      Txt($"Lámina: {sheet}\\PEscala: 1:{scale}\\PFormato: {paperName}", c2 + pad, m + band - pad, 3 * k, W - m - c2 - 2 * pad);

      // viewport a escala
      var g = 4 * k;
      double vx0 = m + g, vx1 = panelX - g, vy0 = m + band + g, vy1 = H - m - g;
      var vp = new Viewport
      {
        CenterPoint = new Point3d((vx0 + vx1) / 2, (vy0 + vy1) / 2, 0),
        Width = vx1 - vx0,
        Height = vy1 - vy0,
      };
      Add(vp);
      vp.ViewDirection = Vector3d.ZAxis;
      vp.ViewTarget = Point3d.Origin;
      vp.ViewCenter = center;
      vp.CustomScale = 1000.0 / scale;   // papel en mm, modelo en metros
      try { vp.AnnotationScale = GetAnnotationScale(db, scale); } catch (Exception ex) { warnings.Add("Escala de anotacion: " + ex.Message); }
      try { vp.On = true; } catch (Exception ex) { warnings.Add("Encender viewport: " + ex.Message); }
      vp.Locked = true;
      var halfW = vp.Width * scale / 2000.0; var halfH = vp.Height * scale / 2000.0;

      // tabla
      var px = panelX + 5 * k; var pw = W - m - 5 * k - px; var top = H - m - 7 * k;
      var y = top;
      if (rows.Count > 0)
      {
        var cols = rows.Max(r => r.Count);
        var tb = new AcTable { TableStyle = db.Tablestyle, Position = new Point3d(px, y, 0) };
        tb.SetSize(rows.Count + 1, cols);
        var rh = 6.5 * k;
        for (var r = 0; r <= rows.Count; r++) tb.Rows[r].Height = rh;
        var firstW = cols == 1 ? pw : pw * 0.43;
        for (var c = 0; c < cols; c++) tb.Columns[c].Width = c == 0 ? firstW : (pw - firstW) / (cols - 1);
        tb.Cells[0, 0].TextString = tableTitle ?? "CUADRO";
        if (cols > 1) tb.MergeCells(CellRange.Create(tb, 0, 0, 0, cols - 1));
        for (var r = 0; r < rows.Count; r++)
          for (var c = 0; c < cols; c++)
            tb.Cells[r + 1, c].TextString = c < rows[r].Count ? rows[r][c] : "";
        for (var r = 0; r <= rows.Count; r++)
          for (var c = 0; c < cols; c++)
          {
            var cell = tb.Cells[r, c];
            cell.TextHeight = (r <= 1 ? 2.5 : 2.2) * k;
            cell.TextStyleId = styleId;
            cell.Alignment = CellAlignment.MiddleCenter;
          }
        Add(tb);
        tb.GenerateLayout();
        y -= (rows.Count + 1) * rh + 8 * k;
      }

      // notas
      if (notes.Count > 0)
      {
        var body = "NOTAS:" + string.Concat(notes.Select((n, i) => $"\\P{i + 1}. {n}"));
        Txt(body, px, y, 2.5 * k, pw);
      }

      // escala grafica
      if (scaleBar)
      {
        var target = 16 * k * scale / 1000.0;
        var seg = Nice(target);
        var segPaper = seg * 1000.0 / scale;
        var n = 5;
        while (n > 2 && n * segPaper > pw - 15 * k) n--;
        var x0 = px + 5 * k; var y0 = m + band + 18 * k; var bh = 2 * k;
        Txt($"ESCALA GRÁFICA 1:{scale}", x0, y0 + bh + 8 * k, 2.5 * k, pw);
        for (var i = 0; i < n; i++)
        {
          var a = x0 + i * segPaper;
          if (i % 2 == 0) Add(new Solid(new Point3d(a, y0, 0), new Point3d(a + segPaper, y0, 0), new Point3d(a, y0 + bh, 0), new Point3d(a + segPaper, y0 + bh, 0)));
          Rect(a, y0, a + segPaper, y0 + bh);
        }
        for (var i = 0; i <= n; i++)
          Txt(Fmt(seg * i) + (i == n ? " m" : ""), x0 + i * segPaper, y0 + bh + 4 * k, 2 * k, 20 * k, AttachmentPoint.TopCenter);
      }

      // norte
      if (north)
      {
        var nx = W - m - 13 * k; var ny = m + band + 25 * k;
        Add(new Solid(new Point3d(nx, ny + 8 * k, 0), new Point3d(nx - 4 * k, ny - 6 * k, 0), new Point3d(nx, ny - 3 * k, 0)));
        var pl = new Polyline();
        pl.AddVertexAt(0, new Point2d(nx, ny + 8 * k), 0, 0, 0);
        pl.AddVertexAt(1, new Point2d(nx + 4 * k, ny - 6 * k), 0, 0, 0);
        pl.AddVertexAt(2, new Point2d(nx, ny - 3 * k), 0, 0, 0);
        pl.AddVertexAt(3, new Point2d(nx - 4 * k, ny - 6 * k), 0, 0, 0);
        pl.Closed = true;
        Add(pl);
        Txt("N", nx, ny + 14 * k, 4 * k, 10 * k, AttachmentPoint.TopCenter);
      }

      return new Dictionary<string, object?>
      {
        ["layout"] = name,
        ["paper"] = paperName,
        ["scale"] = $"1:{scale}",
        ["modelWindow"] = new[] { Math.Round(center.X - halfW, 2), Math.Round(center.Y - halfH, 2), Math.Round(center.X + halfW, 2), Math.Round(center.Y + halfH, 2) },
        ["tableRows"] = rows.Count,
        ["notes"] = notes.Count,
        ["warnings"] = warnings,
      };
    });
  }

  // ------------------------------------------------------------------ taskPlot
  // { layout = "L-01", output: "...pdf", paper = A3, device = "DWG To PDF.pc3" }
  public static Task<object?> TaskPlotAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetOptionalString(parameters, "layout") ?? "L-01";
    var output = PluginRuntime.GetRequiredString(parameters, "output");
    if (!output.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) output += ".pdf";
    var (_, _, media) = Paper(PluginRuntime.GetOptionalString(parameters, "paper"));
    var device = PluginRuntime.GetOptionalString(parameters, "device") ?? Device;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, db, tr) =>
    {
      var lm = LayoutManager.Current;
      if (!lm.LayoutExists(name)) throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"No existe el layout '{name}'.");
      if (PlotFactory.ProcessPlotState != ProcessPlotState.NotPlotting)
        throw new JsonRpcDispatchException("CIVIL3D.CONFLICT", "Hay otra impresion en curso.");
      var layId = lm.GetLayoutId(name);
      var lay = (Layout)tr.GetObject(layId, OpenMode.ForRead);
      var warnings = new List<string>();
      var ps = new PlotSettings(lay.ModelType);
      ps.CopyFrom(lay);
      ApplyPlotSettings(ps, media, device, warnings);

      var pi = new PlotInfo { Layout = layId, OverrideSettings = ps };
      new PlotInfoValidator { MediaMatchingPolicy = MatchingPolicy.MatchEnabled }.Validate(pi);

      var dir = Path.GetDirectoryName(output);
      if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
      var bg = App.GetSystemVariable("BACKGROUNDPLOT");
      App.SetSystemVariable("BACKGROUNDPLOT", 0);
      try
      {
        using var pe = PlotFactory.CreatePublishEngine();
        using var ppd = new PlotProgressDialog(false, 1, true);
        ppd.OnBeginPlot();
        ppd.IsVisible = false;
        pe.BeginPlot(ppd, null);
        pe.BeginDocument(pi, doc.Name, null, 1, true, output);
        ppd.OnBeginSheet();
        pe.BeginPage(new PlotPageInfo(), pi, true, null);
        pe.BeginGenerateGraphics(null);
        pe.EndGenerateGraphics(null);
        pe.EndPage(null);
        ppd.OnEndSheet();
        pe.EndDocument(null);
        ppd.OnEndPlot();
        pe.EndPlot(null);
      }
      finally { App.SetSystemVariable("BACKGROUNDPLOT", bg); }

      var fi = new FileInfo(output);
      return new Dictionary<string, object?>
      {
        ["layout"] = name,
        ["output"] = output,
        ["exists"] = fi.Exists,
        ["bytes"] = fi.Exists ? fi.Length : null,
        ["media"] = media,
        ["warnings"] = warnings,
      };
    });
  }

  // ------------------------------------------------------------------ helpers
  // SetPlotOrigin y SetPlotCentered dan eInvalidInput con DWG To PDF: no se usan.
  private static void ApplyPlotSettings(PlotSettings ps, string media, string device, List<string> warnings)
  {
    var psv = PlotSettingsValidator.Current;
    void Try(string what, Action a) { try { a(); } catch (Exception ex) { warnings.Add($"{what}: {ex.Message}"); } }
    Try("Dispositivo", () => psv.SetPlotConfigurationName(ps, device, media));
    Try("Listas", () => psv.RefreshLists(ps));
    Try("Papel", () => psv.SetCanonicalMediaName(ps, media));
    Try("Unidades", () => psv.SetPlotPaperUnits(ps, PlotPaperUnit.Millimeters));
    Try("Tipo", () => psv.SetPlotType(ps, Autodesk.AutoCAD.DatabaseServices.PlotType.Layout));
    Try("Giro", () => psv.SetPlotRotation(ps, PlotRotation.Degrees000));
    Try("Escala", () => { psv.SetUseStandardScale(ps, true); psv.SetStdScaleType(ps, StdScaleType.StdScale1To1); });
  }

  private static ObjectId EnsureTextStyle(Database db, Transaction tr)
  {
    var tst = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
    if (tst.Has(TextStyleName)) return tst[TextStyleName];
    tst.UpgradeOpen();
    var rec = new TextStyleTableRecord { Name = TextStyleName, Font = new Autodesk.AutoCAD.GraphicsInterface.FontDescriptor("Arial", false, false, 0, 0) };
    var id = tst.Add(rec);
    tr.AddNewlyCreatedDBObject(rec, true);
    return id;
  }

  private static AnnotationScale GetAnnotationScale(Database db, int scale)
  {
    var coll = db.ObjectContextManager.GetContextCollection("ACDB_ANNOTATIONSCALES");
    var nm = $"1:{scale}";
    if (coll.HasContext(nm)) return (AnnotationScale)coll.GetContext(nm);
    var asc = new AnnotationScale { Name = nm, PaperUnits = 1, DrawingUnits = scale / 1000.0 };
    coll.AddContext(asc);
    return (AnnotationScale)coll.GetContext(nm);
  }

  private static double Nice(double v)
  {
    var p = Math.Pow(10, Math.Floor(Math.Log10(v)));
    foreach (var f in new[] { 1, 2, 2.5, 5, 10 }) if (f * p >= v * 0.8) return f * p;
    return 10 * p;
  }

  private static string Fmt(double v) => v % 1 == 0 ? ((int)v).ToString() : v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
