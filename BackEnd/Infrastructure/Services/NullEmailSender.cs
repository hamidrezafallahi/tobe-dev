using LanguageInstitute.Application.Common.Interfaces;

namespace LanguageInstitute.Infrastructure.Services;

/// <summary>No-op sender when SMTP is disabled (local dev without mail server).</summary>
public class NullEmailSender : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
