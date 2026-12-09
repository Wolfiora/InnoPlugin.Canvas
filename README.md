# InnoPlugin.Canvas

Canvas displays RML on a scene object's local XY plane. It owns document layout, input and events. Any installed render model that accepts world content can draw it.

## Author a Canvas

1. Add a **Canvas** component to a scene object.
2. Assign an imported RML document under **Document**.
3. Set the logical resolution under **Layout**. The default is 800 × 450.
4. Use the object's Transform to place the canvas. Project-wide density defaults to 100 logical pixels per world unit, so the default canvas spans 8 × 4.5 world units.

Use RML for structure and RCSS for styles. Percentages use the logical resolution, while the camera controls screen density. Declare fonts with `@font-face` so the importer can track them as asset dependencies. Inline styles, linked stylesheets and RCSS imports are supported by the RmlUi backend.

Use **Import Sample** to edit a local copy of the included counter demo. View the scene in a project with a compatible render model. For example, with Rendering2D installed, add a Camera2D and Rendering2DSceneSystem to the scene.

## Update UI from a scene script

```csharp
IDisposable subscription = canvas.Listen("launch", UIEventType.Click, _ =>
{
    canvas.SetText("status", $"Clicks: {++count}");
});
```

Keep the subscription in the owning behavior and dispose it when that behavior is destroyed. `Listen(handler)` observes all events for the current document. Call `SetText`, `SetClass`, `SetAttribute` and `SetContent` from the scene execution scope with an enabled Canvas and a usable document. Document events are queued during UI processing and delivered on the Canvas's next scene update.

## Verify and export

Use the SDK pinned in `global.json` and a sibling InnoEngine checkout.

```bash
dotnet test Tests/Inno.Plugin.Canvas.Tests/Inno.Plugin.Canvas.Tests.csproj

dotnet run --project ../InnoEngine/entry/InnoEngine.Build -- \
  scripts --project . --output Builds/Scripts --ide

dotnet run --project ../InnoEngine/entry/InnoEngine.Build -- \
  plugin --tools-target macos-arm64 --project . \
  --output Builds/canvas.iplugin --display-name InnoPlugin.Canvas
```

Use `windows-x64` for a Windows host. The native Metal shader test runs on macOS ARM64 and uses the engine's published shader toolchain. See [Architecture](docs/ARCHITECTURE.md) for render, input and context ownership.
