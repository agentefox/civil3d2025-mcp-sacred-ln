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
  private static readonly string[] SkipExtensions = { ".bak", ".dwl", ".dwl2", ".sv$", ".tmp", ".zip" };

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
    if (open)
    {
      opened = await CivilExecution.ExecuteInCommandContextAsync<string?>(() =>
      {
        foreach (Document d in App.DocumentManager)
        {
          if (string.Equals(Path.GetFullPath(d.Name), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
          {
            App.DocumentManager.MdiActiveDocument = d;
            return Task.FromResult<string?>(d.Name);
          }
        }
        var doc = App.DocumentManager.Open(target, false);
        App.DocumentManager.MdiActiveDocument = doc;
        return Task.FromResult<string?>(doc.Name);
      });
    }

    return new Dictionary<string, object?>
    {
      ["source"] = source,
      ["target"] = target,
      ["copied"] = copied,
      ["alreadyExisted"] = !copied,
      ["opened"] = opened,
    };
  }

  // taskPack { folder, zipPath? } -> zip junto a la carpeta (carpeta incluida en el zip) + SHA-256.
  public static Task<object?> TaskPackAsync(JsonObject? parameters)
  {
    var folder = PluginRuntime.GetRequiredString(parameters, "folder").TrimEnd('\\', '/');
    var zipPath = PluginRuntime.GetOptionalString(parameters, "zipPath");
    if (!Directory.Exists(folder))
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"No existe la carpeta: {folder}");
    var name = Path.GetFileName(folder);
    if (string.IsNullOrWhiteSpace(zipPath)) zipPath = folder + ".zip";

    var entries = new List<Dictionary<string, object?>>();
    using (var fs = new FileStream(zipPath, FileMode.Create, FileAccess.Write))
    using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
    {
      foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
      {
        if (SkipExtensions.Contains(Path.GetExtension(file).ToLowerInvariant())) continue;
        var rel = Path.GetRelativePath(folder, file).Replace('\\', '/');
        var entry = zip.CreateEntry(name + "/" + rel, CompressionLevel.Optimal);
        // FileShare.ReadWrite: el DWG puede seguir abierto en Civil 3D.
        using var src = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var dst = entry.Open();
        src.CopyTo(dst);
        entries.Add(new Dictionary<string, object?> { ["path"] = name + "/" + rel, ["bytes"] = new FileInfo(file).Length });
      }
    }

    string sha;
    using (var sha256 = SHA256.Create())
    using (var zs = File.OpenRead(zipPath))
      sha = Convert.ToHexString(sha256.ComputeHash(zs)).ToLowerInvariant();

    return Task.FromResult<object?>(new Dictionary<string, object?>
    {
      ["zip"] = zipPath,
      ["bytes"] = new FileInfo(zipPath).Length,
      ["sha256"] = sha,
      ["entries"] = entries,
      ["note"] = "Para adjuntarlo en Gmail: copiar el zip a la sesion y usar sha256:<hash>:<ruta con />.",
    });
  }
}
