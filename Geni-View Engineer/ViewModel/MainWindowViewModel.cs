using CommonServiceLocator;
using GalaSoft.MvvmLight;
using GalaSoft.MvvmLight.CommandWpf;
using GeniView.Engineer.Model;
using GeniView.Engineer.Service;
using System;

namespace GeniView.Engineer.ViewModel
{
    /// <summary>
    /// This class contains properties that the main View can data bind to.
    /// <para>
    /// Use the <strong>mvvminpc</strong> snippet to add bindable properties to this ViewModel.
    /// </para>
    /// <para>
    /// You can also use Blend to data bind with the tool's support.
    /// </para>
    /// <para>
    /// See http://www.galasoft.ch/mvvm
    /// </para>
    /// </summary>
    public class MainWindowViewModel : ViewModelBase, IDisposable
    {
        private IDialogService _dialogService;
        private ApplicationUpdaterService _appUpdater;

#if USER
        private IAuthenticationService _authenticationService;
#endif

        /// <summary>
        /// Initializes a new instance of the MainViewModel class.
        /// </summary>
        public MainWindowViewModel(IDialogService dialogService, ApplicationUpdaterService appUpdater)
        {
            _dialogService = dialogService;

            _appUpdater = appUpdater;
            _appUpdater.ApplicationUpdateAvailable += _appUpdater_ApplicationUpdateAvailable;

#if USER
            _authenticationService = ServiceLocator.Current.GetInstance<IAuthenticationService>();
            _authenticationService.AuthenticationStatusChanged += _authenticationService_AuthenticationStatusChanged;

            IsAdminMode = _authenticationService.IsAuthenticated;
#endif
        }

        public void Dispose()
        {
            if (_appUpdater != null)
            {
                _appUpdater.ApplicationUpdateAvailable -= _appUpdater_ApplicationUpdateAvailable;
                _appUpdater = null;
            }

#if USER
            if (_authenticationService != null)
            {
                _authenticationService.AuthenticationStatusChanged -= _authenticationService_AuthenticationStatusChanged;
                _authenticationService = null;
            }
#endif
        }

        private async void _appUpdater_ApplicationUpdateAvailable(object sender, System.EventArgs e)
        {
            await _appUpdater.CheckAndInstallUpdateInteractivelyAsync();
        }

#if USER
        private void _authenticationService_AuthenticationStatusChanged(object sender, EventArgs e)
        {
            IsAdminMode = _authenticationService.IsAuthenticated;
        }
#endif

        #region Commands

#if USER
        private RelayCommand _exitAdminModeCommand;

        /// <summary>
        /// Gets the ExitAdminModeCommand.
        /// </summary>
        public RelayCommand ExitAdminModeCommand
        {
            get
            {
                return _exitAdminModeCommand
                    ?? (_exitAdminModeCommand = new RelayCommand(
                    () =>
                    {
                        _authenticationService.Logout();
                        _dialogService.ShowMessageBox(NotificationTypes.Information, "Exited Admin Mode.", null, NotificationButtons.OK);
                    },
                    () => IsAdminMode));
            }
        }
#endif

        #endregion

        #region Properties

#if USER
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
#endif

        #endregion
    }
}