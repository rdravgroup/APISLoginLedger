namespace store_app_apis.Modal
{
    /// <summary>
    /// Enum to determine which role a user gets during registration
    /// </summary>
    public enum RegistrationType
    {
        /// <summary>
        /// First time user registration from public - assigns 'user' role
        /// </summary>
        PublicUserRegistration = 0,

        /// <summary>
        /// First system registration - assigns 'super_admin' role
        /// </summary>
        FirstTimeRegistration = 1,

        /// <summary>
        /// Registration via super admin invitation - assigns 'admin' role
        /// </summary>
        SuperAdminInvite = 2,

        /// <summary>
        /// Registration via admin invitation - assigns 'staff' role
        /// </summary>
        AdminInvite = 3
    }
}
