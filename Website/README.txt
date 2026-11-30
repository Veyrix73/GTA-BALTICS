HOST THESE FILES ON YOUR WEBSITE

Put manifest.json and GTA-Baltics.zip in:
https://YOUR-WEBSITE.example/game/

The ZIP must contain the game files at its root, for example:
GTA-Baltics.exe
GTA-Baltics_Data/
UnityPlayer.dll

Update manifest.json whenever you publish a new game build:
- version: new version string, e.g. 0.1.1
- downloadUrl: direct HTTPS URL to the ZIP
- executable: exact executable filename inside the ZIP
- sha256: optional SHA-256 hash of the ZIP (recommended)

IMPORTANT:
1. Replace YOUR-WEBSITE.example in manifest.json.
2. Replace ManifestUrl in Launcher/GtaBalticsLauncher/MainWindow.xaml.cs with your real manifest URL.
3. Use HTTPS and a direct downloadable ZIP URL (not an HTML download page).
4. The launcher installs to %LOCALAPPDATA%\GTA-Baltics.
5. The first release is not bundled with a game; users install once the ZIP is hosted.
