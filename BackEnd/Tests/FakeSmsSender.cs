using LanguageInstitute.Application.Common.Interfaces;

namespace LanguageInstitute.Tests;

public sealed class FakeSmsSender : ISmsSender
{
    private readonly List<SmsMessage> _sent = [];
    private readonly object _gate = new();

    /// <summary>When set, the next sends fail with this error (simulates provider outage).</summary>
    public string? FailWith { get; set; }

    public IReadOnlyList<SmsMessage> Sent
    {
        get { lock (_gate) return _sent.ToList(); }
    }

    public Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        if (FailWith is not null)
            return Task.FromResult(SmsSendResult.Fail(FailWith));
        lock (_gate) _sent.Add(message);
        return Task.FromResult(SmsSendResult.Sent());
    }
}
