using LanguageInstitute.Application.Common.Interfaces;

namespace LanguageInstitute.Tests;

public sealed class FakeEmailSender : IEmailSender
{
    private readonly List<EmailMessage> _sent = [];

    public IReadOnlyList<EmailMessage> Sent => _sent;

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        _sent.Add(message);
        return Task.CompletedTask;
    }

    public void Clear() => _sent.Clear();
}
