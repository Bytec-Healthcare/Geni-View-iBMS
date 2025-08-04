using GalaSoft.MvvmLight;
using GalaSoft.MvvmLight.CommandWpf;
using GeniView.Engineer.Model;
using GeniView.Engineer.Service;
using GeniView.Engineer.View;
using System;
using System.Reflection;

namespace GeniView.Engineer.ViewModel
{
    public class AboutViewModel : ViewModelBase, IDisposable
    {
        private IDialogService _dialogService;
        private ApplicationUpdaterService _appUpdater;
        private IAuthenticationService _authenticationService;

        public AboutViewModel(IDialogService dialogService, ApplicationUpdaterService appUpdater, IAuthenticationService authenticationService)
        {
            _dialogService = dialogService;
            _appUpdater = appUpdater;

            _authenticationService = authenticationService;
            _authenticationService.AuthenticationStatusChanged += _authenticationService_AuthenticationStatusChanged;
            IsAdminMode = _authenticationService.IsAuthenticated;

            Version = "Version " + Assembly.GetEntryAssembly().GetName().Version;
            Copyright = ((AssemblyCopyrightAttribute)Attribute.GetCustomAttribute(Assembly.GetEntryAssembly(), typeof(AssemblyCopyrightAttribute))).Copyright;
        }

        public void Dispose()
        {
            System.Diagnostics.Debug.WriteLine("AboutViewModel disposing...");

            if (_appUpdater != null)
            {
                _appUpdater = null;
            }

            if (_authenticationService != null)
            {
                _authenticationService.AuthenticationStatusChanged -= _authenticationService_AuthenticationStatusChanged;
                _authenticationService = null;
            }
        }
        private void _authenticationService_AuthenticationStatusChanged(object sender, EventArgs e)
        {
            IsAdminMode = _authenticationService.IsAuthenticated;
        }

        #region Commands

        private RelayCommand _checkForUpdateCommand;

        /// <summary>
        /// Gets the CheckForUpdateCommand.
        /// </summary>
        public RelayCommand CheckForUpdateCommand
        {
            get
            {
                return _checkForUpdateCommand
                    ?? (_checkForUpdateCommand = new RelayCommand(
                    async () =>
                    {
                        IsBusy = true;
                        await _appUpdater.CheckAndInstallUpdateInteractivelyAsync();
                        IsBusy = false;
                    },
                    () => IsBusy == false));
            }
        }

#if USER
        private RelayCommand _enterAdminModeCommand;

        /// <summary>
        /// Gets the EnterAdminModeCommand.
        /// </summary>
        public RelayCommand EnterAdminModeCommand
        {
            get
            {
                return _enterAdminModeCommand
                    ?? (_enterAdminModeCommand = new RelayCommand(
                    () =>
                    {
                        // Show password dialog.
                        PasswordInputControl pic = new PasswordInputControl();
                        bool result = _dialogService.ShowDialog(pic);

                        if (result == true)
                        {
                            // Verify password.
                            if (_authenticationService.Login(pic.Password))
                            {
                                _dialogService.ShowMessageBox(NotificationTypes.Information, "Entered Admin Mode.", null, NotificationButtons.OK);
                            }
                            else
                            {
                                _dialogService.ShowMessageBox(NotificationTypes.Critical, "Invalid password, please verify your password and try again.", null, NotificationButtons.OK);
                            }
                        }
                    },
                    () => IsAdminMode == false));
            }
        }
#endif

        #endregion

        #region Properties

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
        /// The <see cref="IsAdminMode" /> property's name.
        /// </summary>
        public const string IsAdminModePropertyName = "IsAdminMode";

        private bool _isAdminMode = false;

        /// <summary>
        /// Sets and gets the IsAdminMode property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public bool IsAdminMode
        {
            get
            {
                return _isAdminMode;
            }

            set
            {
                if (_isAdminMode == value)
                {
                    return;
                }

                _isAdminMode = value;
                RaisePropertyChanged(IsAdminModePropertyName);
            }
        }

        /// <summary>
        /// The <see cref="Version" /> property's name.
        /// </summary>
        public const string VersionPropertyName = "Version";

        private string _version = string.Empty;

        /// <summary>
        /// Sets and gets the Version property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public string Version
        {
            get
            {
                return _version;
            }

            set
            {
                if (_version == value)
                {
                    return;
                }

                _version = value;
                RaisePropertyChanged(VersionPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="Copyright" /> property's name.
        /// </summary>
        public const string CopyrightPropertyName = "Copyright";

        private string _copyright = string.Empty;

        /// <summary>
        /// Sets and gets the Copyright property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public string Copyright
        {
            get
            {
                return _copyright;
            }

            set
            {
                if (_copyright == value)
                {
                    return;
                }

                _copyright = value;
                RaisePropertyChanged(CopyrightPropertyName);
            }
        }

        #endregion
    }
}
