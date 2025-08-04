using System;

namespace GeniView.Engineer.Model
{
    /// <summary>
    /// Provides basic, NOT secure authentication mechanism.
    /// WARNING: This is NOT very secure. The purpose is to make a basic security check for admin users.
    /// </summary>
    public interface IAuthenticationService
    {
        /// <summary>
        /// Authenticates the user.
        /// </summary>
        /// <param name="password">User password.</param>
        /// <returns>Returns true if authenticated, false otherwise.</returns>
        bool Login(string password);

        /// <summary>
        /// Logs out current user.
        /// </summary>
        void Logout();

        /// <summary>
        /// Returns true if authenticated, false otherwise.
        /// </summary>
        bool IsAuthenticated { get; }

        /// <summary>
        /// Event raised when authentication status changes.
        /// </summary>
        event EventHandler AuthenticationStatusChanged;
    }
}