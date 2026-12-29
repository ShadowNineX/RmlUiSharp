# Plugin lifecycle callbacks

Implement `IRmlPlugin` to observe RmlUi lifecycle events. Register a plugin on a builder for the lifetime of the session, or register it on an existing session and retain the returned `IDisposable` registration.

```csharp
using RmlUiSharp;

using var ui = RmlUi.CreateBuilder().WithPlugin(new LifecycleLog()).Build();
using var registration = ui.RegisterPlugin(new LifecycleLog());

sealed class LifecycleLog : IRmlPlugin
{
    public RmlPluginEvents Events => RmlPluginEvents.Document | RmlPluginEvents.DataModel;

    public void OnDocumentLoad(RmlPluginDocument document) =>
        Console.WriteLine($"Loaded {document.SourceUrl} in {document.ContextName}");

    public void OnDataModelCreate(string contextName, string name) =>
        Console.WriteLine($"Created {name} in {contextName}");
}
```

`Events` defaults to `RmlPluginEvents.All`. Choose `None`, `Basic`, `Document`, `Element`, `DataModel`, or a combination of the flags. Basic covers context creation and destruction. Document covers open, load and unload. Element covers creation and destruction. DataModel covers model creation and destruction. The same plugin instance cannot be registered twice in a session.

Registration in an active session invokes `OnInitialize`, and explicit unregistration invokes `OnShutdown`. Dispose the registration to unregister it, or call `ui.UnregisterPlugin(plugin)`, which returns whether the plugin was registered. At session shutdown, RmlUi automatically invokes `OnShutdown` for plugins subscribed to `Basic`. This distinction matters for plugins registered only for other event classes. Builder plugins are registered after native initialization and receive the active-session initialization callback.

Callbacks run synchronously. Do not recursively call the UI from a callback. Exceptions return to the managed caller at the enclosing managed boundary. Document load and unload callbacks receive a `RmlPluginDocument` snapshot with `ContextName`, `SourceUrl`, and `Title`. The two-argument document callbacks also receive a `RmlPluginDocumentIdentity`. Compare it across load and unload to distinguish documents with the same metadata, or call `Matches` on an existing `RmlDocument` reference even during a callback. Retained identities remain comparable after the document closes. The default two-argument callbacks forward to the original one-argument callbacks.

Element callbacks receive a `RmlPluginElement` snapshot with `TagName` and `Id`. The two-argument overloads also report a `RmlPluginElementIdentity`. Set `TrackElementIdentity` to `true` to assign an identity at element creation. RmlUiSharp reads this setting when an Element subscriber registers. Other subscriptions report identities already present in the native handle table. Compare an available identity across create and destroy callbacks even when an element’s ID changes, or call `Matches` with a previously acquired `RmlElement`. Destruction reports an unavailable identity if the element had no tracked handle. The default overloads forward to the one-argument callbacks. Snapshots and identities can outlive the native objects. Context and data model callbacks receive their names.

RmlUi 6.3 calls `OnDocumentOpen` when a document stream is ready to parse. This covers files, memory and stream sources. A file that fails to open and a blank `CreateDocument` have no stream notification. `OnDocumentLoad` runs before the native load event and `OnDocumentUnload` runs after the native unload event. Data model destruction is reported before the native model is destroyed.
