using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using App = Autodesk.AutoCAD.ApplicationServices.Application;
using CivilSurface = Autodesk.Civil.DatabaseServices.Surface;
using StyleBase = Autodesk.Civil.DatabaseServices.Styles.StyleBase;

namespace Civil3DMcpPlugin;

/// <summary>
/// v1.7.0 - acciones de una sola llamada para tareas ICIP (menos tokens y menos pasos):
/// resumen del dibujo, crear obra lineal, cambiar datos de partes de tuberias, fuentes para el PDF
/// y empaquetado .rar/.zip de la entrega. Probado con civil3d_execute en Civil 3D 2025 (S9.1 y S10).
/// civil3d2025-mcp-sacred-ln - Ing. Leonard Natividad.
/// </summary>
public static class TareaLnPlusCommands
{
  private static double R(double v, int d = 2) => Math.Round(v, d);

  private static string StyleName(Transaction tr, ObjectId id)
  {
    if (id.IsNull) return "";
    try { return ((StyleBase)tr.GetObject(id, OpenMode.ForRead)).Name; } catch { return ""; }
  }

  private static string? Material(Pipe p)
  {
    try
    {
      foreach (PartDataField f in p.PartData.GetAllDataFields())
        if (f.Context == PartContextType.Material) return f.Value?.ToString();
    }
    catch { }
    return null;
  }

