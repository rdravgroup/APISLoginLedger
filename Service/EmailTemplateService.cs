namespace store_app_apis.Service
{
    /// <summary>
    /// Email template service implementation
    /// Generates professional HTML email templates for various operations
    /// </summary>
    public class EmailTemplateService : IEmailTemplateService
    {
        private readonly ILogger<EmailTemplateService> _logger;

        public EmailTemplateService(ILogger<EmailTemplateService> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Generate professional OTP email subject line
        /// </summary>
        public string GenerateOtpEmailSubject(string purpose = "registration")
        {
            return purpose switch
            {
                "forgot password" => "🔐 Password Reset - Verify Your Identity | CodeXClear App",
                "login" => "🔑 Login Verification Code | CodeXClear App",
                "create password" => "🔐 Complete Your Account Setup | CodeXClear App",
                _ => "✉️ Email Verification - Complete Your Registration | CodeXClear App"
            };
        }

        /// <summary>
        /// Generate professional OTP email body HTML
        /// </summary>
        public string GenerateOtpEmailBody(string name, string otpCode, string purpose = "registration", string? fallbackEmail = null)
        {
            var (emailHeader, emailMessage, actionText) = purpose switch
            {
                "forgot password" => (
                    "Password Reset Request",
                    "We received a request to reset your password. Use the verification code below to proceed.",
                    "Reset Password"
                ),
                "login" => (
                    "Login Verification Code",
                    "You're attempting to log in to your account. Use the verification code below to complete the login process.",
                    "Verify Login"
                ),
                "create password" => (
                    "Set Up Your Account Password",
                    "Complete your account setup by creating a secure password. Use the verification code below.",
                    "Create Password"
                ),
                _ => (
                    "Email Verification",
                    "Welcome! Please verify your email address by using the code below to complete your registration.",
                    "Verify Email"
                )
            };

            try
            {
                var displayName = !string.IsNullOrWhiteSpace(name)
                    ? name
                    : (!string.IsNullOrWhiteSpace(fallbackEmail) ? fallbackEmail : "User");
                string html = $@"
<!DOCTYPE html>
<html lang='en'>
<head>
    <meta charset='UTF-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <title>OTP Verification</title>
    <style>
        body {{
            font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif;
            line-height: 1.6;
            color: #333;
            margin: 0;
            padding: 0;
            background-color: #f4f4f4;
        }}
        .email-container {{
            max-width: 600px;
            margin: 20px auto;
            background-color: #ffffff;
            border-radius: 8px;
            box-shadow: 0 2px 4px rgba(0, 0, 0, 0.1);
            overflow: hidden;
        }}
        .email-header {{
            background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
            color: #ffffff;
            padding: 40px 20px;
            text-align: center;
        }}
        .email-header h1 {{
            margin: 0;
            font-size: 28px;
            font-weight: 600;
        }}
        .email-body {{
            padding: 40px 30px;
        }}
        .greeting {{
            font-size: 16px;
            margin-bottom: 20px;
            color: #333;
        }}
        .greeting strong {{
            color: #667eea;
        }}
        .message {{
            font-size: 14px;
            color: #666;
            margin-bottom: 30px;
            line-height: 1.8;
        }}
        .otp-section {{
            background-color: #f9f9f9;
            border: 2px solid #667eea;
            border-radius: 6px;
            padding: 25px;
            text-align: center;
            margin: 30px 0;
        }}
        .otp-label {{
            font-size: 12px;
            color: #888;
            text-transform: uppercase;
            letter-spacing: 1px;
            margin-bottom: 10px;
        }}
        .otp-code {{
            font-size: 36px;
            font-weight: bold;
            color: #667eea;
            letter-spacing: 4px;
            font-family: 'Courier New', monospace;
            margin: 15px 0;
        }}
        .otp-note {{
            font-size: 12px;
            color: #999;
            margin-top: 15px;
        }}
        .security-notice {{
            background-color: #fff3cd;
            border-left: 4px solid #ffc107;
            padding: 15px;
            margin: 25px 0;
            border-radius: 4px;
            font-size: 13px;
            color: #856404;
        }}
        .security-notice strong {{
            color: #333;
        }}
        .action-notice {{
            background-color: #e7f3ff;
            border-left: 4px solid #2196F3;
            padding: 15px;
            margin: 25px 0;
            border-radius: 4px;
            font-size: 13px;
            color: #004085;
        }}
        .footer-section {{
            border-top: 1px solid #e0e0e0;
            padding: 20px 30px;
            font-size: 12px;
            color: #999;
            background-color: #fafafa;
        }}
        .footer-section p {{
            margin: 8px 0;
        }}
        .footer-divider {{
            color: #ddd;
            margin: 0 5px;
        }}
        .social-links {{
            text-align: center;
            margin: 15px 0;
        }}
        .social-links a {{
            display: inline-block;
            margin: 0 10px;
            color: #667eea;
            text-decoration: none;
            font-size: 12px;
        }}
        @media only screen and (max-width: 480px) {{
            .email-header {{
                padding: 30px 15px;
            }}
            .email-header h1 {{
                font-size: 22px;
            }}
            .email-body {{
                padding: 25px 15px;
            }}
            .otp-code {{
                font-size: 28px;
                letter-spacing: 2px;
            }}
        }}
    </style>
</head>
<body>
    <div class='email-container'>
        <!-- Header Section -->
        <div class='email-header'>
            <h1>{emailHeader}</h1>
        </div>

        <!-- Body Section -->
        <div class='email-body'>
            <!-- Greeting -->
                <div class='greeting'>
                Hello <strong>{displayName}</strong>,
            </div>

            <!-- Message -->
            <div class='message'>
                {emailMessage}
            </div>

            <!-- OTP Section -->
            <div class='otp-section'>
                <div class='otp-label'>Your Verification Code</div>
                <div class='otp-code'>{otpCode}</div>
                <div class='otp-note'>⏱️ This code expires in <strong>5 minutes</strong></div>
            </div>

            <!-- Security Notice -->
            <div class='security-notice'>
                <strong>🔒 Security Notice:</strong> If you did not request this {purpose}, please ignore this email or contact our support team immediately. Your account may be at risk.
            </div>

            <!-- Action Notice -->
            <div class='action-notice'>
                <strong>ℹ️ Next Step:</strong> Enter this verification code in your app or website to complete your {purpose}.
            </div>

            <!-- Additional Information -->
            <div style='font-size: 13px; color: #666; margin-top: 20px;'>
                <p>For security reasons:</p>
                <ul style='margin: 10px 0; padding-left: 20px;'>
                    <li>Never share this code with anyone</li>
                    <li>Our support team will never ask for this code</li>
                    <li>This code is valid for 5 minutes only</li>
                </ul>
            </div>
        </div>

        <!-- Footer Section -->
        <div class='footer-section'>
            <p style='text-align: center; margin: 0 0 15px 0;'>
                © {DateTime.UtcNow.Year} CodeXClear App. All rights reserved.
            </p>
            <div class='social-links'>
                <a href='#'>Contact Support</a>
                <span class='footer-divider'>|</span>
                <a href='#'>Privacy Policy</a>
                <span class='footer-divider'>|</span>
                <a href='#'>Terms of Service</a>
            </div>
            <p style='text-align: center; margin: 15px 0 0 0; color: #bbb;'>
                This is an automated message. Please do not reply to this email.
            </p>
        </div>
    </div>
</body>
</html>";
                return html;
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[EMAIL-TEMPLATE] Error generating OTP email: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Generate confirmation email subject line
        /// </summary>
        public string GenerateConfirmationEmailSubject(string actionType = "registration")
        {
            return actionType switch
            {
                "password_created" => "✅ Password Created Successfully | CodeXClear App",
                "password_reset" => "✅ Password Reset Successfully | CodeXClear App",
                "registration_complete" => "🎉 Welcome to CodeXClear App!",
                "login_successful" => "✅ You Successfully Logged In | CodeXClear App",
                "logout_successful" => "👋 You've Been Logged Out | CodeXClear App",
                _ => "✅ Action Completed | CodeXClear App"
            };
        }

        /// <summary>
        /// Generate professional confirmation email body HTML
        /// </summary>
        public string GenerateConfirmationEmailBody(string name, string actionType = "registration", string? fallbackEmail = null)
        {
            var (title, message, icon) = actionType switch
            {
                "password_created" => (
                    "Password Created",
                    "Your password has been successfully created. You can now log in with your email and password.",
                    "✅"
                ),
                "password_reset" => (
                    "Password Reset Complete",
                    "Your password has been successfully reset. You can now log in with your new password.",
                    "✅"
                ),
                "registration_complete" => (
                    "Registration Complete",
                    "Your account has been successfully created. You're all set to get started!",
                    "🎉"
                ),
                "login_successful" => (
                    "Login Successful",
                    "You have successfully logged into your CodeXClear App account. If this wasn't you, please change your password immediately.",
                    "✅"
                ),
                "logout_successful" => (
                    "You've Been Logged Out",
                    "You have been successfully logged out from your CodeXClear App account. We hope to see you again soon!",
                    "👋"
                ),
                _ => (
                    "Success",
                    "Your action has been completed successfully.",
                    "✅"
                )
            };

            try
            {
                var displayName = !string.IsNullOrWhiteSpace(name)
                    ? name
                    : (!string.IsNullOrWhiteSpace(fallbackEmail) ? fallbackEmail : "User");
                string html = $@"
<!DOCTYPE html>
<html lang='en'>
<head>
    <meta charset='UTF-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <title>{title}</title>
    <style>
        body {{
            font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif;
            line-height: 1.6;
            color: #333;
            margin: 0;
            padding: 0;
            background-color: #f4f4f4;
        }}
        .email-container {{
            max-width: 600px;
            margin: 20px auto;
            background-color: #ffffff;
            border-radius: 8px;
            box-shadow: 0 2px 4px rgba(0, 0, 0, 0.1);
            overflow: hidden;
        }}
        .email-header {{
            background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
            color: #ffffff;
            padding: 40px 20px;
            text-align: center;
        }}
        .email-header h1 {{
            margin: 0;
            font-size: 32px;
            font-weight: 600;
        }}
        .email-header .icon {{
            font-size: 48px;
            margin-bottom: 10px;
        }}
        .email-body {{
            padding: 40px 30px;
        }}
        .greeting {{
            font-size: 16px;
            margin-bottom: 20px;
            color: #333;
        }}
        .greeting strong {{
            color: #667eea;
        }}
        .message {{
            font-size: 14px;
            color: #666;
            margin-bottom: 30px;
            line-height: 1.8;
        }}
        .success-box {{
            background: linear-gradient(135deg, #84fab0 0%, #8fd3f4 100%);
            border-radius: 6px;
            padding: 25px;
            text-align: center;
            margin: 30px 0;
            color: #fff;
        }}
        .success-box h2 {{
            margin: 0 0 10px 0;
            font-size: 24px;
        }}
        .success-box p {{
            margin: 0;
            opacity: 0.95;
        }}
        .security-box {{
            background-color: #f9f9f9;
            border: 1px solid #e0e0e0;
            padding: 15px;
            border-radius: 4px;
            margin: 25px 0;
            font-size: 13px;
            color: #666;
        }}
        .security-box strong {{
            color: #333;
        }}
        .security-box ul {{
            margin: 10px 0;
            padding-left: 20px;
        }}
        .security-box li {{
            margin: 5px 0;
        }}
        .footer-section {{
            border-top: 1px solid #e0e0e0;
            padding: 20px 30px;
            font-size: 12px;
            color: #999;
            background-color: #fafafa;
        }}
        .footer-section p {{
            margin: 8px 0;
        }}
        .social-links {{
            text-align: center;
            margin: 15px 0;
        }}
        .social-links a {{
            display: inline-block;
            margin: 0 10px;
            color: #667eea;
            text-decoration: none;
            font-size: 12px;
        }}
        @media only screen and (max-width: 480px) {{
            .email-header {{
                padding: 30px 15px;
            }}
            .email-header h1 {{
                font-size: 26px;
            }}
            .email-body {{
                padding: 25px 15px;
            }}
        }}
    </style>
</head>
<body>
    <div class='email-container'>
        <!-- Header Section -->
        <div class='email-header'>
            <div class='icon'>{icon}</div>
            <h1>{title}</h1>
        </div>

        <!-- Body Section -->
        <div class='email-body'>
            <!-- Greeting -->
            <div class='greeting'>
                Hello <strong>{displayName}</strong>,
            </div>

            <!-- Message -->
            <div class='message'>
                {message}
            </div>

            <!-- Success Box -->
            <div class='success-box'>
                <h2>{icon} All Set!</h2>
                <p>Your account is ready to use.</p>
            </div>

            <!-- Security Box -->
            <div class='security-box'>
                <strong>🔒 Security Reminder:</strong>
                <ul>
                    <li>Keep your password secure and never share it</li>
                    <li>Log out from shared devices</li>
                    <li>Report any suspicious activity immediately</li>
                </ul>
            </div>
        </div>

        <!-- Footer Section -->
        <div class='footer-section'>
            <p style='text-align: center; margin: 0 0 15px 0;'>
                © {DateTime.UtcNow.Year} CodeXClear App. All rights reserved.
            </p>
            <div class='social-links'>
                <a href='#'>Contact Support</a> | 
                <a href='#'>Privacy Policy</a> | 
                <a href='#'>Terms of Service</a>
            </div>
            <p style='text-align: center; margin: 15px 0 0 0; color: #bbb;'>
                This is an automated message. Please do not reply to this email.
            </p>
        </div>
    </div>
</body>
</html>";
                return html;
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[EMAIL-TEMPLATE] Error generating confirmation email: {ex.Message}");
                throw;
            }
        }

                /// <summary>
                /// Subscription welcome subject
                /// </summary>
                public string GenerateSubscriptionEmailSubject()
                {
                        return "Welcome to CodeXClear ERP 360 – You’re subscribed!";
                }

                /// <summary>
                /// Subscription welcome body (HTML)
                /// </summary>
                public string GenerateSubscriptionEmailBody(string name, string ctaUrl = "https://codexclear.com", string? unsubscribeUrl = null, string? fallbackEmail = null)
                {
                    var displayName = !string.IsNullOrWhiteSpace(name) ? name : (!string.IsNullOrWhiteSpace(fallbackEmail) ? fallbackEmail : "User");
                        var unsubscribe = string.IsNullOrWhiteSpace(unsubscribeUrl) ? "https://codexclear.com/unsubscribe" : unsubscribeUrl;
                        var companyAddress = "KH179 Anand Puram, STP Chauraha, Gomtinagar Extension, Lucknow – 226010, UP, India";

                        try
                        {
                                string html = $@"
<!DOCTYPE html>
<html lang='en'>
<head>
    <meta charset='utf-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1'>
    <title>Welcome to CodeXClear ERP 360</title>
    <style>
        body {{ font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; background:#f4f4f4; margin:0; padding:0; color:#333 }}
        .container {{ max-width:600px; margin:24px auto; background:#fff; border-radius:8px; overflow:hidden; box-shadow:0 2px 6px rgba(0,0,0,0.06) }}
        .header {{ background:linear-gradient(135deg,#667eea 0%,#764ba2 100%); color:#fff; padding:28px 20px; text-align:center }}
        .header h1 {{ margin:0; font-size:22px }}
        .body {{ padding:28px 24px; line-height:1.6 }}
        .cta {{ display:inline-block; background:#667eea; color:#fff; padding:12px 18px; border-radius:6px; text-decoration:none; margin-top:12px }}
        .footer {{ background:#fafafa; padding:14px 20px; font-size:12px; color:#777; text-align:center }}
        ul {{ margin:10px 0 20px 20px }}
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h1>CodeXClear ERP 360</h1>
        </div>
        <div class='body'>
            <p>Hello <strong>{displayName}</strong>,</p>
            <p>Thank you for subscribing! You’re now part of the CodeXClear ERP 360 community.</p>
            <p>Here’s what you can expect:</p>
            <ul>
                <li>News alerts on product updates and features</li>
                <li>Tips to maximize your ERP efficiency</li>
                <li>Exclusive insights into upcoming modules</li>
            </ul>
            <p>👉 Get started today:</p>
            <p><a class='cta' href='{ctaUrl}'>Explore Dashboard</a></p>
            <p>We’re excited to have you with us.<br/>— The CodeXClear Team</p>
        </div>
        <div class='footer'>
            <div>{companyAddress} | <a href='{unsubscribe}'>Unsubscribe</a> | <a href='https://codexclear.com'>Website</a></div>
        </div>
    </div>
</body>
</html>
";
                                return html;
                        }
                        catch (Exception ex)
                        {
                                _logger?.LogError($"[EMAIL-TEMPLATE] Error generating subscription email: {ex.Message}");
                                throw;
                        }
                }

                /// <summary>
                /// Broadcast/marketing email body
                /// </summary>
                public string GenerateBroadcastEmailBody(string name, string header, string messageHtml, string ctaText = "Try It Now", string ctaUrl = "https://codexclear.com", string? unsubscribeUrl = null, string? fallbackEmail = null)
                {
                    var displayName = !string.IsNullOrWhiteSpace(name) ? name : (!string.IsNullOrWhiteSpace(fallbackEmail) ? fallbackEmail : "User");
                        var unsubscribe = string.IsNullOrWhiteSpace(unsubscribeUrl) ? "https://codexclear.com/unsubscribe" : unsubscribeUrl;
                        var companyAddress = "KH179 Anand Puram, STP Chauraha, Gomtinagar Extension, Lucknow – 226010, UP, India";

                        try
                        {
                                string html = $@"
<!DOCTYPE html>
<html lang='en'>
<head>
    <meta charset='utf-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1'>
    <title>{header}</title>
    <style>
        body {{ font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; background:#f4f4f4; margin:0; padding:0; color:#333 }}
        .container {{ max-width:700px; margin:20px auto; background:#fff; border-radius:8px; overflow:hidden; box-shadow:0 2px 6px rgba(0,0,0,0.06) }}
        .header {{ background:linear-gradient(135deg,#667eea 0%,#764ba2 100%); color:#fff; padding:26px 20px; text-align:center }}
        .header h1 {{ margin:0; font-size:20px }}
        .subheader {{ color:#fff; opacity:0.95; font-size:13px; margin-top:6px }}
        .body {{ padding:26px 24px; line-height:1.6; color:#333 }}
        .bullets {{ margin:12px 0 18px 20px }}
        .cta {{ display:inline-block; background:#28a745; color:#fff; padding:12px 18px; border-radius:6px; text-decoration:none; margin-top:12px }}
        .footer {{ background:#fafafa; padding:14px 20px; font-size:12px; color:#777; text-align:center }}
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h1>CodeXClear ERP 360 – Product Update</h1>
        </div>
        <div class='body'>
            <p>Hello <strong>{displayName}</strong>,</p>
            <p>We’re excited to share something new with you!</p>
            <div>{messageHtml}</div>
            <p style='margin-top:18px'>
                <a class='cta' href='{ctaUrl}'>{ctaText}</a>
            </p>
            <p>We’re committed to helping you manage your business smarter and faster.<br/>Thank you for being part of the CodeXClear community.</p>
            <p>— The CodeXClear Team</p>
        </div>
        <div class='footer'>
            <div>{companyAddress} | <a href='{unsubscribe}'>Unsubscribe</a> | <a href='https://codexclear.com'>Website</a></div>
        </div>
    </div>
</body>
</html>
";
                                return html;
                        }
                        catch (Exception ex)
                        {
                                _logger?.LogError($"[EMAIL-TEMPLATE] Error generating broadcast email: {ex.Message}");
                                throw;
                        }
                }
    }
}
