using System.Text.Json.Nodes;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using CivilFeatureLine = Autodesk.Civil.DatabaseServices.FeatureLine;
using AcEntity = Autodesk.AutoCAD.DatabaseServices.Entity;

namespace Civil3DMcpPlugin;

/// <summary>
/// v1.6.0 - acciones nacidas de la Evaluacion Parcial (07/12/2026), para no escribir C# a mano:
/// mover PI en perpendicular, revisar/corregir lineas antes de crear parcelas, etiquetas de
/// segmentos de parcela, renumerar parcelas y ordenar etiquetas superpuestas.
/// civil3d2025-mcp-sacred-ln - Ing. Leonard Natividad.
/// </summary>
public static class EvalLnCommands
{
  // ------------------------------------------------------------------ featureLineOffsetPIs
  // { name | handle, pis?: int[] (por defecto los PI impares = los insertados en puntos medios),
  //   offset: number, side?: "outside" | "inside" | "left" | "right" (por defecto outside) }
  // Mueve cada PI perpendicular a la cuerda entre sus vecinos (como el pinzamiento con "Perpendicular").
  public static Task<object?> FeatureLineOffsetPIsAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetOptionalString(parameters, "name");
    var handle = PluginRuntime.GetOptionalString(parameters, "handle");
    var offset = PluginRuntime.GetOptionalDouble(parameters, "offset")
      ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Falta 'offset'.");
    var side = (PluginRuntime.GetOptionalString(parameters, "side") ?? "outside").ToLowerInvariant();
    var wanted = ReadInts(parameters, "pis");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, db, tr) =>
    {
      var fl = FindFeatureLine(db, tr, name, handle);
      fl.UpgradeOpen();
      var pts = fl.GetPoints(Autodesk.Civil.FeatureLinePointType.PIPoint);
      var closed = fl.Closed;
      var n = closed ? pts.Count - 1 : pts.Count;
      if (wanted.Count == 0)
        for (var i = 1; i < n; i += 2) wanted.Add(i);

      double cx = 0, cy = 0;
      for (var i = 0; i < n; i++) { cx += pts[i].X; cy += pts[i].Y; }
      cx /= n; cy /= n;

      var grips = new Point3dCollection();
      var snaps = new IntegerCollection();
      var geom = new IntegerCollection();
      fl.GetGripPoints(grips, snaps, geom);

      var moves = new List<(int Index, Point3d From, Vector3d Move)>();
      foreach (var i in wanted)
      {
        if (i < 0 || i >= n || (!closed && (i == 0 || i == n - 1)))
          throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"PI {i} fuera de rango o en un extremo.");
        var a = pts[(i - 1 + n) % n];
        var b = pts[(i + 1) % n];
        var m = pts[i];
        var dir = new Vector3d(b.X - a.X, b.Y - a.Y, 0).GetNormal();
        var nrm = new Vector3d(dir.Y, -dir.X, 0); // derecha
        var outward = (m.X - cx) * nrm.X + (m.Y - cy) * nrm.Y >= 0 ? nrm : -nrm;
        var v = side switch
        {
          "inside" => -outward,
          "right" => nrm,
          "left" => -nrm,
          _ => outward,
        };
        moves.Add((i, m, v * offset));
      }

      var result = new List<Dictionary<string, object?>>();
      foreach (var (index, from, move) in moves)
      {
        var gi = -1;
        for (var g = 0; g < grips.Count; g++)
          if (grips[g].DistanceTo(new Point3d(from.X, from.Y, grips[g].Z)) < 1e-4) { gi = g; break; }
        if (gi < 0) throw new JsonRpcDispatchException("CIVIL3D.API_ERROR", $"No se encontro el pinzamiento del PI {index}.");
        fl.MoveGripPointsAt(new IntegerCollection(new[] { gi }), move);
        var to = from + move;
        result.Add(new Dictionary<string, object?>
        {
          ["pi"] = index,
          ["fromX"] = Math.Round(from.X, 4), ["fromY"] = Math.Round(from.Y, 4),
          ["toX"] = Math.Round(to.X, 4), ["toY"] = Math.Round(to.Y, 4),
          ["distance"] = Math.Round(move.Length, 4),
        });
      }

      return new Dictionary<string, object?>
      {
        ["featureLine"] = fl.Name,
        ["side"] = side,
        ["offset"] = offset,
        ["moved"] = result,
        ["vertexCount"] = fl.GetPoints(Autodesk.Civil.FeatureLinePointType.PIPoint).Count,
        ["length2d"] = Math.Round(fl.Length2D, 3),
      };
    });
  }

  // ------------------------------------------------------------------ lineworkCheck
  // { layer, fix? = false, tolerance? = 10, duplicateTolerance? = 0.05 }
  // Revisa polilineas y lineas de la capa antes de Create Parcel from Objects: extremos que no tocan
  // (huecos), tramos que pasan de otra linea (sobresalidos), vertices duplicados y cruces.
  // Con fix=true recorta sobresalidos, prolonga huecos (hasta 'tolerance') y quita duplicados.
  public static Task<object?> LineworkCheckAsync(JsonObject? parameters)
  {
    var layer = PluginRuntime.GetRequiredString(parameters, "layer");
    var fix = PluginRuntime.GetOptionalBool(parameters, "fix") ?? false;
    var tol = PluginRuntime.GetOptionalDouble(parameters, "tolerance") ?? 10.0;
    var dupTol = PluginRuntime.GetOptionalDouble(parameters, "duplicateTolerance") ?? 0.05;
    const double touch = 1e-3;

    return (fix ? CivilExecution.WriteAsync<object?>(Run) : CivilExecution.ReadAsync<object?>(Run));

    object? Run(Autodesk.AutoCAD.ApplicationServices.Document doc, CivilDocument civilDoc, Database db, Transaction tr)
    {
      var ids = new List<ObjectId>();
      var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
      foreach (ObjectId id in ms)
      {
        var dxf = id.ObjectClass.DxfName;
        if (dxf != "LWPOLYLINE" && dxf != "LINE") continue;
        var e = (AcEntity)tr.GetObject(id, OpenMode.ForRead);
        if (string.Equals(e.Layer, layer, StringComparison.OrdinalIgnoreCase)) ids.Add(id);
      }
      if (ids.Count == 0) throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"No hay lineas ni polilineas en la capa '{layer}'.");

      var report = new List<string>();
      var fixes = new List<string>();

      // 1) vertices duplicados
      foreach (var id in ids)
      {
        if (tr.GetObject(id, OpenMode.ForRead) is not Polyline pl) continue;
        for (var i = pl.NumberOfVertices - 1; i > 0; i--)
        {
          if (pl.GetPoint2dAt(i).GetDistanceTo(pl.GetPoint2dAt(i - 1)) < dupTol)
          {
            report.Add($"{pl.Handle}: vertice duplicado en {Fmt(pl.GetPoint2dAt(i))}");
            if (fix && pl.NumberOfVertices > 2) { pl.UpgradeOpen(); pl.RemoveVertexAt(i); fixes.Add($"{pl.Handle}: quitado vertice duplicado"); }
          }
        }
      }

      Curve C(ObjectId id, OpenMode m = OpenMode.ForRead) => (Curve)tr.GetObject(id, m);

      // 2) sobresalidos: cruce con otra curva cerca de un extremo, con cola libre
      foreach (var id in ids)
      {
        var c = C(id);
        if (c.Closed) continue;
        foreach (var atStart in new[] { true, false })
        {
          var end = atStart ? c.StartPoint : c.EndPoint;
          if (Touches(end, id)) continue;
          Point3d? best = null; double bestD = double.MaxValue;
          foreach (var o in ids)
          {
            if (o == id) continue;
            var pts = new Point3dCollection();
            c.IntersectWith(C(o), Intersect.OnBothOperands, pts, IntPtr.Zero, IntPtr.Zero);
            foreach (Point3d q in pts)
            {
              var d = q.DistanceTo(end);
              if (d > touch && d <= tol && d < bestD) { bestD = d; best = q; }
            }
          }
          if (best == null) continue;
          report.Add($"{c.Handle}: sobresale {bestD:F3} m en {(atStart ? "el inicio" : "el final")}");
          if (fix) { MoveEnd(id, atStart, best.Value); fixes.Add($"{c.Handle}: recortado {bestD:F3} m"); }
        }
      }

      // 3) huecos: extremo que no toca nada -> prolongar el ultimo tramo hasta otra curva
      foreach (var id in ids)
      {
        var c = C(id);
        if (c.Closed) continue;
        foreach (var atStart in new[] { true, false })
        {
          var end = atStart ? c.StartPoint : c.EndPoint;
          if (Touches(end, id)) continue;
          var (a, b) = EndSegment(c, atStart);
          Point3d? best = null; double bestD = double.MaxValue;
          using var ray = new Line(a, b);
          foreach (var o in ids)
          {
            if (o == id) continue;
            var pts = new Point3dCollection();
            ray.IntersectWith(C(o), Intersect.ExtendThis, pts, IntPtr.Zero, IntPtr.Zero);
            foreach (Point3d q in pts)
            {
              var ahead = (q - b).DotProduct(b - a) > 0;
              var d = q.DistanceTo(b);
              if (ahead && d <= tol && d < bestD) { bestD = d; best = q; }
            }
          }
          if (best == null)
          {
            var near = ids.Where(o => o != id).Select(o => C(o).GetClosestPointTo(end, false).DistanceTo(end)).DefaultIfEmpty(double.MaxValue).Min();
            report.Add($"{c.Handle}: extremo suelto en {Fmt(end)} (a {near:F3} m de otra linea, sin correccion automatica)");
            continue;
          }
          report.Add($"{c.Handle}: le faltan {bestD:F3} m en {(atStart ? "el inicio" : "el final")}");
          if (fix) { MoveEnd(id, atStart, best.Value); fixes.Add($"{c.Handle}: prolongado {bestD:F3} m"); }
        }
      }

      // 4) estado final
      var loose = new List<string>();
      var crossings = new List<string>();
      foreach (var id in ids)
      {
        var c = C(id);
        if (!c.Closed)
          foreach (var end in new[] { c.StartPoint, c.EndPoint })
            if (!Touches(end, id)) loose.Add($"{c.Handle} {Fmt(end)}");
      }
      for (var i = 0; i < ids.Count; i++)
        for (var j = i + 1; j < ids.Count; j++)
        {
          var a = C(ids[i]); var b = C(ids[j]);
          var pts = new Point3dCollection();
          a.IntersectWith(b, Intersect.OnBothOperands, pts, IntPtr.Zero, IntPtr.Zero);
          foreach (Point3d q in pts)
          {
            var atEnd = q.DistanceTo(a.StartPoint) < 0.01 || q.DistanceTo(a.EndPoint) < 0.01 || q.DistanceTo(b.StartPoint) < 0.01 || q.DistanceTo(b.EndPoint) < 0.01;
            if (!atEnd) crossings.Add($"{a.Handle} x {b.Handle} en {Fmt(q)}");
          }
        }

      return new Dictionary<string, object?>
      {
        ["layer"] = layer,
        ["objects"] = ids.Count,
        ["issues"] = report,
        ["fixed"] = fixes,
        ["looseEnds"] = loose,
        ["crossings"] = crossings,
        ["ready"] = loose.Count == 0 && crossings.Count == 0,
        ["note"] = "ready=true: todos los extremos tocan otra linea y no hay cruces; Create Parcel from Objects cerrara todas las areas.",
      };

      bool Touches(Point3d end, ObjectId self)
      {
        foreach (var o in ids)
        {
          if (o == self) continue;
          if (C(o).GetClosestPointTo(end, false).DistanceTo(end) <= touch) return true;
        }
        return false;
      }

      void MoveEnd(ObjectId id, bool atStart, Point3d p)
      {
        var e = tr.GetObject(id, OpenMode.ForWrite);
        if (e is Polyline pl) pl.SetPointAt(atStart ? 0 : pl.NumberOfVertices - 1, new Point2d(p.X, p.Y));
        else if (e is Line ln) { if (atStart) ln.StartPoint = p; else ln.EndPoint = p; }
      }
    }
  }

  // ------------------------------------------------------------------ parcelRenumber
  // { siteName? = "Site 1", order? = "clockwise" | "counterclockwise" | "north_south",
  //   start? (nombre o numero de parcela; por defecto la mas al norte), startNumber? = 1 }
  public static Task<object?> ParcelRenumberAsync(JsonObject? parameters)
  {
    var siteName = PluginRuntime.GetOptionalString(parameters, "siteName") ?? "Site 1";
    var order = (PluginRuntime.GetOptionalString(parameters, "order") ?? "clockwise").ToLowerInvariant();
    var start = PluginRuntime.GetOptionalString(parameters, "start");
    var startNumber = PluginRuntime.GetOptionalInt(parameters, "startNumber") ?? 1;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, db, tr) =>
      Renumber(civilDoc, tr, siteName, order, start, startNumber));
  }

  internal static Dictionary<string, object?> Renumber(CivilDocument civilDoc, Transaction tr, string siteName, string order, string? start, int startNumber)
  {
    var site = FindSite(civilDoc, tr, siteName);
    var parcels = site.GetParcelIds().Cast<ObjectId>().Select(id => (Parcel)tr.GetObject(id, OpenMode.ForWrite)).ToList();
    if (parcels.Count == 0) throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"El emplazamiento '{siteName}' no tiene parcelas.");

    var cent = parcels.ToDictionary(p => p.ObjectId, Centroid);
    double ax = 0, ay = 0, aa = 0;
    foreach (var p in parcels) { ax += cent[p.ObjectId].X * p.Area; ay += cent[p.ObjectId].Y * p.Area; aa += p.Area; }
    var g = new Point2d(ax / aa, ay / aa);

    Parcel first;
    if (!string.IsNullOrWhiteSpace(start))
    {
      first = parcels.FirstOrDefault(p => string.Equals(p.Name, start, StringComparison.OrdinalIgnoreCase) || p.Number.ToString() == start)
        ?? throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"No existe la parcela '{start}'.");
    }
    else first = parcels.OrderByDescending(p => cent[p.ObjectId].Y).First();

    double Ang(Parcel p) => Math.Atan2(cent[p.ObjectId].Y - g.Y, cent[p.ObjectId].X - g.X);
    var a0 = Ang(first);
    List<Parcel> sorted;
    if (order == "north_south")
      sorted = parcels.OrderByDescending(p => Math.Round(cent[p.ObjectId].Y / 25)).ThenBy(p => cent[p.ObjectId].X).ToList();
    else
    {
      var cw = order != "counterclockwise";
      double Key(Parcel p)
      {
        var d = cw ? a0 - Ang(p) : Ang(p) - a0;
        while (d < 0) d += 2 * Math.PI;
        while (d >= 2 * Math.PI) d -= 2 * Math.PI;
        return d;
      }
      sorted = parcels.OrderBy(Key).ToList();
    }

    var tmp = 100000;
    foreach (var p in sorted) p.Number = tmp++;
    var n = startNumber;
    var list = new List<Dictionary<string, object?>>();
    foreach (var p in sorted)
    {
      p.Number = n++;
      list.Add(new Dictionary<string, object?>
      {
        ["number"] = p.Number,
        ["name"] = p.Name,
        ["area"] = Math.Round(p.Area, 3),
        ["perimeter"] = Perimeter(p),
      });
    }
    var counterSet = CivilCom.Set(CivilCom.Site(site.Name), "NextAutoCounterParcel", n);
    return new Dictionary<string, object?>
    {
      ["siteName"] = site.Name,
      ["order"] = order,
      ["parcels"] = list,
      ["totalArea"] = Math.Round(parcels.Sum(p => p.Area), 3),
      ["nextAutoCounter"] = counterSet ? n : null,
    };
  }

  // ------------------------------------------------------------------ parcelSegmentLabels
  // { handles?: string[] (segmentos; por defecto todos), lineStyle?, curveStyle?, replace? = false }
  // Una etiqueta al centro de cada tramo de cada segmento de parcela (como "Automatically add segment labels").
  public static Task<object?> ParcelSegmentLabelsAsync(JsonObject? parameters)
  {
    var lineStyle = PluginRuntime.GetOptionalString(parameters, "lineStyle");
    var curveStyle = PluginRuntime.GetOptionalString(parameters, "curveStyle");
    var replace = PluginRuntime.GetOptionalBool(parameters, "replace") ?? false;
    var handles = ReadStrings(parameters, "handles");
    return CivilExecution.WriteAsync<object?>((doc, civilDoc, db, tr) =>
    {
      var segIds = new List<ObjectId>();
      if (handles.Count > 0) segIds.AddRange(handles.Select(h => db.GetObjectId(false, new Handle(Convert.ToInt64(h, 16)), 0)));
      else segIds.AddRange(ModelSpaceIds(db, tr, "AECC_PARCEL_SEGMENT"));
      return AddSegmentLabels(civilDoc, db, tr, segIds, lineStyle, curveStyle, replace);
    });
  }

  internal static Dictionary<string, object?> AddSegmentLabels(CivilDocument civilDoc, Database db, Transaction tr,
    IEnumerable<ObjectId> segIds, string? lineStyle, string? curveStyle, bool replace)
  {
    var root = civilDoc.Styles.LabelStyles.ParcelLabelStyles;
    var lineId = FindLabelStyle(root.LineLabelStyles, tr, lineStyle);
    var curveId = FindLabelStyle(root.CurveLabelStyles, tr, curveStyle);
    var segSet = new HashSet<ObjectId>(segIds);
    var removed = 0;
    if (replace)
    {
      foreach (var lid in ModelSpaceIds(db, tr, "AECC_PARCEL_SEGMENT_LABEL"))
      {
        var lb = (ParcelSegmentLabel)tr.GetObject(lid, OpenMode.ForRead);
        if (segSet.Contains(lb.FeatureId)) { lb.UpgradeOpen(); lb.Erase(); removed++; }
      }
    }
    var count = 0;
    foreach (var sid in segSet)
    {
      if (tr.GetObject(sid, OpenMode.ForRead) is not Curve c) continue;
      var parts = (int)Math.Round(c.EndParam);
      for (var i = 0; i < parts; i++)
      {
        ParcelSegmentLabel.Create(sid, i + 0.5, lineId, curveId);
        count++;
      }
    }
    return new Dictionary<string, object?>
    {
      ["segments"] = segSet.Count,
      ["labelsCreated"] = count,
      ["labelsRemoved"] = removed,
      ["lineStyle"] = StyleName(tr, lineId),
      ["curveStyle"] = StyleName(tr, curveId),
    };
  }

  // ------------------------------------------------------------------ labelsDeclutter
  // { types? = ["parcel_segment"] (parcel_segment | general_segment), annotationScale? ("1:500"),
  //   step? = 6, maxOffset? = 60, gap? = 0.5 }
  // Desplaza hacia afuera (con linea guia) las etiquetas cuyo recuadro se superpone con otra.
  public static Task<object?> LabelsDeclutterAsync(JsonObject? parameters)
  {
    var scale = PluginRuntime.GetOptionalString(parameters, "annotationScale");
    var step = PluginRuntime.GetOptionalDouble(parameters, "step") ?? 6;
    var maxOffset = PluginRuntime.GetOptionalDouble(parameters, "maxOffset") ?? 60;
    var gap = PluginRuntime.GetOptionalDouble(parameters, "gap") ?? 0.5;
    var types = ReadStrings(parameters, "types");
    if (types.Count == 0) types.Add("parcel_segment");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, db, tr) =>
    {
      string? scaleSet = null;
      if (!string.IsNullOrWhiteSpace(scale))
      {
        var coll = db.ObjectContextManager.GetContextCollection("ACDB_ANNOTATIONSCALES");
        foreach (ObjectContext c in coll)
          if (string.Equals(c.Name, scale, StringComparison.OrdinalIgnoreCase)) { db.Cannoscale = (AnnotationScale)c; scaleSet = c.Name; }
        if (scaleSet == null) throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"No existe la escala de anotacion '{scale}'.");
      }

      var labels = new List<Label>();
      foreach (var t in types)
      {
        var dxf = t == "general_segment" ? "AECC_GENERAL_SEGMENT_LABEL" : "AECC_PARCEL_SEGMENT_LABEL";
        foreach (var id in ModelSpaceIds(db, tr, dxf)) labels.Add((Label)tr.GetObject(id, OpenMode.ForWrite));
      }
      if (labels.Count == 0) return new Dictionary<string, object?> { ["labels"] = 0 };

      foreach (var l in labels) { try { l.ResetLocation(); } catch { } }
      double cx = 0, cy = 0;
      foreach (var l in labels) { cx += l.LabelLocation.X; cy += l.LabelLocation.Y; }
      var center = new Point3d(cx / labels.Count, cy / labels.Count, 0);

      Extents3d? Box(Label l) { try { return l.GeometricExtents; } catch { return null; } }
      bool Hit(Extents3d a, Extents3d b, double g) =>
        a.MinPoint.X - g < b.MaxPoint.X && b.MinPoint.X - g < a.MaxPoint.X && a.MinPoint.Y - g < b.MaxPoint.Y && b.MinPoint.Y - g < a.MaxPoint.Y;
      bool Conflict(int i, double g)
      {
        var bi = Box(labels[i]); if (bi == null) return false;
        for (var j = 0; j < labels.Count; j++)
        {
          if (j == i) continue;
          var bj = Box(labels[j]);
          if (bj != null && Hit(bi.Value, bj.Value, g)) return true;
        }
        return false;
      }
      int Count() { var k = 0; for (var i = 0; i < labels.Count; i++) for (var j = i + 1; j < labels.Count; j++) { var a = Box(labels[i]); var b = Box(labels[j]); if (a != null && b != null && Hit(a.Value, b.Value, 0)) k++; } return k; }

      var before = Count();
      var moved = new List<string>();
      var unresolved = new List<string>();
      for (var i = 0; i < labels.Count; i++)
      {
        if (!Conflict(i, 0)) continue;
        var l = labels[i];
        var dir = l.LabelLocation - center; dir = new Vector3d(dir.X, dir.Y, 0);
        dir = dir.Length < 1e-6 ? Vector3d.XAxis : dir.GetNormal();
        var side = new Vector3d(-dir.Y, dir.X, 0);
        var ok = false;
        // primero hacia afuera; si no hay hueco, hacia afuera con corrimiento lateral
        for (var d = step; d <= maxOffset && !ok; d += step)
        {
          foreach (var s in new[] { 0.0, d, -d })
          {
            l.DraggedOffset = dir * d + side * s;
            if (!Conflict(i, gap)) { ok = true; break; }
          }
        }
        if (ok) moved.Add($"{l.Handle} ({l.DraggedOffset.Length:F1} m)");
        else { try { l.ResetLocation(); } catch { } unresolved.Add(l.Handle.ToString()); }
      }
      return new Dictionary<string, object?>
      {
        ["labels"] = labels.Count,
        ["annotationScale"] = scaleSet ?? db.Cannoscale.Name,
        ["overlapsBefore"] = before,
        ["overlapsAfter"] = Count(),
        ["moved"] = moved,
        ["unresolved"] = unresolved,
      };
    });
  }

  // ------------------------------------------------------------------ helpers
  internal static IEnumerable<ObjectId> ModelSpaceIds(Database db, Transaction tr, string dxf)
  {
    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
    foreach (ObjectId id in ms) if (id.ObjectClass.DxfName == dxf) yield return id;
  }

  private static Site FindSite(CivilDocument civilDoc, Transaction tr, string siteName)
  {
    foreach (ObjectId sid in civilDoc.GetSiteIds())
    {
      var s = (Site)tr.GetObject(sid, OpenMode.ForRead);
      if (string.Equals(s.Name, siteName, StringComparison.OrdinalIgnoreCase)) return s;
    }
    throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"No existe el emplazamiento '{siteName}'.");
  }

  private static Point2d Centroid(Parcel p)
  {
    using var c = p.BaseCurve;
    var len = c.GetDistanceAtParameter(c.EndParam);
    double x = 0, y = 0; const int n = 120;
    for (var i = 0; i < n; i++) { var q = c.GetPointAtDist(len * i / n); x += q.X; y += q.Y; }
    return new Point2d(x / n, y / n);
  }

  private static double? Perimeter(Parcel p)
  {
    try { using var c = p.BaseCurve; return Math.Round(c.GetDistanceAtParameter(c.EndParam), 3); } catch { return null; }
  }

  private static ObjectId FindLabelStyle(Autodesk.Civil.DatabaseServices.Styles.LabelStyleCollection collection, Transaction tr, string? name)
  {
    var names = new List<string>();
    ObjectId first = ObjectId.Null;
    foreach (ObjectId id in collection)
    {
      if (first.IsNull) first = id;
      var st = (Autodesk.Civil.DatabaseServices.Styles.LabelStyle)tr.GetObject(id, OpenMode.ForRead);
      if (!string.IsNullOrWhiteSpace(name) && string.Equals(st.Name, name, StringComparison.OrdinalIgnoreCase)) return id;
      names.Add(st.Name);
    }
    if (string.IsNullOrWhiteSpace(name)) return first;
    throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"No existe el estilo de etiqueta '{name}'. Disponibles: {string.Join(", ", names)}");
  }

  private static string? StyleName(Transaction tr, ObjectId id) =>
    id.IsNull ? null : ((Autodesk.Civil.DatabaseServices.Styles.LabelStyle)tr.GetObject(id, OpenMode.ForRead)).Name;

  private static CivilFeatureLine FindFeatureLine(Database db, Transaction tr, string? name, string? handle)
  {
    if (!string.IsNullOrWhiteSpace(handle))
    {
      var id = db.GetObjectId(false, new Handle(Convert.ToInt64(handle, 16)), 0);
      return (CivilFeatureLine)tr.GetObject(id, OpenMode.ForRead);
    }
    if (string.IsNullOrWhiteSpace(name)) throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Indique name o handle.");
    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
    foreach (ObjectId id in ms)
    {
      if (id.ObjectClass.DxfName != "AECC_FEATURE_LINE") continue;
      var fl = (CivilFeatureLine)tr.GetObject(id, OpenMode.ForRead);
      if (string.Equals(fl.Name, name, StringComparison.OrdinalIgnoreCase)) return fl;
    }
    throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"No existe la linea caracteristica '{name}'.");
  }

  private static List<int> ReadInts(JsonObject? parameters, string key)
  {
    var list = new List<int>();
    if (PluginRuntime.GetParameter(parameters, key) is JsonArray arr)
      foreach (var n in arr) if (n != null) list.Add(n.GetValue<int>());
    return list;
  }

  private static List<string> ReadStrings(JsonObject? parameters, string key)
  {
    var list = new List<string>();
    if (PluginRuntime.GetParameter(parameters, key) is JsonArray arr)
      foreach (var n in arr) { var v = n?.GetValue<string>(); if (!string.IsNullOrWhiteSpace(v)) list.Add(v.Trim()); }
    return list;
  }

  private static (Point3d A, Point3d B) EndSegment(Curve c, bool atStart)
  {
    if (c is Polyline pl)
      return atStart ? (pl.GetPoint3dAt(1), pl.GetPoint3dAt(0)) : (pl.GetPoint3dAt(pl.NumberOfVertices - 2), pl.GetPoint3dAt(pl.NumberOfVertices - 1));
    return atStart ? (c.EndPoint, c.StartPoint) : (c.StartPoint, c.EndPoint);
  }

  private static string Fmt(Point3d p) => $"{p.X:F3},{p.Y:F3}";
  private static string Fmt(Point2d p) => $"{p.X:F3},{p.Y:F3}";
}
