using GalaSoft.MvvmLight;
using GalaSoft.MvvmLight.CommandWpf;
using GeniView.Engineer.Model;
using GeniView.Engineer.Service;
using NLog;
using System;
using System.Threading.Tasks;

namespace GeniView.Engineer.ViewModel
{
    public class ApplicationSettingsViewModel : ViewModelBase, IDisposable
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private Model.IAgentCommunicationServiceManager _serviceManager;
        private IDialogService _dialogService;

        private ApplicationSettings _originalSettings;

        public ApplicationSettingsViewModel(Model.IAgentCommunicationServiceManager serviceManager, IDialogService dialogService)
        {
            if (IsInDesignMode)
            {
                // Code runs in Blend --> create design time data.
#if DEBUG
                Settings = new ApplicationSettings();
                Settings.AgentSettings = new Data.Agent.AgentSettings();
#endif
            }
            else
            {
                // Code runs "for real"

                _serviceManager = serviceManager;
                _serviceManager.AgentCommunicationStatusChanged += _serviceManager_AgentCommunicationStatusChanged;
                _dialogService = dialogService;

                Initialize();
            }
        }

        private void Initialize()
        {
            IsServiceOffline = !_serviceManager.IsAgentCommunicationOpen;

            if (!IsServiceOffline)
            {
                GetApplicationSettingsAsync();
            }
        }

        public void Dispose()
        {
            System.Diagnostics.Debug.WriteLine("ApplicationSettingsViewModel disposing...");

            if (_serviceManager != null)
            {
                _serviceManager.AgentCommunicationStatusChanged -= _serviceManager_AgentCommunicationStatusChanged;
                _serviceManager = null;
            }
        }

        private void _serviceManager_AgentCommunicationStatusChanged(object sender, EventArgs e)
        {
            App.Current.Dispatcher.Invoke(() => Initialize());
        }

        private async Task GetApplicationSettingsAsync()
        {
            IsBusy = true;

            try
            {
                ApplicationSettings settings = ApplicationSettingsManager.GetSettings();
                settings.AgentSettings = await _serviceManager.SafeExecute(x => x.GetAgentSettingsAsync());

                Settings = settings;

                IsBusy = false;
            }
            catch (Exception ex)
            {
                IsBusy = false;

                Settings = null;

                string message = "Obtaining Application Settings failed.";

                _logger.Error(ex, message);
                _dialogService.ShowMessageBox(NotificationTypes.Critical, message, null, NotificationButtons.OK);
            }
        }

        #region Commands

        private RelayCommand _saveApplicationSettingsCommand;

        /// <summary>
        /// Gets the SaveApplicationSettingsCommand.
        /// </summary>
        public RelayCommand SaveApplicationSettingsCommand
        {
            get
            {
                return _saveApplicationSettingsCommand
                    ?? (_saveApplicationSettingsCommand = new RelayCommand(
                    async () =>
                    {
                        try
                        {
                            if (Settings != _originalSettings)
                            {
                                await _serviceManager.SafeExecute(x => x.SaveAgentSettingsAsync(Settings.AgentSettings));

                                ApplicationSettingsManager.SaveSettings(Settings);

                                await GetApplicationSettingsAsync();

                                IsInEditMode = false;

                                string message = "Saving Application Settings succeeded.";

                                _logger.Info(message);
                                _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                            }

                            IsInEditMode = false;
                        }
                        catch (Exception ex)
                        {
                            string message = "Saving Application Settings failed.";

                            _logger.Error(ex, message);

                            _dialogService.ShowMessageBox(NotificationTypes.Critical, message, ex.Message, NotificationButtons.OK);
                        }
                    },
                    () => IsInEditMode && Settings != null));
            }
        }

        private RelayCommand _resetApplicatinSettingsCommand;

