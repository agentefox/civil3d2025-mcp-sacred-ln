using System.Text.Json.Nodes;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using CivilFeatureLine = Autodesk.Civil.DatabaseServices.FeatureLine;

namespace Civil3DMcpPlugin;

/// <summary>
/// Edicion de lineas caracteristicas: insertar PI, PI en puntos medios y cotas,
/// y envio de comandos a la linea de comandos. Agregado por Ing. Leonard Natividad.
/// </summary>
public static class FeatureLineEditCommands
{
  // insertFeatureLinePIs: { name, points:[{x,y,z?}] }
  public static Task<object?> InsertPIsAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");
    var points = ReadPoints(parameters, "points");
    if (points.Count == 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "points is required.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var featureLine = FindByName(database, transaction, name, OpenMode.ForWrite);
      var warnings = new List<string>();
      foreach (var (x, y, z) in points)
      {
        InsertPI(featureLine, new Point3d(x, y, 0), z, warnings);
      }
      return Describe(featureLine, warnings);
    });
  }

  // insertFeatureLineMidpointPIs: { name, elevations?: number[] }
  public static Task<object?> InsertMidpointPIsAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");
    var elevations = ReadNumbers(parameters, "elevations");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var featureLine = FindByName(database, transaction, name, OpenMode.ForWrite);
      var pis = GetPoints(featureLine, Autodesk.Civil.FeatureLinePointType.PIPoint);
      if (pis.Count < 2)
      {
        throw new JsonRpcDispatchException("CIVIL3D.API_ERROR", $"Feature line '{name}' has fewer than 2 PIs.");
      }

      var midpoints = new List<Point3d>();
      for (var i = 0; i < pis.Count - 1; i++)
      {
        midpoints.Add(new Point3d((pis[i].X + pis[i + 1].X) / 2, (pis[i].Y + pis[i + 1].Y) / 2, 0));
      }
      if (elevations.Count > 0 && elevations.Count != midpoints.Count)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"elevations must have {midpoints.Count} values (one per segment).");
      }

      var warnings = new List<string>();
      for (var i = 0; i < midpoints.Count; i++)
      {
        InsertPI(featureLine, midpoints[i], elevations.Count > 0 ? elevations[i] : null, warnings);
      }

      var result = Describe(featureLine, warnings);
      result["insertedMidpoints"] = midpoints.Select((p, i) => new Dictionary<string, object?>
      {
        ["segment"] = i + 1,
        ["x"] = Math.Round(p.X, 4),
        ["y"] = Math.Round(p.Y, 4),
        ["elevation"] = elevations.Count > 0 ? elevations[i] : null,
      }).ToList();
      return result;
    });
  }

  // setFeatureLineElevations: { name, updates:[{index?, x?, y?, elevation}] }
  public static Task<object?> SetElevationsAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");
    if (PluginRuntime.GetParameter(parameters, "updates") is not JsonArray updates || updates.Count == 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "updates is required.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var featureLine = FindByName(database, transaction, name, OpenMode.ForWrite);
      var warnings = new List<string>();
      foreach (var node in updates)
      {
        if (node is not JsonObject u)
        {
          continue;
        }
        var elevation = u["elevation"]?.GetValue<double>()
          ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Each update needs elevation.");
        int index;
        if (u["index"] != null)
        {
          index = u["index"]!.GetValue<int>();
        }
        else
        {
          var x = u["x"]?.GetValue<double>() ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Each update needs index or x,y.");
          var y = u["y"]?.GetValue<double>() ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Each update needs index or x,y.");
          index = NearestIndex(featureLine, x, y);
        }
        if (!SetElevation(featureLine, index, elevation))
        {
          warnings.Add($"Elevation for point {index} could not be set.");
        }
      }
      return Describe(featureLine, warnings);
    });
  }

  // sendCommand: { command }
  public static Task<object?> SendCommandAsync(JsonObject? parameters)
  {
    var command = PluginRuntime.GetRequiredString(parameters, "command");
    var text = command.EndsWith(" ") || command.EndsWith("\n") ? command : command + " ";
    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      doc.SendStringToExecute(text, true, false, false);
      return new Dictionary<string, object?> { ["sent"] = command, ["queued"] = true };
    });
  }

  // ------------------------------------------------------------------ helpers

  private static void InsertPI(DBObject featureLine, Point3d point, double? elevation, List<string> warnings)
  {
    var inserted = featureLine is CivilFeatureLine typedLine
      ? TryTyped(() => typedLine.InsertPIPoint(point))
      : false;
    if (!inserted && !Civil3DCompatibility.TryInvokeMethod(featureLine, "InsertPIPoint", out _, point)
        && !Civil3DCompatibility.TryInvokeMethod(featureLine, "InsertPI", out _, point))
    {
      warnings.Add($"InsertPI failed at ({point.X:F3}, {point.Y:F3}).");
      return;
    }
    if (elevation.HasValue)
    {
      var index = NearestIndex(featureLine, point.X, point.Y);
      if (!SetElevation(featureLine, index, elevation.Value))
      {
        warnings.Add($"Elevation {elevation.Value} could not be set at ({point.X:F3}, {point.Y:F3}).");
      }
    }
  }

  private static bool SetElevation(DBObject featureLine, int index, double elevation)
  {
    if (featureLine is CivilFeatureLine typedLine && TryTyped(() => typedLine.SetPointElevation(index, elevation)))
    {
      return true;
    }
    return Civil3DCompatibility.TryInvokeMethod(featureLine, "SetPointElevation", out _, index, elevation);
  }

  private static bool TryTyped(Action action)
  {
    try
    {
      action();
      return true;
    }
    catch (Exception ex)
    {
      PluginLog.Warn("FeatureLineEdit", $"FeatureLine edit failed: {ex.Message}");
      return false;
    }
  }

  private static int NearestIndex(DBObject featureLine, double x, double y)
  {
    var all = GetPoints(featureLine, Autodesk.Civil.FeatureLinePointType.AllPoints);
    var best = 0;
    var bestDistance = double.MaxValue;
    for (var i = 0; i < all.Count; i++)
    {
      var d = Math.Pow(all[i].X - x, 2) + Math.Pow(all[i].Y - y, 2);
      if (d < bestDistance)
      {
        bestDistance = d;
        best = i;
      }
    }
    return best;
  }

  private static List<Point3d> GetPoints(DBObject featureLine, Autodesk.Civil.FeatureLinePointType type)
  {
    return featureLine is CivilFeatureLine typed
      ? typed.GetPoints(type).Cast<Point3d>().ToList()
      : new List<Point3d>();
  }

  private static DBObject FindByName(Database database, Transaction transaction, string name, OpenMode mode)
  {
    var modelSpaceId = CivilObjectUtils.GetModelSpaceBlockId(database, transaction);
    var modelSpace = (BlockTableRecord)transaction.GetObject(modelSpaceId, OpenMode.ForRead);
    foreach (ObjectId id in modelSpace)
    {
      if (id.ObjectClass.Name.IndexOf("FeatureLine", StringComparison.OrdinalIgnoreCase) < 0)
      {
        continue;
      }
      var obj = transaction.GetObject(id, OpenMode.ForRead);
      if (obj is CivilFeatureLine && string.Equals(CivilObjectUtils.GetName(obj), name, StringComparison.OrdinalIgnoreCase))
      {
        return mode == OpenMode.ForWrite ? transaction.GetObject(id, OpenMode.ForWrite) : obj;
      }
    }
    throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Feature line '{name}' not found.");
  }

  private static Dictionary<string, object?> Describe(DBObject featureLine, List<string> warnings)
  {
    var all = GetPoints(featureLine, Autodesk.Civil.FeatureLinePointType.AllPoints);
    return new Dictionary<string, object?>
    {
      ["name"] = CivilObjectUtils.GetName(featureLine),
      ["handle"] = CivilObjectUtils.GetHandle(featureLine),
      ["vertexCount"] = all.Count,
      ["vertices"] = all.Select((p, i) => new Dictionary<string, object?>
      {
        ["index"] = i,
        ["x"] = Math.Round(p.X, 4),
        ["y"] = Math.Round(p.Y, 4),
        ["z"] = Math.Round(p.Z, 3),
      }).ToList(),
      ["warnings"] = warnings,
    };
  }

  private static List<(double X, double Y, double? Z)> ReadPoints(JsonObject? parameters, string key)
  {
    var list = new List<(double, double, double?)>();
    if (PluginRuntime.GetParameter(parameters, key) is JsonArray array)
    {
      foreach (var node in array)
      {
        if (node is JsonObject p && p["x"] != null && p["y"] != null)
        {
          list.Add((p["x"]!.GetValue<double>(), p["y"]!.GetValue<double>(), p["z"]?.GetValue<double>()));
        }
      }
    }
    return list;
  }

  private static List<double> ReadNumbers(JsonObject? parameters, string key)
  {
    var list = new List<double>();
    if (PluginRuntime.GetParameter(parameters, key) is JsonArray array)
    {
      foreach (var node in array)
      {
        if (node != null)
        {
          list.Add(node.GetValue<double>());
        }
      }
    }
    return list;
  }
}
