using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Autodesk.AutoCAD.ApplicationServices;
using App = Autodesk.AutoCAD.ApplicationServices.Application;

namespace Civil3DMcpPlugin;

/// <summary>
/// Archivos de tareas: preparar la copia de trabajo del DWG del docente y empaquetar la entrega.
/// civil3d2025-mcp-sacred-ln - Ing. Leonard Natividad.
/// </summary>
public static class TaskFileCommands
{
  private static readonly string[] SkipExtensions = { ".bak", ".dwl", ".dwl2", ".sv$", ".tmp", ".zip", ".rar" };

  // taskPrepare { source, deliveryFolder, fileName, overwrite? = false, open? = true }
  // Crea la carpeta de entrega, copia el DWG con el nombre pedido (sin tocar el original) y lo abre.
  public static async Task<object?> TaskPrepareAsync(JsonObject? parameters)
  {
    var source = PluginRuntime.GetRequiredString(parameters, "source");
    var folder = PluginRuntime.GetRequiredString(parameters, "deliveryFolder");
    var fileName = PluginRuntime.GetRequiredString(parameters, "fileName");
    var overwrite = PluginRuntime.GetOptionalBool(parameters, "overwrite") ?? false;
    var open = PluginRuntime.GetOptionalBool(parameters, "open") ?? true;

    if (!File.Exists(source))
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"No existe el DWG de origen: {source}");
    if (!fileName.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase)) fileName += ".dwg";

    Directory.CreateDirectory(folder);
    var target = Path.Combine(folder, fileName);
    var copied = false;
    if (!File.Exists(target) || overwrite)
    {
      File.Copy(source, target, overwrite);
      copied = true;
    }

    string? opened = null;
    string? openError = null;
    if (open)
    {
      // v1.6.0: se abre desde el contexto de aplicacion (Idle). Antes se usaba
      // ExecuteInCommandContextAsync, que con cero dibujos abiertos no se ejecutaba nunca,
      // dejaba la cola bloqueada y el dibujo sin pestana.
      try
      {
        opened = await CivilExecution.RunOnIdleAsync<string?>(() => OpenOrActivate(target))
          .WaitAsync(TimeSpan.FromSeconds(90));
      }
      catch (TimeoutException)
      {
        openError = "Civil 3D no abrio el dibujo en 90 s (revise si hay un cuadro de dialogo abierto).";
      }
    }

    return new Dictionary<string, object?>
    {
      ["source"] = source,
      ["target"] = target,
      ["copied"] = copied,
      ["alreadyExisted"] = !copied,
      ["opened"] = opened,
      ["openError"] = openError,
    };
  }

  /// <summary>Abre el DWG (o activa su pestana si ya esta abierto). Llamar en contexto de aplicacion.</summary>
  public static string OpenOrActivate(string path)
  {
    foreach (Document d in App.DocumentManager)
    {
      if (string.Equals(Path.GetFullPath(d.Name), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
      {
        App.DocumentManager.MdiActiveDocument = d;
        return d.Name;
      }
    }
    var doc = App.DocumentManager.Open(path, false);
    App.DocumentManager.MdiActiveDocument = doc;
    return doc.Name;
  }

  // drawingOpen { path, readOnly? } -> abre o activa un DWG aunque no haya ningun dibujo abierto.
  public static async Task<object?> DrawingOpenAsync(JsonObject? parameters)
  {
    var path = PluginRuntime.GetRequiredString(parameters, "path");
    var readOnly = PluginRuntime.GetOptionalBool(parameters, "readOnly") ?? false;
    if (!File.Exists(path)) throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"No existe: {path}");
    var name = await CivilExecution.RunOnIdleAsync(() =>
    {
      if (!readOnly) return OpenOrActivate(path);
      var doc = App.DocumentManager.Open(path, true);
      App.DocumentManager.MdiActiveDocument = doc;
      return doc.Name;
    }).WaitAsync(TimeSpan.FromSeconds(90));
    return new Dictionary<string, object?> { ["opened"] = name, ["readOnly"] = readOnly };
  }

  // drawingClose { name?, save? = true } -> guarda (opcional) y cierra un dibujo; por defecto el activo.
  public static async Task<object?> DrawingCloseAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetOptionalString(parameters, "name");
    var save = PluginRuntime.GetOptionalBool(parameters, "save") ?? true;
    var closed = await CivilExecution.RunOnIdleAsync(() =>
    {
      Document? target = null;
      foreach (Document d in App.DocumentManager)
      {
        if (string.IsNullOrWhiteSpace(name) ? d == App.DocumentManager.MdiActiveDocument
            : d.Name.EndsWith(name, StringComparison.OrdinalIgnoreCase)) { target = d; break; }
      }
      if (target == null) throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"No esta abierto: {name}");
      var file = target.Name;
      if (save && !target.IsReadOnly) target.CloseAndSave(file); else target.CloseAndDiscard();
      return file;
    }).WaitAsync(TimeSpan.FromSeconds(90));
    return new Dictionary<string, object?> { ["closed"] = closed, ["saved"] = save };
  }

  // taskCleanup { folder, patterns? = [*.bak,*.dwl,*.dwl2,*.sv$,*.tmp], files? (rutas relativas o absolutas) }
  // Borra los archivos sobrantes de la carpeta de entrega. Los bloqueados (dibujo abierto) se informan.
  public static Task<object?> TaskCleanupAsync(JsonObject? parameters)
  {
    var folder = PluginRuntime.GetRequiredString(parameters, "folder").TrimEnd('\\', '/');
    if (!Directory.Exists(folder))
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"No existe la carpeta: {folder}");
    var patterns = new List<string>();
    if (PluginRuntime.GetParameter(parameters, "patterns") is JsonArray pa)
      foreach (var n in pa) { var v = n?.GetValue<string>(); if (!string.IsNullOrWhiteSpace(v)) patterns.Add(v); }
    if (patterns.Count == 0) patterns.AddRange(new[] { "*.bak", "*.dwl", "*.dwl2", "*.sv$", "*.tmp" });
    var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (var pat in patterns)
      foreach (var f in Directory.GetFiles(folder, pat, SearchOption.AllDirectories)) targets.Add(f);
    if (PluginRuntime.GetParameter(parameters, "files") is JsonArray fa)
      foreach (var n in fa)
      {
        var v = n?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(v)) continue;
        var full = Path.IsPathRooted(v) ? v : Path.Combine(folder, v);
        if (!Path.GetFullPath(full).StartsWith(Path.GetFullPath(folder), StringComparison.OrdinalIgnoreCase))
          throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Fuera de la carpeta de entrega: {v}");
        if (File.Exists(full)) targets.Add(full);
      }
    var deleted = new List<string>();
    var locked = new List<string>();
    foreach (var f in targets)
    {
      try { File.Delete(f); deleted.Add(Path.GetRelativePath(folder, f)); }
      catch (Exception ex) { locked.Add($"{Path.GetRelativePath(folder, f)}: {ex.Message}"); }
    }
    var remaining = Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
      .Select(f => Path.GetRelativePath(folder, f)).ToList();
    return Task.FromResult<object?>(new Dictionary<string, object?>
    {
      ["deleted"] = deleted,
      ["notDeleted"] = locked,
      ["remaining"] = remaining,
    });
  }

  // taskPack { folder, format? = "rar" | "zip", zipPath? (ruta de salida), clean? = true, closeDrawings? = true }
  // v1.7.0: cierra (guardando) los dibujos abiertos de la carpeta, borra .bak/.dwl, y empaqueta la
  // carpeta (incluida en el archivo) en .rar con WinRAR (o .zip). Devuelve entradas, bytes, SHA-256 y si
  // cabe como adjunto del conector de Gmail (unos 7.5 MB).
  public static async Task<object?> TaskPackAsync(JsonObject? parameters)
  {
    var folder = PluginRuntime.GetRequiredString(parameters, "folder").TrimEnd('\\', '/');
    var outPath = PluginRuntime.GetOptionalString(parameters, "zipPath");
    var format = (PluginRuntime.GetOptionalString(parameters, "format") ?? "rar").ToLowerInvariant();
    var clean = PluginRuntime.GetOptionalBool(parameters, "clean") ?? true;
    var closeDrawings = PluginRuntime.GetOptionalBool(parameters, "closeDrawings") ?? true;
    if (!Directory.Exists(folder))
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"No existe la carpeta: {folder}");

    var closed = closeDrawings ? await TareaLnPlusCommands.CloseDrawingsInAsync(folder) : new List<string>();
    object? cleanup = null;
    if (clean) cleanup = await TaskCleanupAsync(new JsonObject { ["folder"] = folder });

    var rarExe = format == "rar" ? TareaLnPlusCommands.FindRar() : null;
    if (format == "rar" && rarExe == null) format = "zip"; // sin WinRAR: zip
    var name = Path.GetFileName(folder);
    var parent = Path.GetDirectoryName(folder)!;
    if (string.IsNullOrWhiteSpace(outPath)) outPath = folder + (format == "rar" ? ".rar" : ".zip");

    var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
      .Where(f => !SkipExtensions.Contains(Path.GetExtension(f).ToLowerInvariant())).ToList();
    var entries = files.Select(f => new Dictionary<string, object?>
    {
      ["path"] = name + "/" + Path.GetRelativePath(folder, f).Replace('\\', '/'),
      ["bytes"] = new FileInfo(f).Length,
    }).ToList();

    if (File.Exists(outPath)) File.Delete(outPath); // se reemplaza la salida anterior
    if (format == "rar")
    {
      TareaLnPlusCommands.MakeRar(rarExe!, parent, outPath, files.Select(f => Path.GetRelativePath(parent, f)));
    }
    else
    {
      using var fs = new FileStream(outPath, FileMode.Create, FileAccess.Write);
      using var zip = new ZipArchive(fs, ZipArchiveMode.Create);
      foreach (var file in files)
      {
        var entry = zip.CreateEntry(name + "/" + Path.GetRelativePath(folder, file).Replace('\\', '/'), CompressionLevel.Optimal);
        using var src = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var dst = entry.Open();
        src.CopyTo(dst);
      }
    }

    var bytes = new FileInfo(outPath).Length;
    return new Dictionary<string, object?>
    {
      ["archive"] = outPath,
      ["format"] = format,
      ["bytes"] = bytes,
      ["sha256"] = TareaLnPlusCommands.Sha256(outPath),
      ["gmailAttachable"] = bytes <= 7_500_000,
      ["entries"] = entries,
      ["closedDrawings"] = closed,
      ["cleanup"] = cleanup,
    };
  }
}
