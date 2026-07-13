using System.ServiceModel.Syndication;
using System.Xml;
using BimPulse.Core.Models;
using BimPulse.Core.Services;

namespace BimPulse.Infrastructure.Feeds;

public class RssFeedFetcher(HttpClient httpClient, IDeduplicationService dedup) : IFeedFetcher
{
    public async Task<IReadOnlyList<Signal>> FetchAsync(Source source, CancellationToken ct = default)
    {
        await using var stream = await httpClient.GetStreamAsync(source.FeedUrl, ct);
        using var xmlReader = XmlReader.Create(stream, new XmlReaderSettings { CheckCharacters = false });
        var feed = SyndicationFeed.Load(xmlReader);

        return feed.Items.Select(item =>
        {
            var title = item.Title.Text;
            return new Signal
            {
                Title = title,
                Url = item.Links.FirstOrDefault()?.Uri.ToString() ?? string.Empty,
                RawSummary = item.Summary?.Text,
                SignalType = source.DefaultSignalType,
                Category = source.DefaultCategory,
                PublishedAt = item.PublishDate.UtcDateTime,
                SourceId = source.Id,
                ContentHash = dedup.ComputeContentHash(title, source.Name)
            };
        }).Where(s => !string.IsNullOrEmpty(s.Url)).ToList();
    }
}
