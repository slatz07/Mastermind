using System.Windows;
using System.Windows.Threading;
using Velopack;
using Velopack.Sources;

namespace Mastermind.App;

public partial class MainWindow
{
    private readonly UpdateManager updates = new(new GithubSource(
        "https://github.com/slatz07/Mastermind", accessToken: null, prerelease: false));
    private Task<UpdateInfo?>? updateCheck;
    private UpdateInfo? availableUpdate;

    private void StartUpdateChecks()
    {
        if (!updates.IsInstalled) return;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromHours(12) };
        timer.Tick += async (_, _) => await CheckForAppUpdates(false);
        ContentRendered += FirstRender;
        Closed += (_, _) => timer.Stop();

        async void FirstRender(object? sender, EventArgs args)
        {
            ContentRendered -= FirstRender;
            timer.Start();
            await CheckForAppUpdates(false);
        }
    }

    private async Task CheckForAppUpdates(bool manual)
    {
        if (!manual && !vm.State.Settings.CheckForAppUpdates) return;
        Task<UpdateInfo?>? check = null;
        UpdateInfo? found;
        try
        {
            check = updateCheck ??= updates.CheckForUpdatesAsync();
            found = await check;
        }
        catch (Exception ex)
        {
            (Application.Current as App)?.Log(ex);
            if (manual && IsVisible) Notice("Couldn't check for updates. Check your connection and try again.");
            return;
        }
        finally
        {
            if (ReferenceEquals(updateCheck, check)) updateCheck = null;
        }
        if (!IsVisible || closing) return;
        availableUpdate = found;
        UpdateButton.Visibility = found == null ? Visibility.Collapsed : Visibility.Visible;
        if (found != null)
        {
            UpdateButton.Content = $"Update to {found.TargetFullRelease.Version}";
            if (manual && !busy) await InstallAvailableUpdate();
        }
        else if (manual) Notice($"Mastermind {updates.CurrentVersion} is up to date.");
    }

    private async Task InstallAvailableUpdate()
    {
        var update = availableUpdate;
        if (update == null || busy || closing) return;
        var version = update.TargetFullRelease.Version;
        if (!Confirm($"Download Mastermind {version}, save this workspace and restart?")) return;

        await ProgressTask($"Updating Mastermind to {version}", async (progress, cancel) =>
        {
            await updates.DownloadUpdatesAsync(update, percent => progress.Report($"Downloading {version} ({percent}%)"), cancel);
            cancel.ThrowIfCancellationRequested();
            progress.Report("Saving your workspace");
            await vm.FlushAsync();
            cancel.ThrowIfCancellationRequested();
            using var current = System.Diagnostics.Process.GetCurrentProcess();
            foreach (var other in System.Diagnostics.Process.GetProcessesByName(current.ProcessName))
            {
                using (other)
                {
                    if (other.Id == current.Id || other.HasExited) continue;
                    try
                    {
                        if (string.Equals(other.MainModule?.FileName, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase))
                            throw new IOException("Close the other Mastermind window and try the update again.");
                    }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
                }
            }
            updates.WaitExitThenApplyUpdates(update.TargetFullRelease, restart: true,
                restartArgs: Environment.GetCommandLineArgs().Skip(1).ToArray());
            closing = true;
            return true;
        });
        Close();
    }
}
