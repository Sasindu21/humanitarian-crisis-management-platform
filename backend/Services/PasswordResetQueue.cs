using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;

namespace HumanitarianCrisis.Api.Services;

// A bounded, single-process queue keeps account lookup and SMTP out of the HTTP response path.
public sealed class PasswordResetQueue(TimeProvider clock)
{
    private readonly Channel<string> _channel = Channel.CreateBounded<string>(new BoundedChannelOptions(100)
    {
        SingleReader = true,
        FullMode = BoundedChannelFullMode.Wait
    });
    private readonly object _gate = new();
    private readonly Dictionary<string, AddressWindow> _addresses = new();

    public bool TryEnqueue(string email)
    {
        var normalized = email.Trim().Normalize().ToUpperInvariant();
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
        var now = clock.GetUtcNow();
        lock (_gate)
        {
            // Bound both queue and cooldown memory, including for nonexistent accounts.
            foreach (var expired in _addresses.Where(x => x.Value.Start.AddHours(1) <= now).Select(x => x.Key).ToArray())
                _addresses.Remove(expired);

            _addresses.TryGetValue(key, out var window);
            if (window is not null && (window.Count >= 3 || window.Last.AddMinutes(1) > now)) return false;
            if (window is null && _addresses.Count >= 10_000) return false;
            if (!_channel.Writer.TryWrite(email.Trim())) return false;

            _addresses[key] = window is null
                ? new AddressWindow(now, now, 1)
                : window with { Last = now, Count = window.Count + 1 };
            return true;
        }
    }

    public IAsyncEnumerable<string> ReadAllAsync(CancellationToken cancellationToken)
        => _channel.Reader.ReadAllAsync(cancellationToken);

    private sealed record AddressWindow(DateTimeOffset Start, DateTimeOffset Last, int Count);
}
