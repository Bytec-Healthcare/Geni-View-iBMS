using GeniView.Engineer.GeniViewApplicationUpdateService;
using GeniView.Engineer.Model;
using NLog;
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace GeniView.Engineer.Service
{
    public class ApplicationUpdaterService
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();
        private IDialogService _dialogService;

        private CancellationTokenSource _cancelToken;

        public event EventHandler ApplicationUpdateAvailable;

        private readonly string DOWNLOAD_DIRECTORY = Path.Combine(App.APP_DATA_FOLDER, "Updates");

#if ENGINEER
        private readonly Guid APP_ID = new Guid("{FF2AA9BE-FDC1-4770-9757-2496EE096A2D}"); // Managed in Cloud.
#endif

#if USER
        private readonly Guid APP_ID = new Guid("{DDE5D450-C955-4D0F-B52E-56727B2C7A64}"); // Managed in Cloud.
#endif

        public ApplicationUpdaterService(IDialogService dialogService)
        {
            _dialogService = dialogService;
        }

        public async Task CheckAndInstallUpdateInteractivelyAsync()
        {
            await Task.Run(() =>
            {
                try
                {
                    var appUpdate = CheckForUpdate();

                    if (appUpdate == null)
                    {
                        Application.Current.Dispatcher.Invoke(() =>
                        {
                            _dialogService.ShowMessageBox(NotificationTypes.Information, "Your application is up-to-date.", null, NotificationButtons.OK);
                        });
                    }
                    else
                    {
                        bool install = false;

                        Application.Current.Dispatcher.Invoke(() =>
                        {
                            install = _dialogService.ShowMessageBox(NotificationTypes.Information,
                                $"Update version {appUpdate.LatestVersion} is available. Would you like to download and install?",
                                appUpdate.ReleaseNotes, NotificationButtons.YesNo);
                        });

                        if (install)
                            InstallUpdate(ExtractUpdate(DownloadUpdate(appUpdate)));
                    }
                }
                catch (Exception)
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        _dialogService.ShowMessageBox(NotificationTypes.Critical, "There was a problem with application update.", "See application logs for details.", NotificationButtons.OK);
                    });
                }
            });
        }

        public void StartMonitoringUpdate()
        {
            if (IsMonitoringUpdate)
                StopMonitoringUpdate();

            _cancelToken = new CancellationTokenSource();

            Task.Run(async () =>
            {
                // Check if already canceled.
                _cancelToken.Token.ThrowIfCancellationRequested();

                while (true)
                {
                    try
                    {
                        var appUpdate = CheckForUpdate();

                        if (appUpdate != null)
                            ApplicationUpdateAvailable?.Invoke(this, EventArgs.Empty);
                    }
                    catch (Exception)
                    { }

                    await Task.Delay(TimeSpan.FromDays(1), _cancelToken.Token);

                    // Check for cancellation.
                    if (_cancelToken.Token.IsCancellationRequested)
                        _cancelToken.Token.ThrowIfCancellationRequested();

                }
            },
            _cancelToken.Token);

            IsMonitoringUpdate = true;
        }

        public void StopMonitoringUpdate()
        {
            if (IsMonitoringUpdate)
            {
                _cancelToken.Cancel();

                IsMonitoringUpdate = false;
            }
        }

        public bool IsMonitoringUpdate { get; private set; }

        private ApplicationUpdate CheckForUpdate()
        {
            try
            {
                using (ApplicationUpdateServiceClient client = new ApplicationUpdateServiceClient())
                {
                    var currentVersion = Assembly.GetEntryAssembly().GetName().Version;

                    _logger.Info($"Checking for application update. Current version is {currentVersion}.");

                    var appUpdate = client.CheckForUpdate(APP_ID, currentVersion);

                    if (appUpdate != null)
                        _logger.Info($"Checking for application update. New update available with version {appUpdate.LatestVersion}.");
                    else
                    {
                        _logger.Info("Checking for application update. No update available.");

                        // Cleanup update folder.
                        CleanupDownloadDirectory();
                    }

                    return appUpdate;
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Checking for application update failed.");

                throw;
            }
        }

        private void CleanupDownloadDirectory()
        {
            try
            {
                _logger.Info("Cleaning up application update folder.");

                foreach (var item in Directory.GetFiles(DOWNLOAD_DIRECTORY))
                {
                    File.Delete(item);
                }
            }
            catch (DirectoryNotFoundException)
            {
                // No need to do anything here, just that there is no download directory yet.
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Cleaning up application update folder failed.");
            }
        }

        private string DownloadUpdate(ApplicationUpdate updateInfo)
        {
            try
            {
                string downloadedFile = Path.Combine(DOWNLOAD_DIRECTORY, $"setup {updateInfo.LatestVersion}.zip");

                _logger.Info($"Downloading application update to {downloadedFile}.");

                // Create directory if not exist.
                Directory.CreateDirectory(Path.GetDirectoryName(downloadedFile));

                WebClient client = new WebClient();
                client.DownloadFile(updateInfo.DownloadAddress, downloadedFile);

                _logger.Info($"Downloading application update to {downloadedFile} complete.");

                return downloadedFile;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Downloading application update failed.");

                throw;
            }
        }

        private string ExtractUpdate(string filePath)
        {
            try
            {
                _logger.Info($"Extracting application update.");

                using (ZipArchive archive = ZipFile.OpenRead(filePath))
                {
                    if (archive.Entries.Count != 1)
                        throw new InvalidOperationException("Downloaded application update is invalid. Expected a single installation file.");

                    if (archive.Entries[0].FullName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) == false)
                        throw new InvalidOperationException("Downloaded application update is invalid. Expected an executable file.");

                    string extractedFile = Path.Combine(DOWNLOAD_DIRECTORY, archive.Entries[0].FullName);
                    archive.Entries[0].ExtractToFile(extractedFile, true);

                    _logger.Info($"Extracting application update to {extractedFile} complete.");

                    return extractedFile;
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Extracting application update failed.");

                throw;
            }
        }

        private void InstallUpdate(string filePath)
        {
            try
            {
                _logger.Info($"Installing application update from {filePath}.");

                // Start setup process.
                Process.Start(filePath);

                // Close the app.
                Application.Current.Dispatcher.Invoke(() =>
                {
                    Application.Current.Shutdown();
                });
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Installing application update failed.");

                throw;
            }
        }
    }
}
