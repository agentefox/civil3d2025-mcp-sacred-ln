using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.Civil.ApplicationServices;
using App = Autodesk.AutoCAD.ApplicationServices.Application;

namespace Civil3DMcpPlugin;

public static class CivilExecution
{
  private static readonly SemaphoreSlim HostExecutionGate = new(1, 1);

  public static async Task<T> ExecuteAsync<T>(Func<Document, CivilDocument, Database, Transaction, T> action, bool write)
  {
    return await ExecuteSerializedAsync(async () =>
    {
      T? result = default;
      Exception? capturedException = null;

      if (App.DocumentManager.MdiActiveDocument == null)
      {
        throw new JsonRpcDispatchException("CIVIL3D.NO_DRAWING", "No hay ningun dibujo abierto en Civil 3D (abrir uno con task_prepare u open).");
      }

      await App.DocumentManager.ExecuteInCommandContextAsync(async _ =>
      {
        try
        {
          var doc = App.DocumentManager.MdiActiveDocument ?? throw new JsonRpcDispatchException("CIVIL3D.NO_DRAWING", "No active drawing is open in Civil 3D.");
          var expectedDrawingIdentity = PluginRuntime.GetExpectedDrawingIdentity();
          var activeDrawingIdentity = PluginRuntime.GetDrawingIdentity(doc);
          if (!string.IsNullOrWhiteSpace(expectedDrawingIdentity) &&
              !string.Equals(expectedDrawingIdentity, activeDrawingIdentity, StringComparison.OrdinalIgnoreCase))
          {
            throw new JsonRpcDispatchException(
              "CIVIL3D.CONFLICT",
              $"The active drawing changed from '{expectedDrawingIdentity}' to '{activeDrawingIdentity}' while the operation was queued. No drawing changes were made.");
          }
          var civilDoc = CivilApplication.ActiveDocument ?? throw new JsonRpcDispatchException("CIVIL3D.NO_DRAWING", "No active Civil 3D document is available.");
          var database = doc.Database;

          using var documentLock = doc.LockDocument();
          using var transaction = database.TransactionManager.StartTransaction();

          result = action(doc, civilDoc, database, transaction);

          if (write)
          {
            transaction.Commit();
          }
        }
        catch (Exception ex)
        {
          capturedException = ex;
        }

        await Task.CompletedTask;
      }, null);

      if (capturedException != null)
      {
        throw capturedException;
      }

      return result!;
    });
  }

  public static async Task<T> ExecuteInCommandContextAsync<T>(Func<Task<T>> action)
  {
    return await ExecuteSerializedAsync(async () =>
    {
      T? result = default;
      Exception? capturedException = null;

      if (App.DocumentManager.MdiActiveDocument == null)
      {
        // Sin dibujos abiertos ExecuteInCommandContextAsync nunca se ejecuta: usar el contexto de aplicacion.
        return await RunOnIdleAsync(() => action().GetAwaiter().GetResult());
      }

      await App.DocumentManager.ExecuteInCommandContextAsync(async _ =>
      {
        try
        {
          result = await action();
        }
        catch (Exception ex)
        {
          capturedException = ex;
        }
      }, null);

      if (capturedException != null)
      {
        throw capturedException;
      }

      return result!;
    });
  }

  public static Task<T> ReadAsync<T>(Func<Document, CivilDocument, Database, Transaction, T> action)
  {
    return ExecuteAsync(action, false);
  }

  public static Task<T> WriteAsync<T>(Func<Document, CivilDocument, Database, Transaction, T> action)
  {
    return ExecuteAsync(action, true);
  }

  // v1.6.0 (Ing. Leonard Natividad): vigilancia de tiempo. Una operacion que no responde
  // (p. ej. ExecuteInCommandContextAsync sin ningun dibujo abierto) ya no bloquea la cola para
  // siempre: a los OperationTimeout segundos se libera la compuerta y se devuelve CIVIL3D.TIMEOUT.
  public static TimeSpan OperationTimeout { get; } = ReadTimeout();
  private static int _abandoned;
  public static int AbandonedOperations => _abandoned;

  private static TimeSpan ReadTimeout()
  {
    var raw = Environment.GetEnvironmentVariable("C3D_SACRED_TIMEOUT_S");
    return int.TryParse(raw, out var s) && s >= 10 ? TimeSpan.FromSeconds(s) : TimeSpan.FromSeconds(105);
  }

  /// <summary>
  /// Ejecuta en el hilo principal desde el contexto de aplicacion (evento Idle).
  /// Sirve aunque no haya ningun dibujo abierto (abrir/cerrar documentos).
  /// </summary>
  public static Task<T> RunOnIdleAsync<T>(Func<T> action)
  {
    var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
    EventHandler? handler = null;
    handler = (_, _) =>
    {
      App.Idle -= handler;
      try { tcs.TrySetResult(action()); }
      catch (Exception ex) { tcs.TrySetException(ex); }
    };
    App.Idle += handler;
    return tcs.Task;
  }

  private static async Task<T> ExecuteSerializedAsync<T>(Func<Task<T>> action)
  {
    var cancellationToken = PluginRuntime.GetCurrentRequestCancellationToken();
    PluginRuntime.QueueHostOperation();
    var started = false;

    try
    {
      await HostExecutionGate.WaitAsync(cancellationToken);
      started = true;
      PluginRuntime.StartHostOperation();
      cancellationToken.ThrowIfCancellationRequested();
      var work = action();
      var finished = await Task.WhenAny(work, Task.Delay(OperationTimeout, cancellationToken));
      if (finished != work)
      {
        Interlocked.Increment(ref _abandoned);
        _ = work.ContinueWith(t => PluginLog.Warn("CivilExecution", $"Operacion abandonada termino: {t.Status}"), TaskScheduler.Default);
        cancellationToken.ThrowIfCancellationRequested();
        throw new JsonRpcDispatchException("CIVIL3D.TIMEOUT",
          $"'{PluginRuntime.GetCurrentRequestOperation()}' no respondio en {OperationTimeout.TotalSeconds:0} s. " +
          "Se libero la cola; revise si Civil 3D tiene un cuadro de dialogo abierto o ningun dibujo activo.");
      }
      return await work;
    }
    finally
    {
      if (started)
      {
        PluginRuntime.CompleteHostOperation();
        HostExecutionGate.Release();
      }
      else
      {
        PluginRuntime.CancelQueuedHostOperation();
      }
    }
  }
}
