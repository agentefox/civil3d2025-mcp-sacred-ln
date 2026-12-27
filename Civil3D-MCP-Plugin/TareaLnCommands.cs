using System.Text.Json.Nodes;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.DatabaseServices;
using CivilFeatureLine = Autodesk.Civil.DatabaseServices.FeatureLine;
using AcEntity = Autodesk.AutoCAD.DatabaseServices.Entity;

namespace Civil3DMcpPlugin;

/// <summary>
/// Consultas y etiquetas de alto nivel para resolver tareas en una sola llamada:
/// analisis inverso de parcelas, segmentos de lineas caracteristicas y etiquetas de segmento.
/// civil3d2025-mcp-sacred-ln - Ing. Leonard Natividad.
/// </summary>
public static class TareaLnCommands
{
  // ------------------------------------------------------------------ parcelInverse
  // { siteName?, parcelName? | handle?, counterclockwise?, startIndex?, segments? }
  public static Task<object?> ParcelInverseAsync(JsonObject? parameters)
  {
    var siteName = PluginRuntime.GetOptionalString(parameters, "siteName");
    var parcelName = PluginRuntime.GetOptionalString(parameters, "parcelName");
    var handle = PluginRuntime.GetOptionalString(parameters, "handle");
    var ccw = PluginRuntime.GetOptionalBool(parameters, "counterclockwise") ?? false;
    var startIndex = PluginRuntime.GetOptionalInt(parameters, "startIndex") ?? 0;
    var maxSegments = PluginRuntime.GetOptionalInt(parameters, "segments");

    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var parcel = FindParcel(civilDoc, database, transaction, siteName, parcelName, handle);
      if (parcel.BaseCurve is not Polyline pl || pl.NumberOfVertices < 2)
      {
        throw new JsonRpcDispatchException("CIVIL3D.API_ERROR", "Parcel base curve is not a polyline.");
      }

      var n = pl.NumberOfVertices;
      var pts = Enumerable.Range(0, n).Select(i => pl.GetPoint2dAt(i)).ToList();
      var bulges = Enumerable.Range(0, n).Select(i => pl.GetBulgeAt(i)).ToList();

      // Orden horario como el cuadro Parcel Properties > Analysis (por defecto).
      var area2 = 0.0;
      for (var i = 0; i < n; i++)
      {
        var a = pts[i];
        var b = pts[(i + 1) % n];
        area2 += a.X * b.Y - b.X * a.Y;
      }
      var polylineIsCcw = area2 > 0;
      var reverse = ccw ? !polylineIsCcw : polylineIsCcw;

      var order = Enumerable.Range(0, n).ToList();
      var segBulge = new List<double>();
      if (!reverse)
      {
        order = order.Skip(startIndex % n).Concat(order.Take(startIndex % n)).ToList();
        segBulge = order.Select(i => bulges[i]).ToList();
      }
      else
      {
        var s = startIndex % n;
        order = Enumerable.Range(0, n).Select(k => ((s - k) % n + n) % n).ToList();
        // al invertir, el segmento de i hacia i-1 usa el bulge de i-1 con signo cambiado
        segBulge = order.Select(i => -bulges[((i - 1) % n + n) % n]).ToList();
      }

      var pob = pts[order[0]];
      var segments = new List<Dictionary<string, object?>>();
      var count = maxSegments.HasValue ? Math.Min(maxSegments.Value, n) : n;
      for (var k = 0; k < count; k++)
      {
        var a = pts[order[k]];
        var b = pts[order[(k + 1) % n]];
        var bulge = segBulge[k];
        var chord = a.GetDistanceTo(b);
        var seg = new Dictionary<string, object?>
        {
          ["segment"] = k + 1,
          ["type"] = Math.Abs(bulge) < 1e-9 ? "Line" : "Curve",
        };
        if (Math.Abs(bulge) < 1e-9)
        {
          seg["course"] = Bearing(a, b);
          seg["length"] = Math.Round(chord, 3);
        }
        else
        {
          var delta = 4 * Math.Atan(Math.Abs(bulge));
          var radius = chord / (2 * Math.Sin(delta / 2));
          seg["length"] = Math.Round(radius * delta, 3);
          seg["radius"] = Math.Round(radius, 3);
          seg["delta"] = Dms(delta * 180 / Math.PI);
          seg["chord"] = Math.Round(chord, 3);
          seg["chordCourse"] = Bearing(a, b);
        }
        seg["north"] = Math.Round(b.Y, 4);
        seg["east"] = Math.Round(b.X, 4);
        segments.Add(seg);
      }

      return new Dictionary<string, object?>
      {
        ["parcel"] = parcel.Name,
        ["handle"] = CivilObjectUtils.GetHandle(parcel),
        ["area"] = Math.Round(parcel.Area, 3),
        ["order"] = ccw ? "counterclockwise" : "clockwise",
        ["pointOfBeginning"] = new Dictionary<string, object?> { ["north"] = Math.Round(pob.Y, 4), ["east"] = Math.Round(pob.X, 4) },
        ["segmentCount"] = n,
        ["segments"] = segments,
      };
    });
  }

  // ------------------------------------------------------------------ featureLineSegments
  // { name | handle } -> segmentos entre todos los puntos (PI y de elevacion) y lados agrupados
  public static Task<object?> FeatureLineSegmentsAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetOptionalString(parameters, "name");
    var handle = PluginRuntime.GetOptionalString(parameters, "handle");
    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var fl = FindFeatureLine(database, transaction, name, handle, OpenMode.ForRead);
      var segs = Segments(fl);
      var sides = Sides(segs);
      return new Dictionary<string, object?>
      {
        ["name"] = fl.Name,
        ["handle"] = fl.Handle.ToString(),
        ["closed"] = fl.Closed,
        ["length2d"] = Math.Round(fl.Length2D, 3),
        ["piCount"] = fl.GetPoints(Autodesk.Civil.FeatureLinePointType.PIPoint).Count,
        ["elevationPointCount"] = fl.GetPoints(Autodesk.Civil.FeatureLinePointType.ElevationPoint).Count,
        ["segments"] = segs.Select(s => s.ToJson()).ToList(),
        ["straightSides"] = sides.Select((s, i) => new Dictionary<string, object?>
        {
          ["side"] = i + 1,
          ["segments"] = s.Select(x => x.Index).ToList(),
          ["length"] = Math.Round(s.Sum(x => x.Length), 3),
        }).ToList(),
        ["arcs"] = segs.Count(s => s.IsArc),
      };
    });
  }

  // ------------------------------------------------------------------ featureLineLabelSegments
  // { name | handle, mode: "straight_sides" | "segments" | "all", segments?: int[],
  //   lineStyle?, curveStyle?, layer? }
  public static Task<object?> FeatureLineLabelSegmentsAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetOptionalString(parameters, "name");
    var handle = PluginRuntime.GetOptionalString(parameters, "handle");
    var mode = PluginRuntime.GetOptionalString(parameters, "mode") ?? "straight_sides";
    var lineStyle = PluginRuntime.GetOptionalString(parameters, "lineStyle");
    var curveStyle = PluginRuntime.GetOptionalString(parameters, "curveStyle");
    var layer = PluginRuntime.GetOptionalString(parameters, "layer");
    var wanted = new List<int>();
    if (PluginRuntime.GetParameter(parameters, "segments") is JsonArray arr)
    {
      foreach (var node in arr)
      {
        if (node != null) wanted.Add(node.GetValue<int>());
      }
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var fl = FindFeatureLine(database, transaction, name, handle, OpenMode.ForRead);
      var segs = Segments(fl);
      var root = civilDoc.Styles.LabelStyles;
      var lineId = FindStyle(root.GeneralLineLabelStyles, transaction, lineStyle);
      var curveId = FindStyle(root.GeneralCurveLabelStyles, transaction, curveStyle);
      // v1.6.0: si solo se pide estilo de linea, usar el primer estilo de curva para no caer en el
      // overload sin estilos (antes salia "Bearing Only" aunque se pidiera "Bearing over Distance").
      if (!lineId.IsNull && curveId.IsNull) curveId = FirstStyle(root.GeneralCurveLabelStyles);
      if (lineId.IsNull && !curveId.IsNull) lineId = FirstStyle(root.GeneralLineLabelStyles);
      var styleWarnings = new List<string>();
      string? appliedLine = null;

      // posicion = parametro del feature line (indice de segmento + fraccion)
      var targets = new List<(double Param, string Where)>();
      if (mode == "straight_sides")
      {
        var sides = Sides(segs);
        for (var i = 0; i < sides.Count; i++)
        {
          var side = sides[i];
          var mid = side.Sum(x => x.Length) / 2;
          foreach (var s in side)
          {
            if (mid <= s.Length)
            {
              targets.Add((s.Index + mid / s.Length, $"side {i + 1}"));
              break;
            }
            mid -= s.Length;
          }
        }
      }
      else
      {
        var list = mode == "all" ? segs.Select(s => s.Index).ToList() : wanted;
        foreach (var idx in list)
        {
          targets.Add((idx + 0.5, $"segment {idx}"));
        }
      }

      var made = new List<Dictionary<string, object?>>();
      foreach (var (param, where) in targets)
      {
        var id = !lineId.IsNull && !curveId.IsNull
          ? GeneralSegmentLabel.Create(fl.ObjectId, param, lineId, curveId)
          : GeneralSegmentLabel.Create(fl.ObjectId, param);
        var label = (GeneralSegmentLabel)transaction.GetObject(id, OpenMode.ForWrite);
        label.Layer = string.IsNullOrWhiteSpace(layer) ? fl.Layer : layer;
        var seg = segs[(int)Math.Floor(param)];
        var wantedStyle = seg.IsArc ? curveId : lineId;
        if (!wantedStyle.IsNull && label.StyleId != wantedStyle)
        {
          try { label.StyleId = wantedStyle; }
          catch (Exception ex) { styleWarnings.Add($"{label.Handle}: {ex.Message}"); }
        }
        if (!seg.IsArc && appliedLine == null)
          appliedLine = ((Autodesk.Civil.DatabaseServices.Styles.LabelStyle)transaction.GetObject(label.StyleId, OpenMode.ForRead)).Name;
        made.Add(new Dictionary<string, object?>
        {
          ["at"] = where,
          ["segment"] = seg.Index,
          ["type"] = seg.IsArc ? "arc" : "line",
          ["labeledLength"] = Math.Round(seg.Length, 3),
          ["grade"] = seg.GradePercent,
          ["handle"] = label.Handle.ToString(),
        });
      }

      return new Dictionary<string, object?>
      {
        ["featureLine"] = fl.Name,
        ["mode"] = mode,
        ["lineStyle"] = lineId.IsNull ? "(por defecto)" : lineStyle,
        ["curveStyle"] = curveId.IsNull ? "(por defecto)" : curveStyle,
        ["labels"] = made,
        ["appliedLineStyle"] = appliedLine,
        ["warnings"] = styleWarnings,
      };
    });
  }

  // ------------------------------------------------------------------ helpers

  private sealed class Seg
  {
    public int Index;
    public Point3d A;
    public Point3d B;
    public double Length;
    public double Chord;
    public bool IsArc => Length - Chord > 1e-3;
    public double? GradePercent => Length < 1e-9 ? null : Math.Round((B.Z - A.Z) / Length * 100, 2);

    public Dictionary<string, object?> ToJson() => new()
    {
      ["index"] = Index,
      ["type"] = IsArc ? "arc" : "line",
      ["start"] = new[] { Math.Round(A.X, 3), Math.Round(A.Y, 3), Math.Round(A.Z, 3) },
      ["end"] = new[] { Math.Round(B.X, 3), Math.Round(B.Y, 3), Math.Round(B.Z, 3) },
      ["length"] = Math.Round(Length, 3),
      ["grade"] = GradePercent,
    };
  }

  private static List<Seg> Segments(CivilFeatureLine fl)
  {
    var all = fl.GetPoints(Autodesk.Civil.FeatureLinePointType.AllPoints).Cast<Point3d>().ToList();
    var list = new List<Seg>();
    for (var i = 0; i < all.Count - 1; i++)
    {
      var a = all[i];
      var b = all[i + 1];
      double len;
      try
      {
        len = fl.GetDistanceAtParameter(i + 1) - fl.GetDistanceAtParameter(i);
      }
      catch
      {
        len = new Point2d(a.X, a.Y).GetDistanceTo(new Point2d(b.X, b.Y));
      }
      list.Add(new Seg
      {
        Index = i,
        A = a,
        B = b,
        Length = len,
        Chord = new Point2d(a.X, a.Y).GetDistanceTo(new Point2d(b.X, b.Y)),
      });
    }
    return list;
  }

  /// <summary>Agrupa segmentos rectos colineales consecutivos (separados por puntos de elevacion).</summary>
  private static List<List<Seg>> Sides(List<Seg> segs)
  {
    var sides = new List<List<Seg>>();
    List<Seg>? current = null;
    foreach (var s in segs)
    {
      if (s.IsArc)
      {
        current = null;
        continue;
      }
      if (current != null)
      {
        var last = current[^1];
        var d1 = new Vector2d(last.B.X - last.A.X, last.B.Y - last.A.Y);
        var d2 = new Vector2d(s.B.X - s.A.X, s.B.Y - s.A.Y);
        if (d1.Length > 1e-9 && d2.Length > 1e-9 && Math.Abs(d1.GetNormal().DotProduct(d2.GetNormal()) - 1) < 1e-6)
        {
          current.Add(s);
          continue;
        }
      }
      current = new List<Seg> { s };
      sides.Add(current);
    }
    // lado que cruza el cierre de una linea cerrada
    if (sides.Count > 1 && segs.Count > 0 && !segs[0].IsArc && !segs[^1].IsArc
        && sides[0][0].Index == 0 && sides[^1][^1].Index == segs.Count - 1)
    {
      var last = sides[^1][^1];
      var first = sides[0][0];
      var d1 = new Vector2d(last.B.X - last.A.X, last.B.Y - last.A.Y);
      var d2 = new Vector2d(first.B.X - first.A.X, first.B.Y - first.A.Y);
      if (Math.Abs(d1.GetNormal().DotProduct(d2.GetNormal()) - 1) < 1e-6)
      {
        sides[^1].AddRange(sides[0]);
        sides.RemoveAt(0);
      }
    }
    return sides;
  }

  private static ObjectId FirstStyle(Autodesk.Civil.DatabaseServices.Styles.LabelStyleCollection collection)
  {
    foreach (ObjectId id in collection) return id;
    return ObjectId.Null;
  }

  private static ObjectId FindStyle(Autodesk.Civil.DatabaseServices.Styles.LabelStyleCollection collection, Transaction tr, string? name)
  {
    if (string.IsNullOrWhiteSpace(name)) return ObjectId.Null;
    var names = new List<string>();
    foreach (ObjectId id in collection)
    {
      if (tr.GetObject(id, OpenMode.ForRead) is Autodesk.Civil.DatabaseServices.Styles.LabelStyle st)
      {
        if (string.Equals(st.Name, name, StringComparison.OrdinalIgnoreCase)) return id;
        names.Add(st.Name);
      }
    }
    throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Label style '{name}' not found. Available: {string.Join(", ", names)}");
  }

  private static CivilFeatureLine FindFeatureLine(Database database, Transaction tr, string? name, string? handle, OpenMode mode)
  {
    if (!string.IsNullOrWhiteSpace(handle))
    {
      var id = database.GetObjectId(false, new Handle(Convert.ToInt64(handle, 16)), 0);
      return (CivilFeatureLine)tr.GetObject(id, mode);
    }
    var ms = (BlockTableRecord)tr.GetObject(CivilObjectUtils.GetModelSpaceBlockId(database, tr), OpenMode.ForRead);
    foreach (ObjectId id in ms)
    {
      if (id.ObjectClass.DxfName != "AECC_FEATURE_LINE") continue;
      var fl = (CivilFeatureLine)tr.GetObject(id, mode);
      if (string.Equals(fl.Name, name, StringComparison.OrdinalIgnoreCase)) return fl;
    }
    throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Feature line '{name ?? handle}' not found.");
  }

  private static Parcel FindParcel(Autodesk.Civil.ApplicationServices.CivilDocument civilDoc, Database database, Transaction tr,
    string? siteName, string? parcelName, string? handle)
  {
    if (!string.IsNullOrWhiteSpace(handle))
    {
      var id = database.GetObjectId(false, new Handle(Convert.ToInt64(handle, 16)), 0);
      return (Parcel)tr.GetObject(id, OpenMode.ForRead);
    }
    Parcel? only = null;
    var count = 0;
    foreach (ObjectId sid in civilDoc.GetSiteIds())
    {
      var site = (Site)tr.GetObject(sid, OpenMode.ForRead);
      if (!string.IsNullOrWhiteSpace(siteName) && !string.Equals(site.Name, siteName, StringComparison.OrdinalIgnoreCase)) continue;
      foreach (ObjectId pid in site.GetParcelIds())
      {
        var p = (Parcel)tr.GetObject(pid, OpenMode.ForRead);
        count++;
        only = p;
        if (!string.IsNullOrWhiteSpace(parcelName) && string.Equals(p.Name, parcelName, StringComparison.OrdinalIgnoreCase)) return p;
      }
    }
    if (string.IsNullOrWhiteSpace(parcelName) && count == 1 && only != null) return only;
    throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND",
      string.IsNullOrWhiteSpace(parcelName) ? $"There are {count} parcels; give parcelName or handle." : $"Parcel '{parcelName}' not found.");
  }

  /// <summary>Rumbo como en Civil 3D: N3° 48' 55"W.</summary>
  private static string Bearing(Point2d a, Point2d b)
  {
    var dE = b.X - a.X;
    var dN = b.Y - a.Y;
    var ang = Math.Atan2(Math.Abs(dE), Math.Abs(dN)) * 180 / Math.PI;
    var ns = dN >= 0 ? "N" : "S";
    var ew = dE >= 0 ? "E" : "W";
    return $"{ns}{Dms(ang)}{ew}";
  }

  private static string Dms(double deg)
  {
    var totalSec = Math.Round(deg * 3600);
    var d = (int)(totalSec / 3600);
    var m = (int)((totalSec - d * 3600) / 60);
    var s = (int)(totalSec - d * 3600 - m * 60);
    return $"{d}° {m:00}' {s:00}\"";
  }

  // ------------------------------------------------------------------ parcelsFromObjects
  // Equivale a Home > Parcel > Create Parcel from Objects (CREATEPARCELFROMOBJECTS).
  // { siteName? = "Site 1" (se crea si no existe), handles? (por defecto todas las LINE/ARC/
  //   polilineas del espacio modelo, filtrables por layer), layer?, eraseExisting? = false,
  //   style?, areaLabelStyle? }
  private static readonly HashSet<string> ParcelSourceDxf = new(StringComparer.OrdinalIgnoreCase)
    { "LINE", "ARC", "LWPOLYLINE", "POLYLINE" };

  public static Task<object?> ParcelsFromObjectsAsync(JsonObject? parameters)
  {
    var siteName = PluginRuntime.GetOptionalString(parameters, "siteName");
    if (string.IsNullOrWhiteSpace(siteName)) siteName = "Site 1";
    var layer = PluginRuntime.GetOptionalString(parameters, "layer");
    var erase = PluginRuntime.GetOptionalBool(parameters, "eraseExisting") ?? false;
    var style = PluginRuntime.GetOptionalString(parameters, "style");
    var areaLabelStyle = PluginRuntime.GetOptionalString(parameters, "areaLabelStyle");
    // v1.6.0: etiquetas de segmento automaticas y numeracion, como el cuadro Create Parcels - From objects.
    var lineLabelStyle = PluginRuntime.GetOptionalString(parameters, "lineLabelStyle");
    var curveLabelStyle = PluginRuntime.GetOptionalString(parameters, "curveLabelStyle");
    var labelSegments = PluginRuntime.GetOptionalBool(parameters, "labelSegments")
      ?? (!string.IsNullOrWhiteSpace(lineLabelStyle) || !string.IsNullOrWhiteSpace(curveLabelStyle));
    var renumber = PluginRuntime.GetOptionalString(parameters, "renumber");
    var handles = new List<string>();
    if (PluginRuntime.GetParameter(parameters, "handles") is JsonArray arr)
    {
      foreach (var n in arr)
      {
        var h = n?.GetValue<string>();
        if (!string.IsNullOrWhiteSpace(h)) handles.Add(h.Trim());
      }
    }

    // v1.10.0: dos pasadas. En la primera COM crea los segmentos; la segunda (otra transaccion) ya ve las
    // parcelas nuevas y les aplica estilo, estilo de etiqueta de area, etiquetas de segmentos y numeracion
    // (en la Evaluacion Final las parcelas quedaban "Open Space" con una sola pasada).
    return FromObjectsAsync();

    async Task<object?> FromObjectsAsync()
    {
    var stage = await CivilExecution.WriteAsync<(string Site, bool Created, HashSet<string> Before, HashSet<string> SegBefore, List<string> Errors, List<string> Warnings)>((doc, civilDoc, database, tr) =>
    {
      var warnings = new List<string>();
      ObjectId siteId = ObjectId.Null;
      foreach (ObjectId sid in civilDoc.GetSiteIds())
      {
        var s = (Site)tr.GetObject(sid, OpenMode.ForRead);
        if (string.Equals(s.Name, siteName, StringComparison.OrdinalIgnoreCase)) { siteId = sid; siteName = s.Name; break; }
      }
      var siteCreated = false;
      if (siteId.IsNull)
      {
        siteId = Site.Create(civilDoc, siteName);
        siteCreated = true;
      }
      var site = (Site)tr.GetObject(siteId, OpenMode.ForRead);
      var before = new HashSet<string>(EvalLnCommands.ModelSpaceIds(database, tr, "AECC_PARCEL").Select(id => id.Handle.ToString()));

      if (handles.Count == 0)
      {
        var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(database), OpenMode.ForRead);
        foreach (ObjectId id in ms)
        {
          if (!ParcelSourceDxf.Contains(id.ObjectClass.DxfName)) continue;
          var e = (AcEntity)tr.GetObject(id, OpenMode.ForRead);
          if (!string.IsNullOrWhiteSpace(layer) && !string.Equals(e.Layer, layer, StringComparison.OrdinalIgnoreCase)) continue;
          handles.Add(e.Handle.ToString());
        }
      }
      if (handles.Count == 0)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT",
          "No hay lineas, arcos ni polilineas para convertir" + (string.IsNullOrWhiteSpace(layer) ? "." : $" en la capa '{layer}'."));
      }

      var segBefore = new HashSet<string>(EvalLnCommands.ModelSpaceIds(database, tr, "AECC_PARCEL_SEGMENT").Select(id => id.Handle.ToString()));
      var errors = CivilCom.AddParcelSegments(siteName, handles, erase);
      return (siteName!, siteCreated, before, segBefore, errors, warnings);
    });

    return await CivilExecution.WriteAsync<object?>((doc, civilDoc, database, tr) =>
    {
      var warnings = stage.Warnings;
      var errors = stage.Errors;
      var site = FindSiteByName(civilDoc, tr, stage.Site);
      Dictionary<string, object?>? segLabels = null;
      if (labelSegments)
      {
        var newSegs = EvalLnCommands.ModelSpaceIds(database, tr, "AECC_PARCEL_SEGMENT").Where(id => !stage.SegBefore.Contains(id.Handle.ToString())).ToList();
        try { segLabels = EvalLnCommands.AddSegmentLabels(civilDoc, database, tr, newSegs, lineLabelStyle, curveLabelStyle, false, doc); }
        catch (Exception ex) { warnings.Add("Etiquetas de segmento: " + ex.Message); }
      }

      // v1.10.0: indexador por nombre (LookupUtils caia al primer estilo, "Open Space", sin avisar).
      ObjectId styleId = ObjectId.Null, labelId = ObjectId.Null;
      if (!string.IsNullOrWhiteSpace(style))
      {
        var col = civilDoc.Styles.ParcelStyles;
        if (col.Contains(style)) styleId = col[style];
        else warnings.Add($"No existe el estilo de parcela '{style}'.");
      }
      if (!string.IsNullOrWhiteSpace(areaLabelStyle))
      {
        var col = civilDoc.Styles.LabelStyles.ParcelLabelStyles.AreaLabelStyles;
        if (col.Contains(areaLabelStyle)) labelId = col[areaLabelStyle];
        else warnings.Add($"No existe el estilo de etiqueta de area '{areaLabelStyle}'.");
      }

      var newIds = site.GetParcelIds().Cast<ObjectId>().Where(id => !stage.Before.Contains(id.Handle.ToString())).ToList();
      foreach (var pid in newIds)
      {
        var p = (Parcel)tr.GetObject(pid, OpenMode.ForWrite);
        if (!styleId.IsNull) { try { p.StyleId = styleId; } catch (Exception ex) { warnings.Add($"Estilo {p.Name}: {ex.Message}"); } }
        if (!labelId.IsNull) { try { p.AreaSelectionLabelStyleId = labelId; } catch (Exception ex) { warnings.Add($"Etiqueta {p.Name}: {ex.Message}"); } }
      }

      Dictionary<string, object?>? renumbered = null;
      if (!string.IsNullOrWhiteSpace(renumber))
      {
        try { renumbered = EvalLnCommands.Renumber(civilDoc, tr, stage.Site, renumber, null, 1); }
        catch (Exception ex) { warnings.Add("Renumerar: " + ex.Message); }
      }

      var parcels = new List<Dictionary<string, object?>>();
      double total = 0;
      foreach (var pid in newIds)
      {
        var p = (Parcel)tr.GetObject(pid, OpenMode.ForRead);
        double? perimeter = null;
        try { using var c = p.BaseCurve; perimeter = Math.Round(c.GetDistanceAtParameter(c.EndParam), 3); } catch { }
        total += p.Area;
        parcels.Add(new Dictionary<string, object?>
        {
          ["name"] = p.Name,
          ["number"] = p.Number,
          ["handle"] = p.Handle.ToString(),
          ["area"] = Math.Round(p.Area, 3),
          ["perimeter"] = perimeter,
          ["style"] = p.StyleId.IsNull ? null : ((Autodesk.Civil.DatabaseServices.Styles.StyleBase)tr.GetObject(p.StyleId, OpenMode.ForRead)).Name,
        });
      }
      parcels = parcels.OrderBy(d => (int)d["number"]!).ToList();
      var styles = parcels.Select(d => d["style"] as string).Distinct().ToList();
      if (!string.IsNullOrWhiteSpace(style) && styles.Any(x => !string.Equals(x, style, StringComparison.OrdinalIgnoreCase)))
        warnings.Add("Algunas parcelas no tomaron el estilo " + style + ".");

      return new Dictionary<string, object?>
      {
        ["siteName"] = stage.Site,
        ["siteCreated"] = stage.Created,
        ["sourceCount"] = handles.Count,
        ["eraseExisting"] = erase,
        ["parcelCount"] = parcels.Count,
        ["totalArea"] = Math.Round(total, 3),
        ["style"] = styles.Count == 1 ? styles[0] : null,
        ["parcels"] = parcels.Select(d => new Dictionary<string, object?> { ["number"] = d["number"], ["name"] = d["name"], ["handle"] = d["handle"], ["area"] = d["area"], ["perimeter"] = d["perimeter"] }).ToList(),
        ["segmentLabels"] = segLabels,
        ["renumbered"] = renumbered == null ? null : true,
        ["errors"] = errors,
        ["warnings"] = warnings,
      };
    });
    }
  }

  private static Site FindSiteByName(Autodesk.Civil.ApplicationServices.CivilDocument civilDoc, Transaction tr, string name)
  {
    foreach (ObjectId sid in civilDoc.GetSiteIds())
    {
      var s = (Site)tr.GetObject(sid, OpenMode.ForRead);
      if (string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)) return s;
    }
    throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"No existe el emplazamiento '{name}'.");
  }
}
