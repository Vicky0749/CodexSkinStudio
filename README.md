# Codex Skin Studio

A Windows desktop application for creating, previewing, applying, and restoring visual skins for the Codex desktop application.

## Highlights

- Browse locally installed themes and apply them after a preview.
- Create a theme from a local image and manage its display name and layout.
- Check the Codex runtime connection before applying a skin.
- Restore the previous appearance when needed.
- Optionally use an OpenAI-compatible image generation endpoint when creating a theme.

## Requirements

- Windows 10 version 1809 or later
- .NET 8 SDK
- Codex desktop application

## Development

```powershell
dotnet restore
dotnet build -c Release
dotnet run
```

## Build a Release Package

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -o publish
```

The generated files under `publish/`, `bin/`, and `obj/` are intentionally excluded from version control.

## Data Handling

Application settings are stored locally. API keys used for image generation are not committed to this repository.

## Attribution

This repository is the maintained local source version derived from the original [silver-zzZ/CodexSkinStudio](https://github.com/silver-zzZ/CodexSkinStudio) project. It retains the upstream MIT license and attribution.

## License

MIT. See [LICENSE](LICENSE).
