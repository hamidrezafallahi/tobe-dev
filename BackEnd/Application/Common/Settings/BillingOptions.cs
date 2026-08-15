namespace LanguageInstitute.Application.Common.Settings;

/// <summary>Institute billing policy. Full feature-flag UI is P095.</summary>
public class BillingOptions
{
    public const string SectionName = "Billing";

    /// <summary>When true, new enrollments start as PendingPayment and become Active when the invoice is Paid.</summary>
    public bool ActivateOnPay { get; set; }

    /// <summary>P064 — local online gateway sandbox. Off by default; turn on only for staging/dev.</summary>
    public bool OnlineGatewayEnabled { get; set; }
}
