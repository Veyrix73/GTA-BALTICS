# GTA BALTICS

A Windows desktop launcher for the GTA BALTICS game project.

## Launcher

The WPF launcher is in `Launcher/GtaBalticsLauncher/`. It can check a hosted game manifest, download a ZIP release, optionally verify its SHA-256 hash, install/update the files, and launch the game executable.

## Build

- Windows 10/11
- .NET 10 SDK

Open `Launcher/GtaBalticsLauncher/GtaBalticsLauncher.csproj` in Visual Studio or run `dotnet build` from that folder.

## Configure game downloads

1. Host the files from `Website/game/` on a website with HTTPS.
2. Put the game build ZIP at the direct download URL in `manifest.json`.
3. Set `ManifestUrl` in `Launcher/GtaBalticsLauncher/MainWindow.xaml.cs` to the public HTTPS URL of the hosted manifest.
4. Set the `executable` field in the manifest to the exact game executable filename inside the ZIP.

The repository contains launcher source code, not a compiled installer or the game itself. The launcher cannot download a game build until the website URLs point to real files.

## License

No license has been assigned yet.
