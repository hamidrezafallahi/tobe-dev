using System.Threading.Channels;
using LanguageInstitute.Application.Common.Interfaces;

namespace LanguageInstitute.Infrastructure.Services;

/// <summary>
/// In-memory hand-off to the delivery service. A restart loses only what was still queued: those notifications are
/// saved already and stay in the bell.
/// </summary>
public sealed class NotificationQueue : INotificationQueue
{
    private readonly Channel<UserNotificationMessage> _channel = Channel.CreateBounded<UserNotificationMessage>(
        new BoundedChannelOptions(2000) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    public ChannelReader<UserNotificationMessage> Reader => _channel.Reader;

    public void Enqueue(UserNotificationMessage message) => _channel.Writer.TryWrite(message);
}
