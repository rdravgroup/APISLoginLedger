using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal;

public class InitiatePaymentRequest
{
    [Required] public string CompanyId { get; set; } = null!;
    public string Gateway { get; set; } = "razorpay";
    public string PlanName { get; set; } = "annual";
    public string? Notes { get; set; }
    // Optional voucher code to be applied before creating gateway order
    public string? VoucherCode { get; set; }
}

public class RenewSubscriptionRequest
{
    [Required] public string CompanyId { get; set; } = null!;
    public string PlanName { get; set; } = "annual";
    public string? Gateway { get; set; } = "razorpay";
    public string? VoucherCode { get; set; }
    public long? PaymentId { get; set; }
    public string? Notes { get; set; }
}

public partial class InitiatePaymentResponse
{
    public string PaymentId { get; set; } = null!;
    public string Gateway { get; set; } = null!;
    public string GatewayOrderId { get; set; } = null!;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "INR";
    public string KeyId { get; set; } = null!;
    public string CompanyName { get; set; } = null!;
    public string UserEmail { get; set; } = null!;
    public string UserPhone { get; set; } = null!;
    public string? CallbackUrl { get; set; }
    public string PlanName { get; set; } = null!;
    public int DurationDays { get; set; }
    // If false, frontend should not present payment UI (gateways disabled)
    public bool PaymentEnabled { get; set; } = true;
}

public partial class InitiatePaymentResponse
{
    // If non-null, frontend should POST form to this URL with the provided fields
    public string? GatewayRedirectUrl { get; set; }
    public Dictionary<string, string>? GatewayFields { get; set; }
}

public class VerifyPaymentRequest
{
    // InternalPaymentId is optional — verification may be initiated via gateway ids
    public string? InternalPaymentId { get; set; }
    public string? GatewayOrderId { get; set; }
    public string? GatewayPaymentId { get; set; }
    public string? GatewaySignature { get; set; }
}

public class VerifyPaymentResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = null!;
    public string CompanyId { get; set; } = null!;
    public string CompanyStatus { get; set; } = null!;
    public DateTime? AccessExpiryDate { get; set; }
}

public class PaymentStatusResponse
{
    public string CompanyId { get; set; } = null!;
    public string CompanyName { get; set; } = null!;
    public bool IsPaymentDone { get; set; }
    public bool IsActive { get; set; }
    public DateTime? LastPaymentDate { get; set; }
    public DateTime? AccessExpiryDate { get; set; }
    public bool IsExpired { get; set; }
    public int DaysRemaining { get; set; }
    public bool ShowPayButton { get; set; }
    public string? PaymentButtonLabel { get; set; }
}

public class SubscriptionPlan
{
    public string PlanId { get; set; } = null!;
    public string Name { get; set; } = null!;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "INR";
    public int DurationDays { get; set; }
    public string Description { get; set; } = null!;
    public bool IsRecommended { get; set; }
}

public class RunExpiryJobRequest
{
    public string? TriggerNote { get; set; }
    public bool ForceDeactivate { get; set; } = false;
}

public class RunExpiryJobResponse
{
    public int RemindersSent { get; set; }
    public int CompaniesDeactivated { get; set; }
    public List<string> ProcessedCompanies { get; set; } = new();
    public string Message { get; set; } = null!;
    public DateTime ExecutedAt { get; set; } = DateTime.UtcNow;
}

// Reconciliation DTOs
public class ReconcileRequest
{
    public int OlderThanMinutes { get; set; } = 10;
}

public class ReconcileResult
{
    public int CheckedCount { get; set; }
    public int ActivatedCount { get; set; }
    public int NotConfirmedCount { get; set; }
    public int SkippedCount { get; set; }
    public int Errors { get; set; }
    public List<long> ActivatedPaymentIds { get; set; } = new();
    public string Message { get; set; } = null!;
    public DateTime ExecutedAt { get; set; } = DateTime.UtcNow;
}
