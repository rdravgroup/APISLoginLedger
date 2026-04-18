namespace store_app_apis.Service
{
    /// <summary>
    /// Service for generating professional email templates
    /// Handles OTP emails and confirmation emails
    /// </summary>
    public interface IEmailTemplateService
    {
        /// <summary>
        /// Generate OTP verification email body
        /// </summary>
        /// <param name="name">Recipient name</param>
        /// <param name="otpCode">OTP code to display</param>
        /// <param name="purpose">Purpose of OTP (registration, login, forgot password, create password)</param>
        /// <returns>HTML email body</returns>
        string GenerateOtpEmailBody(string name, string otpCode, string purpose = "registration", string? fallbackEmail = null);

        /// <summary>
        /// Generate OTP email subject line based on purpose
        /// </summary>
        /// <param name="purpose">Purpose of OTP</param>
        /// <returns>Email subject</returns>
        string GenerateOtpEmailSubject(string purpose = "registration");

        /// <summary>
        /// Generate confirmation email body for successful operations
        /// </summary>
        /// <param name="name">Recipient name</param>
        /// <param name="actionType">Type of action (password_created, password_reset, registration_complete, etc.)</param>
        /// <returns>HTML email body</returns>
        string GenerateConfirmationEmailBody(string name, string actionType = "registration", string? fallbackEmail = null);

        /// <summary>
        /// Generate confirmation email subject line
        /// </summary>
        /// <param name="actionType">Type of action</param>
        /// <returns>Email subject</returns>
        string GenerateConfirmationEmailSubject(string actionType = "registration");

        /// <summary>
        /// Generate subscription welcome email subject
        /// </summary>
        string GenerateSubscriptionEmailSubject();

        /// <summary>
        /// Generate subscription welcome email body HTML
        /// </summary>
        /// <param name="name">Recipient friendly name</param>
        /// <param name="ctaUrl">Call-to-action URL</param>
        /// <param name="unsubscribeUrl">Unsubscribe link</param>
        /// <returns>HTML body</returns>
        string GenerateSubscriptionEmailBody(string name, string ctaUrl = "https://codexclear.com", string? unsubscribeUrl = null, string? fallbackEmail = null);

        /// <summary>
        /// Generate broadcast/marketing email body HTML wrapping a dynamic message
        /// </summary>
        /// <param name="name">Recipient name</param>
        /// <param name="header">Header / small title (e.g., "CodeXClear ERP 360 – Product Update")</param>
        /// <param name="messageHtml">Main message HTML (or plain text)</param>
        /// <param name="ctaText">CTA button text</param>
        /// <param name="ctaUrl">CTA URL</param>
        /// <param name="unsubscribeUrl">Unsubscribe link</param>
        string GenerateBroadcastEmailBody(string name, string header, string messageHtml, string ctaText = "Try It Now", string ctaUrl = "https://codexclear.com", string? unsubscribeUrl = null, string? fallbackEmail = null);
    }
}
