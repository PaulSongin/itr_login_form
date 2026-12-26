using System.Threading.Channels;

namespace UserManagementApp.Services;

public sealed record EmailJob(string ToEmail, string ToName, string ConfirmationUrl);

public interface IEmailQueue
{
    ValueTask EnqueueAsync(EmailJob job, CancellationToken cancellationToken = default);
    IAsyncEnumerable<EmailJob> DequeueAllAsync(CancellationToken cancellationToken);
}

public sealed class EmailQueue : IEmailQueue
{
    private readonly Channel<EmailJob> _channel = Channel.CreateUnbounded<EmailJob>(
        new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });

    public ValueTask EnqueueAsync(EmailJob job, CancellationToken cancellationToken = default)
        => _channel.Writer.WriteAsync(job, cancellationToken);

    public IAsyncEnumerable<EmailJob> DequeueAllAsync(CancellationToken cancellationToken)
        => _channel.Reader.ReadAllAsync(cancellationToken);
}
