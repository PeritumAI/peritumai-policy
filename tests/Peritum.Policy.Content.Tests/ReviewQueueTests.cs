using Peritum.Policy.Content.Tools;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Content.Tests;

public class ReviewQueueTests
{
    [Fact]
    public void Queue_is_oldest_first_and_can_filter_by_framework()
    {
        var pack = Pack();
        Assert.True(ReviewQueue.TryList(pack, null, out var items, out var error), error);
        Assert.Equal(["gdpr:never", "euaia:old-req", "euaia:art-9"], items.Select(item => item.Id).ToArray());
        Assert.Equal("", items[0].ReviewedOn);
        Assert.Equal("2020-01-01", items[1].ReviewedOn);
        Assert.Equal("2024-06-01", items[2].ReviewedOn);
        Assert.DoesNotContain(items, item => item.Id == "euaia:art-10");

        Assert.True(ReviewQueue.TryList(pack, "gdpr", out var gdpr, out error), error);
        Assert.Equal(["gdpr:never"], gdpr.Select(item => item.Id).ToArray());
        Assert.False(ReviewQueue.TryList(pack, "nope", out _, out error));
        Assert.Contains("Unknown framework 'nope'", error, StringComparison.Ordinal);

        var text = ReviewQueue.Format(items);
        Assert.StartsWith("queue: 3", text, StringComparison.Ordinal);
        Assert.Contains("- | requirement | gdpr:never |", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Crosswalk_lists_other_frameworks_that_share_a_control()
    {
        var pack = Pack();
        Assert.True(CrosswalkReport.TryFormat(pack, "euaia:art-9", out var text, out var error), error);
        Assert.Contains("requirement: euaia:art-9", text, StringComparison.Ordinal);
        Assert.Contains("PAI-RSK-01", text, StringComparison.Ordinal);
        Assert.Contains("gdpr:never | gdpr | GDPR", text, StringComparison.Ordinal);
        Assert.DoesNotContain("euaia:art-10", text, StringComparison.Ordinal);

        Assert.False(CrosswalkReport.TryFormat(pack, "missing:one", out _, out error));
        Assert.Contains("Unknown requirement 'missing:one'", error, StringComparison.Ordinal);
    }

    private static ContentPack Pack()
    {
        Requirement Req(string id, string status, string? reviewed) => new()
        {
            Id = id,
            Title = id.StartsWith("gdpr", StringComparison.Ordinal) ? "GDPR" : "Risk system",
            Status = status,
            ReviewedOn = reviewed,
            Sources = [new SourceRef { Type = "official", Cite = "Example" }],
            SourceFile = "frameworks/" + id.Split(':')[0] + "/requirements.yaml",
        };

        return new ContentPack
        {
            Vocab = new Vocabulary
            {
                Sets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
                {
                    ["frameworks"] = ["euaia", "gdpr"],
                },
            },
            Frameworks =
            [
                new FrameworkBundle
                {
                    Folder = "euaia",
                    Framework = new Framework { Id = "euaia", Name = "EU AI Act" },
                    Requirements =
                    [
                        Req("euaia:art-9", Schema.Draft, "2024-06-01"),
                        Req("euaia:art-10", Schema.Approved, null),
                        Req("euaia:old", Schema.Draft, "2020-01-01") with { Id = "euaia:old-req", Title = "Old" },
                    ],
                },
                new FrameworkBundle
                {
                    Folder = "gdpr",
                    Framework = new Framework { Id = "gdpr", Name = "GDPR" },
                    Requirements = [Req("gdpr:art-5", Schema.Draft, null) with { Id = "gdpr:never" }],
                },
            ],
            Controls =
            [
                new Control { Id = "PAI-RSK-01", Title = "Risk", Domain = "risk", Status = Schema.Approved },
            ],
            Mappings =
            [
                new ControlMapping { Requirement = "euaia:art-9", Controls = ["PAI-RSK-01"], Coverage = "full", Status = Schema.Approved },
                new ControlMapping { Requirement = "euaia:art-10", Controls = ["PAI-RSK-01"], Coverage = "full", Status = Schema.Approved },
                new ControlMapping { Requirement = "gdpr:never", Controls = ["PAI-RSK-01"], Coverage = "partial", Status = Schema.Approved },
            ],
        };
    }
}
