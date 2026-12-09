# Canvas architecture

- `Assets/Runtime/Components` owns document creation, scene lifecycle and DOM operations.
- `Assets/Runtime/Rendering` publishes world content, routes input and prepares draw commands through the Inno.Rendering contracts.
- `Assets/Editor` owns authoring-only gizmos and shader previews.
- `Assets/~Samples` contains a document, fonts and a scene behavior that handles a button event.

A render model supplies the view projection, viewport and input. Canvas publishes an `IViewContentSource` item. Rendering2D can sort it with sprites using regular scene order and SortingGroup2D before drawing its meshes and glyphs in the scene color stage. Other render models can consume the same item through the engine's world-content contracts. The host owns the output target.

## Input and events

The draw and hit-test paths use the same world plane. Hit testing transforms the world intersection into local RML coordinates. The render output routes input by view and drawing order and tracks pointer capture and keyboard focus. Canvas advances each routed document once after view input has been gathered. It queues events from the loaded document and dispatches them through the Core EventHub on the next scene update.

The renderer retains weak Core Identity references to Canvas components across frames. It resolves each component in its original identity domain and checks its enabled state and the current document, context and service before consuming results. A pointer target becomes invalid on disable, destruction or document replacement. If a callback replaces the document during event dispatch, the remaining callbacks for the old document are skipped.

## Resource ownership

The Canvas component owns its UI context and CPU-side mesh and texture state. Disabling the component, destroying it or switching documents retires its old context. Each drawable owns its generation's GPU resources. Recreating the drawable preserves live CPU state so it can consume incremental updates. Native font registration is scoped to the backend lifetime.

The renderer submits the RML mesh and glyph atlas directly. The Editor shader preview uses its own offscreen request and the bundled Canvas material contract. The runtime uses the same rendering and UI contracts in Editor and Player.
