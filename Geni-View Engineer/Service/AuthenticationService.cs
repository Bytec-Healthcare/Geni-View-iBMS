using GeniView.Engineer.Model;
using NLog;
using System;

namespace GeniView.Engineer.Service
{
    public class AuthenticationService : IAuthenticationService
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        /// WARNING: This is NOT very secure. The purpose is to make a basic security check for admin users.
        private readonly string[] _adminPasswordHashes =
            {
                "$BYTECGVPWDHASH$V1$10000$qryTbvttDPZtwuhz4NQtWEsCCAPvq1eGpoJ6ToNKcydprgBC", // bytecadmin@!@#
                "placeholder"                                                                // fake
            };

        private bool _isAuthenticated = false;

        public event EventHandler AuthenticationStatusChanged;

        /// <summary>
        /// Gets the status of user authentication to Admin mode.
        /// WARNING: This always returns True in ENGINEER build.
        /// </summary>
        public bool IsAuthenticated
        {
            get
            {
#if ENGINEER
                return true;
#else
                return _isAuthenticated;
#endif
            }
            private set
            {
                if (value == _isAuthenticated)
                    return;

                _isAuthenticated = value;

                AuthenticationStatusChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool Login(string password)
        {
            Logout();

            try
            {
                foreach (var item in _adminPasswordHashes)
                {
                    if (SecurePasswordHasher.Verify(password, item))
                    {
                        IsAuthenticated = true;
                        break;
                    }
                }
            }
            catch (Exception)
            {
                IsAuthenticated = false; ;
            }

            _logger.Info($"Attempt to log in to Admin Mode with result: {IsAuthenticated}.");

            return IsAuthenticated;
        }

        public void Logout()
        {
            IsAuthenticated = false;

            _logger.Info("Logged out of Admin Mode.");
        }
    }
}