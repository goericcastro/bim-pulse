using BimPulse.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace BimPulse.Infrastructure.Data;

public static class SeedData
{
    public static async Task SeedAsync(BimPulseDbContext db)
    {
        if (await db.Sources.AnyAsync()) return;

        db.Sources.AddRange(
            new Source
            {
                Name = "AEC Magazine",
                FeedUrl = "https://aecmag.com/feed",
                DefaultCategory = Category.Software,
                DefaultSignalType = SignalType.News
            },
            new Source
            {
                Name = "Architosh",
                FeedUrl = "https://architosh.com/feed/",
                DefaultCategory = Category.Software,
                DefaultSignalType = SignalType.News
            },
            new Source
            {
                Name = "BIM+ (pbctoday)",
                FeedUrl = "https://www.pbctoday.co.uk/news/category/bim-news/feed/",
                DefaultCategory = Category.Software,
                DefaultSignalType = SignalType.News
            },
            new Source
            {
                Name = "BIM Ireland",
                FeedUrl = "https://www.bimireland.ie/feed/",
                DefaultCategory = Category.Software,
                DefaultSignalType = SignalType.News
            },
            new Source
            {
                Name = "Construction Dive",
                FeedUrl = "https://www.constructiondive.com/feeds/news/",
                DefaultCategory = Category.Metodologia,
                DefaultSignalType = SignalType.News
            },
            new Source
            {
                // UK's national BIM standards body (successor to UK BIM Alliance/NBS) —
                // primary practical source for ISO 19650 revision coverage.
                Name = "NIMA (UK BIM standards)",
                FeedUrl = "https://wearenima.im/feed/",
                DefaultCategory = Category.Normativas,
                DefaultSignalType = SignalType.News
            },
            new Source
            {
                Name = "viAct (AI + construction)",
                FeedUrl = "https://viact.ai/blog-feed.xml",
                DefaultCategory = Category.InteligenciaArtificial,
                DefaultSignalType = SignalType.News
            },
            new Source
            {
                // Targeted arXiv query (BIM/IFC intersected with AI/ML terms) instead of the
                // generic cs.AI firehose, which was too noisy for this product's purpose.
                Name = "arXiv: BIM + IA (papers)",
                FeedUrl = "https://export.arxiv.org/api/query?search_query=all:%22building+information+modeling%22+AND+all:%28artificial+intelligence+OR+machine+learning%29&sortBy=submittedDate&sortOrder=descending&max_results=20",
                DefaultCategory = Category.InteligenciaArtificial,
                DefaultSignalType = SignalType.Paper
            }
        );

        await db.SaveChangesAsync();
    }
}
