# The `.legm` Package Format

A `.legm` is a ZIP archive with `manifest.json` at its root, optional assets, and an optional compiled .NET 6 mod assembly.

```json
{
  "id": "volt0d.example",
  "name": "Example Mod",
  "version": "1.0.0",
  "entryAssembly": "lib/Example.dll"
}
```

IDs must be unique. They use lowercase ASCII letters, digits, dots, hyphens and underscores, starting with a letter or digit. Paths inside the ZIP use `/`.

## Entry Point

Reference `VoLegacy.dll` from a .NET 6 class library and include exactly one public class implementing `ILegacyMod`:

```csharp
public sealed class ExampleMod : VoLegacy.ILegacyMod
{
    public void Load(string packageDirectory)
    {
        // Resolve bundled assets relative to packageDirectory.
    }
}
```

`Load` runs during BepInEx startup, before the main menu. Use Unity's scene lifecycle for scene objects. `VoLegacy.ModRuntime` exposes `Updating`, `LateUpdating`, and `DrawingGui` callbacks if your mod needs frame or GUI updates.

Place any private managed dependencies next to the entry assembly. Omitting `entryAssembly` makes a data-only package: VoLegacy extracts it for the session without automatically replacing game assets. One failed package is logged without stopping the remaining mods. Enable packages only from publishers you trust.
