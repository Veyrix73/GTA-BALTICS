using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Windows;

namespace GtaBalticsLauncher;

public partial class MainWindow : Window
{
    // Replace this with the public HTTPS address of Website/game/manifest.json.
    private const string ManifestUrl = "https://YOUR-WEBSITE.example/game/manifest.json";

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromMinutes(30)
    };

    private readonly string _installDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GTA-Baltics");

    private readonly string _settingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GTA-Baltics-Launcher",
        "settings.json");

    private GameManifest? _manifest;
    private bool _busy;

    public MainWindow()
    {
        InitializeComponent();
        Directory.CreateDirectory(_installDir);
        Loaded += async (_, _) => await RefreshStatusAsync();
    }

    private string VersionFile => Path.Combine(_installDir, "launcher-installed-version.txt");

    private string InstalledVersion =>
        File.Exists(VersionFile) ? File.ReadAllText(VersionFile).Trim() : "";

    private async Task RefreshStatusAsync()
    {
        StatusText.Text = string.IsNullOrWhiteSpace(InstalledVersion) ? "Not installed" : "Installed";
        VersionText.Text = "Installed version: " + (InstalledVersion == "" ? "—" : InstalledVersion);
        MainActionButton.Content = "CHECKING…";
        MainActionButton.IsEnabled = false;

        try
        {
            _manifest = await GetManifestAsync();
            LatestText.Text = "Latest version: " + _manifest.Version;
            MainActionButton.Content = InstalledVersion == _manifest.Version
                ? "PLAY"
                : (InstalledVersion == "" ? "INSTALL GAME" : "UPDATE GAME");

            StatusText.Text = InstalledVersion == _manifest.Version
                ? "Ready to play"
                : (InstalledVersion == "" ? "Ready to install" : "Update available");

            MainActionButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            LatestText.Text = "Latest version: unavailable";
            MainActionButton.Content = InstalledVersion == "" ? "RETRY CONNECTION" : "PLAY OFFLINE";
            MainActionButton.IsEnabled = true;
            ProgressLabel.Text = "Could not check the website: " + ex.Message;
            StatusText.Text = InstalledVersion == "" ? "Not installed" : "Offline mode";
        }
    }

    private async Task<GameManifest> GetManifestAsync()
    {
        if (ManifestUrl.Contains("YOUR-WEBSITE", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Set ManifestUrl in MainWindow.xaml.cs first.");
        }

        using var response = await Http.GetAsync(ManifestUrl);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<GameManifest>()
            ?? throw new InvalidDataException("The website returned an empty manifest.");
    }

    private async void MainActionButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
            return;

        if (_manifest is null)
        {
            await RefreshStatusAsync();

            if (_manifest is null)
            {
                if (File.Exists(Path.Combine(_installDir, "GTA-Baltics.exe")))
                    LaunchGame();

                return;
            }
        }

        if (InstalledVersion == _manifest.Version)
        {
            LaunchGame();
            return;
        }

        await InstallOrUpdateAsync(_manifest);
    }

    private async Task InstallOrUpdateAsync(GameManifest manifest)
    {
        _busy = true;
        MainActionButton.IsEnabled = false;

        string tempZip = Path.Combine(Path.GetTempPath(), "gtabaltics-game.zip");
        string staging = Path.Combine(_installDir, "_staging");

        try
        {
            ProgressLabel.Text = "Downloading game files…";
            ProgressDetail.Text = "Connecting to your website";
            DownloadProgress.Value = 0;

            using var response = await Http.GetAsync(
                manifest.DownloadUrl,
                HttpCompletionOption.ResponseHeadersRead);

            response.EnsureSuccessStatusCode();

            long total = response.Content.Headers.ContentLength ?? -1;

            await using (var input = await response.Content.ReadAsStreamAsync())
            await using (var output = new FileStream(
                tempZip,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None))
            {
                byte[] buffer = new byte[1024 * 128];
                long received = 0;
                var watch = Stopwatch.StartNew();

                int read;
                while ((read = await input.ReadAsync(buffer)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read));
                    received += read;

                    if (total > 0)
                    {
                        DownloadProgress.Value = received * 100d / total;
                        double mbps = received / 1024d / 1024d /
                                      Math.Max(watch.Elapsed.TotalSeconds, 0.1);

                        ProgressDetail.Text =
                            $"{received / 1024d / 1024d:0.0} / {total / 1024d / 1024d:0.0} MB  •  {mbps:0.0} MB/s";
                    }
                    else
                    {
                        ProgressDetail.Text = $"{received / 1024d / 1024d:0.0} MB downloaded";
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(manifest.Sha256))
            {
                await using var zipStream = File.OpenRead(tempZip);
                string hash = Convert.ToHexString(await SHA256.HashDataAsync(zipStream));

                if (!hash.Equals(manifest.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("Download verification failed (SHA-256 mismatch).");
                }
            }

            ProgressLabel.Text = "Installing game files…";

            if (Directory.Exists(staging))
                Directory.Delete(staging, true);

            Directory.CreateDirectory(staging);
            ZipFile.ExtractToDirectory(tempZip, staging, true);

            // Keep the new archive staged until the download and extraction have succeeded.
            foreach (string file in Directory.GetFiles(_installDir))
            {
                if (!Path.GetFileName(file).Equals(
                    Path.GetFileName(VersionFile),
                    StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(file);
                }
            }

            foreach (string dir in Directory.GetDirectories(_installDir))
            {
                if (!Path.GetFileName(dir).Equals("_staging", StringComparison.OrdinalIgnoreCase))
                    Directory.Delete(dir, true);
            }

            foreach (string file in Directory.GetFiles(staging, "*", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(staging, file);
                string destination = Path.Combine(_installDir, relative);

                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(file, destination, true);
            }

            Directory.Delete(staging, true);
            File.WriteAllText(VersionFile, manifest.Version);

            ProgressLabel.Text = "Installation complete.";
            DownloadProgress.Value = 100;
            ProgressDetail.Text = "You are ready to play.";

            await RefreshStatusAsync();
        }
        catch (Exception ex)
        {
            ProgressLabel.Text = "Install failed: " + ex.Message;
            StatusText.Text = "Installation error";
            MainActionButton.Content = "RETRY INSTALL";
            MainActionButton.IsEnabled = true;
        }
        finally
        {
            if (File.Exists(tempZip))
                File.Delete(tempZip);

            _busy = false;
        }
    }

    private void LaunchGame()
    {
        string exe = Path.Combine(_installDir, _manifest?.Executable ?? "GTA-Baltics.exe");

        if (!File.Exists(exe))
        {
            MessageBox.Show(
                $"Game executable not found:\n{exe}\n\nCheck the manifest and game ZIP structure.",
                "GTA Baltics",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        Process.Start(new ProcessStartInfo(exe)
        {
            WorkingDirectory = Path.GetDirectoryName(exe)!,
            UseShellExecute = true
        });
    }

    private async void RepairButton_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(
            "Repairing downloads and reinstalls the latest version. Continue?",
            "Verify / Repair",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        _manifest ??= await TryGetManifestQuietlyAsync();

        if (_manifest is not null)
        {
            await InstallOrUpdateAsync(_manifest);
        }
        else
        {
            MessageBox.Show("The launcher cannot reach the game website.", "GTA Baltics");
        }
    }

    private async Task<GameManifest?> TryGetManifestQuietlyAsync()
    {
        try
        {
            return await GetManifestAsync();
        }
        catch
        {
            return null;
        }
    }

    private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(_installDir);

        Process.Start(new ProcessStartInfo("explorer.exe", _installDir)
        {
            UseShellExecute = true
        });
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);

        File.WriteAllText(
            _settingsPath,
            $"Install folder: {_installDir}\nManifest URL: {ManifestUrl}");

        MessageBox.Show(
            $"Game install folder:\n{_installDir}\n\nManifest URL is configured in MainWindow.xaml.cs.",
            "Launcher settings");
    }

    public sealed class GameManifest
    {
        public string Version { get; set; } = "0.1.0";
        public string DownloadUrl { get; set; } = "";
        public string Executable { get; set; } = "GTA-Baltics.exe";
        public string Sha256 { get; set; } = "";
    }
}
