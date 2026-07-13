using BimPulse.Core.Models;

namespace BimPulse.Core.Services;

public interface IFeedFetcher
{
    Task<IReadOnlyList<Signal>> FetchAsync(Source source, CancellationToken ct = default);
}
