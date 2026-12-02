using System.Reflection;

namespace Civil3DMcpPlugin;

/// <summary>
/// Acceso a la API COM de Civil 3D (AeccXUiLand) para lo que la API .NET no expone:
/// segmentos de parcela desde objetos (ParcelSegments.AddFromEntity), modo de
/// visualizacion y contadores de parcela del emplazamiento.
/// Verificado en Civil 3D 2025 (AeccApplication.13.7). Ing. Leonard Natividad.
/// </summary>
public static class CivilCom
{
  private static readonly string[] Versions = { "13.7", "13.8", "13.6", "13.5" };

  /// <summary>AeccDocument del dibujo activo.</summary>
  public static dynamic ActiveDocument()
  {
    dynamic acad = Autodesk.AutoCAD.ApplicationServices.Application.AcadApplication;
    var errors = new List<string>();
    foreach (var version in Versions)
    {
      try
      {
        dynamic app = acad.GetInterfaceObject("AeccXUiLand.AeccApplication." + version);
        return app.ActiveDocument;
      }
      catch (Exception ex)
      {
        errors.Add($"{version}: {ex.Message}");
      }
    }
    throw new JsonRpcDispatchException("CIVIL3D.API_ERROR",
      "No se pudo obtener AeccApplication por COM. " + string.Join(" | ", errors));
  }

  /// <summary>AeccSite por nombre, o null.</summary>
  public static object? Site(string siteName)
  {
    try
    {
      dynamic doc = ActiveDocument();
      return doc.Sites.Item(siteName);
    }
    catch
    {
      return null;
    }
  }

  public static object? Get(object? target, string property)
  {
    if (target == null) return null;
    try
    {
      return target.GetType().InvokeMember(property, BindingFlags.GetProperty, null, target, null);
    }
    catch
    {
      return null;
    }
  }

  public static bool Set(object? target, string property, object value)
  {
    if (target == null) return false;
    try
    {
      target.GetType().InvokeMember(property, BindingFlags.SetProperty, null, target, new[] { value });
      return true;
    }
    catch
    {
      return false;
    }
  }

  /// <summary>
  /// Convierte entidades (lineas, arcos, polilineas) en segmentos de parcela del emplazamiento.
  /// Civil 3D genera automaticamente las parcelas de las areas cerradas. Devuelve los errores por handle.
  /// </summary>
  public static List<string> AddParcelSegments(string siteName, IEnumerable<string> handles, bool eraseExisting)
  {
    dynamic doc = ActiveDocument();
    dynamic site;
    try { site = doc.Sites.Item(siteName); }
    catch { throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Site '{siteName}' was not found (COM)."); }

    var errors = new List<string>();
    foreach (var handle in handles)
    {
      try
      {
        dynamic entity = doc.HandleToObject(handle);
        site.ParcelSegments.AddFromEntity(entity, eraseExisting);
      }
      catch (Exception ex)
      {
        errors.Add($"{handle}: {ex.Message}");
      }
    }
    return errors;
  }

  // Modo de visualizacion del emplazamiento (COM AeccSite.DisplayMode).
  public static int? DisplayModeValue(string mode) => mode.Replace(" ", "").ToLowerInvariant() switch
  {
    "useelevation" or "useelevations" => 1,
    "flattentoelevation" or "flatten" => 2,
    _ => null,
  };

  public static string? DisplayModeName(object? value) => value switch
  {
    null => null,
    1 => "UseElevation",
    2 => "FlattenToElevation",
    _ => value.ToString(),
  };
}
