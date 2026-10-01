namespace LanguageInstitute.Application.Common.Interfaces;

public record SmsMessage(IReadOnlyList<string> Receptors, string Text);

/// <summary>Outcome of an SMS send. <c>Disabled</c> = no provider configured (nothing was sent).</summary>
public record SmsSendResult(bool Success, bool Disabled, string? Error)
{
    public static SmsSendResult Sent() => new(true, false, null);
    public static SmsSendResult Off() => new(false, true, null);
    public static SmsSendResult Fail(string error) => new(false, false, error);
}

public interface ISmsSender
{
    /// <summary>Never throws for provider/network errors; reports them in the result.</summary>
    Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default);
}