  // ------------------------------------------------------------------ taskSummary
  // Resumen compacto de lo que suele nombrar un enunciado: superficies, alineamientos con perfiles,
  // ensamblajes, obras lineales (lineas base, regiones, objetivos), redes con tubos (material),
  // emplazamientos con parcelas y lineas caracteristicas, vistas de perfil. Solo lectura.
  public static Task<object?> TaskSummaryAsync(JsonObject? parameters)
  {
    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, tr) =>
    {
      var surfaces = new List<object>();
      foreach (ObjectId id in civilDoc.GetSurfaceIds())
      {
        var s = (CivilSurface)tr.GetObject(id, OpenMode.ForRead);
        surfaces.Add(new Dictionary<string, object?> { ["name"] = s.Name, ["layer"] = s.Layer, ["style"] = StyleName(tr, s.StyleId) });
      }

      var alignments = new List<object>();
      foreach (ObjectId id in civilDoc.GetAlignmentIds())
      {
        var a = (Alignment)tr.GetObject(id, OpenMode.ForRead);
        var profiles = new List<string>();
        foreach (ObjectId pid in a.GetProfileIds())
        {
          var p = (Profile)tr.GetObject(pid, OpenMode.ForRead);
          profiles.Add($"{p.Name} ({p.ProfileType})");
        }
        var views = a.GetProfileViewIds().Count;
        alignments.Add(new Dictionary<string, object?>
        {
          ["name"] = a.Name, ["start"] = R(a.StartingStation), ["end"] = R(a.EndingStation),
          ["profiles"] = profiles, ["profileViews"] = views,
        });
      }

      var assemblies = new List<string>();
      foreach (ObjectId id in civilDoc.AssemblyCollection)
        assemblies.Add(((Assembly)tr.GetObject(id, OpenMode.ForRead)).Name);

      var corridors = new List<object>();
      foreach (ObjectId id in civilDoc.CorridorCollection)
        corridors.Add(CorridorInfo((Corridor)tr.GetObject(id, OpenMode.ForRead), tr));

      var networks = new List<object>();
      foreach (ObjectId nid in civilDoc.GetPipeNetworkIds())
      {
        var n = (Network)tr.GetObject(nid, OpenMode.ForRead);
        var pipes = new List<object>();
        foreach (ObjectId pid in n.GetPipeIds())
        {
          var p = (Pipe)tr.GetObject(pid, OpenMode.ForRead);
          pipes.Add(new Dictionary<string, object?>
          {
            ["name"] = p.Name, ["size"] = p.PartSizeName, ["material"] = Material(p),
            ["length"] = R(p.Length2DCenterToCenter), ["slope"] = R(p.Slope * 100, 3),
          });
        }
        string parts = "";
        try { parts = ((Autodesk.Civil.DatabaseServices.Styles.PartsList)tr.GetObject(n.PartsListId, OpenMode.ForRead)).Name; } catch { }
        networks.Add(new Dictionary<string, object?>
        {
          ["name"] = n.Name, ["partsList"] = parts, ["structures"] = n.GetStructureIds().Count, ["pipes"] = pipes,
        });
      }

      var sites = new List<object>();
      foreach (ObjectId sid in civilDoc.GetSiteIds())
      {
        var s = (Site)tr.GetObject(sid, OpenMode.ForRead);
        sites.Add(new Dictionary<string, object?>
        {
          ["name"] = s.Name, ["parcels"] = s.GetParcelIds().Count, ["featureLines"] = s.GetFeatureLineIds().Count,
        });
      }

      return new Dictionary<string, object?>
      {
        ["drawing"] = Path.GetFileName(doc.Name),
        ["surfaces"] = surfaces, ["alignments"] = alignments, ["assemblies"] = assemblies,
        ["corridors"] = corridors, ["pipeNetworks"] = networks, ["sites"] = sites,
        ["points"] = civilDoc.CogoPoints.Count,
      };
    });
  }

  private static Dictionary<string, object?> CorridorInfo(Corridor c, Transaction tr)
  {
    var baselines = new List<object>();
    foreach (Baseline bl in c.Baselines)
    {
      string al = "", pr = "";
      try { al = ((Alignment)tr.GetObject(bl.AlignmentId, OpenMode.ForRead)).Name; } catch { }
      try { pr = ((Profile)tr.GetObject(bl.ProfileId, OpenMode.ForRead)).Name; } catch { }
      var regions = new List<object>();
      foreach (BaselineRegion rg in bl.BaselineRegions)
      {
        string asm = "";
        try { asm = ((Assembly)tr.GetObject(rg.AssemblyId, OpenMode.ForRead)).Name; } catch { }
        var targets = new List<string>();
        try
        {
          foreach (SubassemblyTargetInfo t in rg.GetTargets())
          {
            var names = new List<string>();
            foreach (ObjectId tid in t.TargetIds)
            {
              var o = tr.GetObject(tid, OpenMode.ForRead);
              names.Add(o.GetType().GetProperty("Name")?.GetValue(o)?.ToString() ?? o.GetType().Name);
            }
            if (names.Count > 0) targets.Add($"{t.SubassemblyName}/{t.DisplayName}={string.Join("+", names)}");
          }
        }
        catch { }
        var s = rg.AppliedAssemblySetting;
        regions.Add(new Dictionary<string, object?>
        {
          ["name"] = rg.Name, ["assembly"] = asm, ["start"] = R(rg.StartStation), ["end"] = R(rg.EndStation),
          ["frequency"] = R(s.FrequencyAlongTangents), ["targets"] = targets,
        });
      }
      baselines.Add(new Dictionary<string, object?> { ["name"] = bl.Name, ["alignment"] = al, ["profile"] = pr, ["regions"] = regions });
    }
    return new Dictionary<string, object?>
    {
      ["name"] = c.Name, ["style"] = StyleName(tr, c.StyleId), ["layer"] = c.Layer,
      ["outOfDate"] = c.IsOutOfDate, ["baselines"] = baselines,
    };
  }

  // ------------------------------------------------------------------ corridorCreate
  // { name, alignment, profile, assembly, surface?, style?, layer?, frequency?, rebuild? = true }
  // Igual que el cuadro Create Corridor: una linea base Alignment and Profile, una region en todo el
  // alineamiento, objetivos de superficie de todos los subensamblajes = surface, frecuencias y capa de
  // la configuracion del dibujo (CreateCorridor / ObjectLayerSettings) salvo que se indiquen.
  public static Task<object?> CorridorCreateAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");
    var alignmentName = PluginRuntime.GetRequiredString(parameters, "alignment");
    var profileName = PluginRuntime.GetRequiredString(parameters, "profile");
    var assemblyName = PluginRuntime.GetRequiredString(parameters, "assembly");
    var surfaceName = PluginRuntime.GetOptionalString(parameters, "surface");
    var styleName = PluginRuntime.GetOptionalString(parameters, "style");
    var layer = PluginRuntime.GetOptionalString(parameters, "layer");
    var frequency = PluginRuntime.GetOptionalDouble(parameters, "frequency");
    var rebuild = PluginRuntime.GetOptionalBool(parameters, "rebuild") ?? true;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, tr) =>
    {
      foreach (ObjectId cid0 in civilDoc.CorridorCollection)
        if (((Corridor)tr.GetObject(cid0, OpenMode.ForRead)).Name == name)
          throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Ya existe la obra lineal {name}");

      Alignment? alignment = null;
      foreach (ObjectId id in civilDoc.GetAlignmentIds())
      {
        var a = (Alignment)tr.GetObject(id, OpenMode.ForRead);
        if (string.Equals(a.Name, alignmentName, StringComparison.OrdinalIgnoreCase)) { alignment = a; break; }
      }
      if (alignment == null) throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"No existe el alineamiento {alignmentName}");
      var profileId = ObjectId.Null;
      foreach (ObjectId pid in alignment.GetProfileIds())
        if (string.Equals(((Profile)tr.GetObject(pid, OpenMode.ForRead)).Name, profileName, StringComparison.OrdinalIgnoreCase)) { profileId = pid; break; }
      if (profileId.IsNull) throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"El alineamiento {alignment.Name} no tiene el perfil {profileName}");
      var assemblyId = ObjectId.Null;
      foreach (ObjectId id in civilDoc.AssemblyCollection)
        if (string.Equals(((Assembly)tr.GetObject(id, OpenMode.ForRead)).Name, assemblyName, StringComparison.OrdinalIgnoreCase)) { assemblyId = id; break; }
      if (assemblyId.IsNull) throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"No existe el ensamblaje {assemblyName}");
      var surfaceId = ObjectId.Null;
      if (!string.IsNullOrWhiteSpace(surfaceName))
      {
        foreach (ObjectId id in civilDoc.GetSurfaceIds())
          if (string.Equals(((CivilSurface)tr.GetObject(id, OpenMode.ForRead)).Name, surfaceName, StringComparison.OrdinalIgnoreCase)) { surfaceId = id; break; }
        if (surfaceId.IsNull) throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"No existe la superficie {surfaceName}");
      }

      var corridorId = civilDoc.CorridorCollection.Add(name);
      var c = (Corridor)tr.GetObject(corridorId, OpenMode.ForWrite);

      if (!string.IsNullOrWhiteSpace(styleName))
      {
        var found = false;
        foreach (ObjectId sid in civilDoc.Styles.CorridorStyles)
          if (string.Equals(StyleName(tr, sid), styleName, StringComparison.OrdinalIgnoreCase)) { c.StyleId = sid; found = true; break; }
        if (!found) throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"No existe el estilo de obra lineal {styleName}");
      }
      if (string.IsNullOrWhiteSpace(layer))
      {
        try
        {
          var ls = civilDoc.Settings.DrawingSettings.ObjectLayerSettings.GetObjectLayerSetting(Autodesk.Civil.Settings.SettingsObjectLayerType.Corridor);
          if (!ls.LayerId.IsNull) layer = ((LayerTableRecord)tr.GetObject(ls.LayerId, OpenMode.ForRead)).Name;
        }
        catch { }
      }
      if (!string.IsNullOrWhiteSpace(layer)) c.Layer = layer;

      var bl = c.Baselines.Add("BL - " + alignment.Name, alignment.ObjectId, profileId);
      var rg = bl.BaselineRegions.Add("RG - " + assemblyName, assemblyId);

      // Frecuencias como el cuadro (configuracion del comando CreateCorridor) o la indicada.
      var s = rg.AppliedAssemblySetting;
      double ft = 20, fc = 20, fs = 20, fp = 20;
      try
      {
        var ai = civilDoc.Settings.GetSettings<Autodesk.Civil.Settings.SettingsCmdCreateCorridor>().AssemblyInsertion;
        ft = ai.FrequencyAlongTangents.Value; fc = ai.FrequencyAlongCurves.Value;
        fs = ai.FrequencyAlongSpirals.Value; fp = ai.FrequencyAlongProfileCurves.Value;
        s.AppliedAtHorizontalGeometryPoints = ai.HorizontalGeometryPoints.Value;
        s.AppliedAtProfileGeometryPoints = ai.ProfileGeometryPoints.Value;
        s.AppliedAtProfileHighLowPoints = ai.ProfileHighLowPoints.Value;
        s.AppliedAtSuperelevationCriticalPoints = ai.SuperelevationCriticalPoints.Value;
      }
      catch { }
      if (frequency.HasValue) { ft = fc = fs = fp = frequency.Value; }
      s.FrequencyAlongTangents = ft; s.FrequencyAlongCurves = fc; s.FrequencyAlongSpirals = fs; s.FrequencyAlongProfileCurves = fp;

      var surfaceTargets = 0;
      if (!surfaceId.IsNull)
      {
        var tg = rg.GetTargets();
        foreach (SubassemblyTargetInfo t in tg)
        {
          if (t.TargetType != SubassemblyLogicalNameType.Surface) continue;
          var ids = new ObjectIdCollection { surfaceId };
          t.TargetIds = ids;
          surfaceTargets++;
        }
        rg.SetTargets(tg);
      }

      if (rebuild) c.Rebuild();
      var info = CorridorInfo(c, tr);
      info["surfaceTargetsSet"] = surfaceTargets;
      info["rebuilt"] = rebuild;
      return info;
    });
  }

  // ------------------------------------------------------------------ pipeSetPartData
  // { network, pipes?: [nombres] (por defecto todos), field? = "Material", value }
  // Cambia un dato de parte editable (p. ej. Material de PVC a Ductile Iron) como en
  // Pipe Properties > Part Properties > Part Data. Devuelve antes y despues por tubo.
  public static Task<object?> PipeSetPartDataAsync(JsonObject? parameters)
  {
    var networkName = PluginRuntime.GetRequiredString(parameters, "network");
    var field = PluginRuntime.GetOptionalString(parameters, "field") ?? "Material";
    var value = PluginRuntime.GetRequiredString(parameters, "value");
    var only = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    if (PluginRuntime.GetParameter(parameters, "pipes") is JsonArray pa)
      foreach (var n in pa) { var v = n?.GetValue<string>(); if (!string.IsNullOrWhiteSpace(v)) only.Add(v); }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, tr) =>
    {
      Network? net = null;
      foreach (ObjectId nid in civilDoc.GetPipeNetworkIds())
      {
        var n = (Network)tr.GetObject(nid, OpenMode.ForRead);
        if (string.Equals(n.Name, networkName, StringComparison.OrdinalIgnoreCase)) { net = n; break; }
      }
      if (net == null) throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"No existe la red {networkName}");

      var changed = new List<object>();
      foreach (ObjectId pid in net.GetPipeIds())
      {
        var p = (Pipe)tr.GetObject(pid, OpenMode.ForWrite);
        if (only.Count > 0 && !only.Contains(p.Name)) continue;
        var pd = p.PartData;
        PartDataField? target = null;
        foreach (PartDataField f in pd.GetAllDataFields())
        {
          if (string.Equals(f.Description, field, StringComparison.OrdinalIgnoreCase) || string.Equals(f.Name, field, StringComparison.OrdinalIgnoreCase)
              || (field.Equals("Material", StringComparison.OrdinalIgnoreCase) && f.Context == PartContextType.Material))
          { target = f; break; }
        }
        if (target == null) throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"{p.Name} no tiene el campo {field}");
        if (target.IsReadOnly) throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"El campo {field} de {p.Name} es de solo lectura");
        var before = target.Value?.ToString();
        target.Value = value;
        p.PartData = pd;
        string? after = null;
        foreach (PartDataField f in p.PartData.GetAllDataFields())
          if (f.Name == target.Name) after = f.Value?.ToString();
        changed.Add(new Dictionary<string, object?> { ["pipe"] = p.Name, ["before"] = before, ["after"] = after, ["length"] = R(p.Length2DCenterToCenter) });
      }
      if (only.Count > 0 && changed.Count < only.Count)
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", "Algun tubo indicado no esta en la red");
      return new Dictionary<string, object?> { ["network"] = net.Name, ["field"] = field, ["pipes"] = changed };
    });
  }

  // ------------------------------------------------------------------ taskFonts
  // { folder? = D:\MCP\fonts } copia Arial (normal, negrita, cursiva) para generar el PDF con la letra real.
  public static Task<object?> TaskFontsAsync(JsonObject? parameters)
  {
    var folder = PluginRuntime.GetOptionalString(parameters, "folder") ?? @"D:\MCP\fonts";
    Directory.CreateDirectory(folder);
    var fontsDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
    var copied = new List<string>();
    foreach (var f in new[] { "arial.ttf", "arialbd.ttf", "ariali.ttf", "arialbi.ttf" })
    {
      var src = Path.Combine(fontsDir, f);
      if (!File.Exists(src)) continue;
      File.Copy(src, Path.Combine(folder, f), true);
      copied.Add(Path.Combine(folder, f));
    }
    return Task.FromResult<object?>(new Dictionary<string, object?> { ["folder"] = folder, ["files"] = copied });
  }

  // ------------------------------------------------------------------ rar
  internal static string? FindRar()
  {
    foreach (var p in new[] { @"C:\Program Files\WinRAR\Rar.exe", @"C:\Program Files (x86)\WinRAR\Rar.exe" })
      if (File.Exists(p)) return p;
    return null;
  }

  /// <summary>Crea rarPath con los archivos (rutas relativas a parent, incluida la carpeta). Devuelve la salida de Rar.</summary>
  internal static string MakeRar(string rarExe, string parent, string rarPath, IEnumerable<string> relativeFiles)
  {
    var psi = new ProcessStartInfo(rarExe)
    {
      WorkingDirectory = parent, UseShellExecute = false, CreateNoWindow = true,
      RedirectStandardOutput = true, RedirectStandardError = true,
    };
    foreach (var a in new[] { "a", "-m5", "-y", "-idq", rarPath }) psi.ArgumentList.Add(a);
    foreach (var f in relativeFiles) psi.ArgumentList.Add(f);
    using var proc = Process.Start(psi) ?? throw new JsonRpcDispatchException("CIVIL3D.API_ERROR", "No se pudo iniciar Rar.exe");
    var output = proc.StandardOutput.ReadToEnd() + proc.StandardError.ReadToEnd();
    if (!proc.WaitForExit(300000)) { try { proc.Kill(); } catch { } throw new JsonRpcDispatchException("CIVIL3D.API_ERROR", "Rar.exe no termino en 5 min"); }
    if (proc.ExitCode != 0) throw new JsonRpcDispatchException("CIVIL3D.API_ERROR", $"Rar.exe termino con codigo {proc.ExitCode}: {output}");
    return output;
  }

  internal static string Sha256(string path)
  {
    using var sha = SHA256.Create();
    using var s = File.OpenRead(path);
    return Convert.ToHexString(sha.ComputeHash(s)).ToLowerInvariant();
  }

  /// <summary>Cierra (guardando) los dibujos abiertos que esten dentro de la carpeta. Devuelve sus nombres.</summary>
  internal static async Task<List<string>> CloseDrawingsInAsync(string folder)
  {
    var full = Path.GetFullPath(folder).TrimEnd('\\') + "\\";
    return await CivilExecution.RunOnIdleAsync(() =>
    {
      var closed = new List<string>();
      var docs = new List<Document>();
      foreach (Document d in App.DocumentManager) docs.Add(d);
      foreach (var d in docs)
      {
        string path;
        try { path = Path.GetFullPath(d.Name); } catch { continue; }
        if (!path.StartsWith(full, StringComparison.OrdinalIgnoreCase)) continue;
        if (d.IsReadOnly) d.CloseAndDiscard(); else d.CloseAndSave(d.Name);
        closed.Add(Path.GetFileName(path));
      }
      return closed;
    }).WaitAsync(TimeSpan.FromSeconds(120));
  }
}