        /// <summary>
        /// Gets the ResetApplicationSettingsCommand.
        /// </summary>
        public RelayCommand ResetApplicationSettingsCommand
        {
            get
            {
                return _resetApplicatinSettingsCommand
                    ?? (_resetApplicatinSettingsCommand = new RelayCommand(
                    async () =>
                    {
                        try
                        {
                            if (_dialogService.ShowMessageBox(NotificationTypes.Warning, "Are you sure you wish to reset settings to their defaults?",
                                "You will lose all your custom settings including Community ID and Agent parameters.", NotificationButtons.YesNo) == true)
                            {
                                await _serviceManager.SafeExecute(x => x.ResetAgentSettingsAsync());

                                ApplicationSettingsManager.ResetSettings();

                                await GetApplicationSettingsAsync();

                                IsInEditMode = false;

                                string message = "Resetting Application Settings succeeded.";

                                _logger.Info(message);
                                _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                            }
                        }
                        catch (Exception ex)
                        {
                            string message = "Resetting Application Settings failed.";

                            _logger.Error(ex, message);
                            _dialogService.ShowMessageBox(NotificationTypes.Critical, message, ex.Message, NotificationButtons.OK);
                        }
                    },
                    () => IsInEditMode));
            }
        }

        private RelayCommand _cancelEditCommand;

        /// <summary>
        /// Gets the CancelEditCommand.
        /// </summary>
        public RelayCommand CancelEditCommand
        {
            get
            {
                return _cancelEditCommand
                    ?? (_cancelEditCommand = new RelayCommand(
                    () =>
                    {
                        // Recover the original data.
                        if (_originalSettings != null)
                            Settings = _originalSettings.DeepCopy();

                        // End edit mode.
                        IsInEditMode = false;
                    },
                    () => IsInEditMode));
            }
        }

        #endregion

        #region Properties

        /// <summary>
        /// The <see cref="IsServiceOffline" /> property's name.
        /// </summary>
        public const string IsServiceOfflinePropertyName = "IsServiceOffline";

        private bool _isServiceOffline = true;

        /// <summary>
        /// Sets and gets the IsServiceOffline property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public bool IsServiceOffline
        {
            get
            {
                return _isServiceOffline;
            }

            set
            {
                if (_isServiceOffline == value)
                {
                    return;
                }

                _isServiceOffline = value;
                RaisePropertyChanged(IsServiceOfflinePropertyName);
            }
        }

        /// <summary>
        /// The <see cref="IsInEditMode" /> property's name.
        /// </summary>
        public const string IsInEditModePropertyName = "IsInEditMode";

        private bool _isInEditMode = false;

        /// <summary>
        /// Sets and gets the IsInEditMode property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public bool IsInEditMode
        {
            get
            {
                return _isInEditMode;
            }

            set
            {
                if (_isInEditMode == value)
                {
                    return;
                }

                _isInEditMode = value;

                if (_isInEditMode)
                {
                    // Temporarily keep the original data for cancellation support.
                    if (Settings != null)
                        _originalSettings = Settings.DeepCopy();
                }
                else
                {
                    _originalSettings = null;
                }

                RaisePropertyChanged(IsInEditModePropertyName);
            }
        }

        /// <summary>
        /// The <see cref="IsBusy" /> property's name.
        /// </summary>
        public const string IsBusyPropertyName = "IsBusy";

        private bool _isBusy = false;

        /// <summary>
        /// Sets and gets the IsBusy property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public bool IsBusy
        {
            get
            {
                return _isBusy;
            }

            private set
            {
                if (_isBusy == value)
                {
                    return;
                }

                _isBusy = value;
                RaisePropertyChanged(IsBusyPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="Settings" /> property's name.
        /// </summary>
        public const string SettingsPropertyName = "Settings";

        private ApplicationSettings _settings = null;

        /// <summary>
        /// Sets and gets the ApplicationSettings property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public ApplicationSettings Settings
        {
            get
            {
                return _settings;
            }

            set
            {
                if (_settings == value)
                {
                    return;
                }

                _settings = value;
                RaisePropertyChanged(SettingsPropertyName);
            }
        }

        #endregion
    }
}
