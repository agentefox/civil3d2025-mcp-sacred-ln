using System.Text.Json.Nodes;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.Civil.ApplicationServices;
using CivilSite = Autodesk.Civil.DatabaseServices.Site;
using CivilFeatureLine = Autodesk.Civil.DatabaseServices.FeatureLine;

namespace Civil3DMcpPlugin;

/// <summary>
/// Emplazamientos (Sites) y conversion de objetos a lineas caracteristicas.
/// Agregado por Ing. Leonard Natividad (Civil 3D 2025).
/// </summary>
public static class SiteCommands
{
  private static readonly string[] DisplayModeProps = { "SiteDisplayMode", "DisplayMode" };
  private static readonly string[] AutoCounterProps = { "NextAutoCounterParcel", "NextAutoParcelCounter", "NextAutomaticAreaCounter" };
  private static readonly string[] ManualCounterProps = { "NextManualCounterParcel", "NextManualParcelCounter", "NextManualAreaCounter" };
  private static readonly string[] ElevationProps = { "SiteElevation", "Elevation" };

  public static Task<object?> ListSitesAsync()
  {
    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var sites = new List<Dictionary<string, object?>>();
      foreach (ObjectId siteId in civilDoc.GetSiteIds())
      {
        sites.Add(ToSiteSummary(transaction.GetObject(siteId, OpenMode.ForRead)));
      }
      return new Dictionary<string, object?> { ["sites"] = sites };
    });
  }

  public static Task<object?> CreateSiteAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");
    var description = PluginRuntime.GetOptionalString(parameters, "description");
    var displayMode = PluginRuntime.GetOptionalString(parameters, "displayMode");
    var elevation = PluginRuntime.GetOptionalDouble(parameters, "siteElevation");
    var autoCounter = PluginRuntime.GetOptionalInt(parameters, "nextAutoCounterParcel");
    var manualCounter = PluginRuntime.GetOptionalInt(parameters, "nextManualCounterParcel");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      if (!FindSiteId(civilDoc, transaction, name).IsNull)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Site '{name}' already exists.");
      }

      var siteId = CivilSite.Create(civilDoc, name);
      var site = transaction.GetObject(siteId, OpenMode.ForWrite);
      var warnings = new List<string>();

      if (!string.IsNullOrWhiteSpace(description) && !Civil3DCompatibility.TrySetProperty(site, "Description", description))
      {
        warnings.Add("Description not set.");
      }
      // Civil 3D 2025: Site (.NET) no expone modo ni contadores; se usan por COM (AeccSite).
      var comSite = CivilCom.Site(name);
      if (!string.IsNullOrWhiteSpace(displayMode))
      {
        var candidates = new[] { displayMode, displayMode + "s", displayMode.Replace("Elevation", "Elevations") };
        var comMode = CivilCom.DisplayModeValue(displayMode);
        if (!TrySetAny(site, DisplayModeProps, candidates)
            && !(comMode.HasValue && CivilCom.Set(comSite, "DisplayMode", comMode.Value)))
        {
          warnings.Add($"Display mode '{displayMode}' could not be applied.");
        }
      }
      if (elevation.HasValue && !TrySetAny(site, ElevationProps, new object[] { elevation.Value }))
      {
        warnings.Add("Site elevation not set.");
      }
      if (autoCounter.HasValue && !TrySetAny(site, AutoCounterProps, new object[] { autoCounter.Value })
          && !CivilCom.Set(comSite, "NextAutoCounterParcel", autoCounter.Value))
      {
        warnings.Add("Next automatic parcel counter not set.");
      }
      if (manualCounter.HasValue && !TrySetAny(site, ManualCounterProps, new object[] { manualCounter.Value })
          && !CivilCom.Set(comSite, "NextManualCounterParcel", manualCounter.Value))
      {
        warnings.Add("Next manual parcel counter not set.");
      }

      var result = ToSiteSummary(site);
      result["created"] = true;
      result["warnings"] = warnings;
      return result;
    });
  }

  public static Task<object?> CreateFeatureLineFromObjectAsync(JsonObject? parameters)
  {
    var sourceHandle = PluginRuntime.GetRequiredString(parameters, "sourceHandle");
    var siteName = PluginRuntime.GetOptionalString(parameters, "siteName");
    var name = PluginRuntime.GetOptionalString(parameters, "name");
    var layer = PluginRuntime.GetOptionalString(parameters, "layer");
    var styleName = PluginRuntime.GetOptionalString(parameters, "styleName");
    var eraseSource = PluginRuntime.GetOptionalBool(parameters, "eraseSource") ?? true;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      long handleValue;
      try { handleValue = Convert.ToInt64(sourceHandle, 16); }
      catch { throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Invalid handle '{sourceHandle}'."); }

      if (!database.TryGetObjectId(new Handle(handleValue), out var sourceId) || sourceId.IsNull || sourceId.IsErased)
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"No object with handle '{sourceHandle}'.");
      }

      var source = transaction.GetObject(sourceId, OpenMode.ForWrite);
      if (source is not (Polyline or Polyline2d or Polyline3d or Line or Arc))
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Object '{sourceHandle}' is a {source.GetType().Name}; expected a polyline, line or arc.");
      }

      var siteId = ObjectId.Null;
      if (!string.IsNullOrWhiteSpace(siteName))
      {
        siteId = FindSiteId(civilDoc, transaction, siteName);
        if (siteId.IsNull)
        {
          throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Site '{siteName}' not found.");
        }
      }

      var featureLineId = siteId.IsNull
        ? CivilFeatureLine.Create(name, sourceId)
        : CivilFeatureLine.Create(name, sourceId, siteId);
      var featureLine = transaction.GetObject(featureLineId, OpenMode.ForWrite);
      var warnings = new List<string>();

      if (!string.IsNullOrWhiteSpace(name))
      {
        CivilObjectUtils.TrySetName(featureLine, name);
      }
      if (!string.IsNullOrWhiteSpace(layer))
      {
        CivilObjectUtils.TrySetLayer(featureLine, layer, database, transaction);
      }
      if (!string.IsNullOrWhiteSpace(styleName))
      {
        var styles = civilDoc.Styles.FeatureLineStyles;
        if (styles.Contains(styleName))
        {
          if (!Civil3DCompatibility.TrySetProperty(featureLine, "StyleId", styles[styleName]))
          {
            warnings.Add($"Style '{styleName}' could not be applied.");
          }
        }
        else
        {
          warnings.Add($"Style '{styleName}' not found.");
        }
      }
      if (eraseSource)
      {
        source.Erase();
      }

      var vertexCount = featureLine is CivilFeatureLine typed
        ? typed.GetPoints(Autodesk.Civil.FeatureLinePointType.AllPoints).Count
        : 0;

      return new Dictionary<string, object?>
      {
        ["name"] = CivilObjectUtils.GetName(featureLine) ?? name,
        ["handle"] = CivilObjectUtils.GetHandle(featureLine),
        ["site"] = siteId.IsNull ? null : CivilObjectUtils.GetName(transaction.GetObject(siteId, OpenMode.ForRead)),
        ["layer"] = CivilObjectUtils.GetStringProperty(featureLine, "Layer"),
        ["vertexCount"] = vertexCount,
        ["sourceErased"] = eraseSource,
        ["warnings"] = warnings,
        ["created"] = true,
      };
    });
  }

  internal static ObjectId FindSiteId(CivilDocument civilDoc, Transaction transaction, string name)
  {
    foreach (ObjectId siteId in civilDoc.GetSiteIds())
    {
      var site = transaction.GetObject(siteId, OpenMode.ForRead);
      if (string.Equals(CivilObjectUtils.GetName(site), name, StringComparison.OrdinalIgnoreCase))
      {
        return siteId;
      }
    }
    return ObjectId.Null;
  }

  private static bool TrySetAny(DBObject target, string[] propertyNames, object[] values)
  {
    foreach (var property in propertyNames)
    {
      foreach (var value in values)
      {
        if (Civil3DCompatibility.TrySetProperty(target, property, value))
        {
          return true;
        }
      }
    }
    return false;
  }

  private static object? ReadAny(DBObject target, string[] propertyNames)
  {
    foreach (var property in propertyNames)
    {
      var value = Civil3DCompatibility.GetPropertyValue(target, property);
      if (value != null)
      {
        return value is Enum ? value.ToString() : value;
      }
    }
    return null;
  }

  private static Dictionary<string, object?> ToSiteSummary(DBObject site)
  {
    int? featureLineCount = null;
    if (Civil3DCompatibility.TryInvokeMethod(site, "GetFeatureLineIds", out var ids))
    {
      featureLineCount = CivilObjectUtils.ToObjectIds(ids).Count();
    }

    var siteName = CivilObjectUtils.GetName(site);
    var comSite = string.IsNullOrWhiteSpace(siteName) ? null : CivilCom.Site(siteName);
    return new Dictionary<string, object?>
    {
      ["name"] = siteName,
      ["handle"] = CivilObjectUtils.GetHandle(site),
      ["description"] = CivilObjectUtils.GetStringProperty(site, "Description"),
      ["displayMode"] = ReadAny(site, DisplayModeProps)?.ToString() ?? CivilCom.DisplayModeName(CivilCom.Get(comSite, "DisplayMode")),
      ["siteElevation"] = ReadAny(site, ElevationProps),
      ["nextAutoCounterParcel"] = ReadAny(site, AutoCounterProps) ?? CivilCom.Get(comSite, "NextAutoCounterParcel"),
      ["nextManualCounterParcel"] = ReadAny(site, ManualCounterProps) ?? CivilCom.Get(comSite, "NextManualCounterParcel"),
      ["featureLineCount"] = featureLineCount,
    };
  }
}
