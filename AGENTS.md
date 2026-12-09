# InnoPlugin.Canvas agent instructions

Architecture, responsibility, dependency direction and ownership take priority. Use InnoEngine Core IO, Events, Identity and Serialization. Keep source comments, public XML and development documentation in English. Preserve serialized keys and stable type identities. Generated bindings, caches and third-party source belong to their producers.

## Start a task

1. Confirm the workspace, owning feature, behavior and finite acceptance. Read the applicable [engine coding rules](.agents/rulebook/coding.md) and [C# style rules](.agents/rulebook/csharp-style/README.md).
2. Identify the presentation, Editor authoring and runtime owners. Keep runtime scripts independent of Editor presentation. Use neutral editor contracts and the current authoring script projection. Validate API use against the explicitly selected engine checkout.
3. Keep public APIs small and documented. Keep feature behavior with its owner. Reuse scene, asset, rendering and history contracts before adding a new protocol.

## Verify and deliver

Use the selected engine's `style check <plugin-root> --paths-from <handwritten-source-list>` and script compilation with the Build CLI's `scripts` command. Select the smallest relevant tests and product cases from the [plugin validation instructions](README.md). Test plugin installation with the package emitted by the official `plugin` command. Record the engine commit, plugin revision, target, results and untested cases. A missing environment or unexecuted check stays open.

Keep formatting-only changes separate from behavior and naming. Before delivery, review resources, state rollback and extension retirement. Check that the branch covers the requested behavior, code, documentation and tests. Follow InnoEngine's human commit identity and delivery conventions.
