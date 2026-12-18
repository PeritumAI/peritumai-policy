using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Peritum.Policy.Cli;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;
using Peritum.Policy.Render.Output;

namespace Peritum.Policy.Golden.Tests;

public class PolicyPackTests
{
    private static readonly string[] Companies = ["c00-testbed", "calisi-hotel"];

    [Fact]
    public void Folder_name_drops_illegal_path_characters()
    {
        Assert.Equal("ABC \u2013 AI policy pack \u2013 2026-10-01", PackLayout.FolderName("A/B:C*?", "2026-10-01"));
        Assert.Equal("Foo \u2013 AI policy pack \u2013 2026-10-01", PackLayout.FolderName("Foo.", "2026-10-01"));
        Assert.Equal("Testbed Industries Ltd \u2013 AI policy pack \u2013 2026-10-01", PackLayout.FolderName("Testbed Industries Ltd", "2026-10-01"));
    }

    [Fact]
    public void Synthetic_pack_has_the_section_5_shape()
    {
        using var temp = new TempFolder();
        var directory = Path.Combine(temp.Path, "on");
        var off = Path.Combine(temp.Path, "off");
        {
            PackWriter.Write(Sample(), [], directory, explanations: true, PlainPolicies(), Glossary());
            PackWriter.Write(Sample(), [], off, explanations: false, PlainPolicies(), Glossary());

            foreach (var name in PackLayout.MainFiles)
            {
                Assert.True(File.Exists(Path.Combine(directory, name)), name);
                var doc = Docx(Path.Combine(directory, name));
                Assert.Contains("w:styleId=\"Heading1\"", doc.Styles, StringComparison.Ordinal);
                Assert.Contains("<w:name w:val=\"heading 1\"", doc.Styles, StringComparison.Ordinal);
                Assert.Contains("Calibri", doc.Styles, StringComparison.Ordinal);
                Assert.Contains("w:val=\"Heading1\"", doc.Document, StringComparison.Ordinal);
                Assert.Contains(OutputCopy.Disclaimer, doc.Footer, StringComparison.Ordinal);
                Assert.Contains("2026-10-01", doc.Footer, StringComparison.Ordinal);
                Assert.Contains("0.1.0", doc.Footer, StringComparison.Ordinal);
            }

            Assert.Equal(5, MaxColumns(Docx(Path.Combine(directory, "03 AI tools register.docx")).Document));
            Assert.Equal(5, MaxColumns(Docx(Path.Combine(directory, "04 Action plan.docx")).Document));
            Assert.Equal(4, MaxColumns(Docx(Path.Combine(off, "04 Action plan.docx")).Document));
            Assert.Contains("w:w=\"11906\"", Docx(Path.Combine(directory, "03 AI tools register.docx")).Document, StringComparison.Ordinal);
            Assert.Contains("w:h=\"16838\"", Docx(Path.Combine(directory, "04 Action plan.docx")).Document, StringComparison.Ordinal);

            var onPolicy = Docx(Path.Combine(directory, "01 AI Policy.docx"));
            var offPolicy = Docx(Path.Combine(off, "01 AI Policy.docx"));
            Assert.Contains("Why this applies to you", onPolicy.Document, StringComparison.Ordinal);
            // The main pack is for reading and signing: no clause ids or "Implements" lines, even with explanations on.
            Assert.DoesNotContain("Implements:", onPolicy.Document, StringComparison.Ordinal);
            Assert.DoesNotContain("POL-AI-AUP-001", onPolicy.Document, StringComparison.Ordinal);
            Assert.Contains("These rules", onPolicy.Document, StringComparison.Ordinal);
            Assert.Contains("Glossary", onPolicy.Document, StringComparison.Ordinal);
            Assert.Contains("Sign-off", onPolicy.Document, StringComparison.Ordinal);
            Assert.Contains("A control is a measure you keep in place.", onPolicy.Document, StringComparison.Ordinal);
            Assert.Contains("Source: NIST CSF 2.0", onPolicy.Document, StringComparison.Ordinal);
            Assert.Contains("You must use only listed tools.", onPolicy.Document, StringComparison.Ordinal);
            Assert.DoesNotContain("Why this applies to you", offPolicy.Document, StringComparison.Ordinal);
            Assert.DoesNotContain("Implements:", offPolicy.Document, StringComparison.Ordinal);
            Assert.DoesNotContain("Source: NIST CSF 2.0", offPolicy.Document, StringComparison.Ordinal);
            Assert.Contains("You must use only listed tools.", offPolicy.Document, StringComparison.Ordinal);

            var onStart = Docx(Path.Combine(directory, "00 Start here.docx")).Document;
            var offStart = Docx(Path.Combine(off, "00 Start here.docx")).Document;
            Assert.Contains("People interact with Bot.", onStart, StringComparison.Ordinal);
            Assert.Contains("Applies because the organisation is in the EU.", onStart, StringComparison.Ordinal);
            Assert.DoesNotContain("People interact with Bot.", offStart, StringComparison.Ordinal);
            Assert.DoesNotContain("Applies because", offStart, StringComparison.Ordinal);

            var handbook = Docx(Path.Combine(directory, "06 Controls handbook.docx")).Document;
            Assert.Contains("Contents", handbook, StringComparison.Ordinal);
            Assert.Contains("w:anchor=\"b_PAI_GOV_01\"", handbook, StringComparison.Ordinal);
            Assert.Contains("pageBreakBefore", handbook, StringComparison.Ordinal);
            Assert.Contains("Why this applies to you", handbook, StringComparison.Ordinal);
            Assert.DoesNotContain("Why this applies to you", Docx(Path.Combine(off, "06 Controls handbook.docx")).Document, StringComparison.Ordinal);

            var xlsx = XlsxXml(Path.Combine(directory, PackLayout.SpecialistFolder, "registers.xlsx"));
            Assert.Contains("orientation=\"landscape\"", xlsx, StringComparison.Ordinal);
            Assert.Contains("fitToWidth=\"1\"", xlsx, StringComparison.Ordinal);
            Assert.Contains("Print_Titles", xlsx, StringComparison.Ordinal);
            Assert.Contains("Acme North", xlsx, StringComparison.Ordinal);

            var again = Path.Combine(temp.Path, "again");
            PackWriter.Write(Sample(), [], again, explanations: true, PlainPolicies(), Glossary());
            foreach (var name in PackLayout.MainFiles)
                Assert.Equal(File.ReadAllBytes(Path.Combine(directory, name)), File.ReadAllBytes(Path.Combine(again, name)));
            Assert.Equal(
                File.ReadAllBytes(Path.Combine(directory, PackLayout.SpecialistFolder, "registers.xlsx")),
                File.ReadAllBytes(Path.Combine(again, PackLayout.SpecialistFolder, "registers.xlsx")));
        }
    }

    [Fact]
    public void Testbed_and_calisi_packs_have_every_file()
    {
        var root = RepoRoot();
        using var temp = new TempFolder();
        var output = Path.Combine(temp.Path, "output");
        var quiet = Path.Combine(temp.Path, "quiet");
        {
            foreach (var id in Companies)
            {
                var writer = new StringWriter();
                var code = RunWorkflow.RunCompany(
                    Path.Combine(root, "companies", id + ".yaml"),
                    Path.Combine(root, "content"),
                    "2026-10-01",
                    output,
                    null,
                    writer,
                    pack: true);
                Assert.Equal(0, code);
                var folder = Directory.GetDirectories(output).Single(path => Path.GetFileName(path).Contains(id == "c00-testbed" ? "Testbed Industries Ltd" : "Calisi Hotel", StringComparison.Ordinal));
                foreach (var name in PackLayout.MainFiles)
                    Assert.True(File.Exists(Path.Combine(folder, name)), id + " " + name);
                var specialist = Path.Combine(folder, PackLayout.SpecialistFolder);
                foreach (var name in new[] { "index.html", "run.json", "trace.json", "registers.xlsx", "report.css", "report.js" })
                    Assert.True(File.Exists(Path.Combine(specialist, name)), id + " " + name);
                Assert.NotEmpty(Directory.GetFiles(Path.Combine(specialist, "policies"), "*.docx"));
                Assert.NotEmpty(Directory.GetFiles(Path.Combine(specialist, "policies"), "*.md"));

                foreach (var name in PackLayout.MainFiles)
                {
                    var doc = Docx(Path.Combine(folder, name));
                    Assert.Contains("w:styleId=\"Heading1\"", doc.Styles, StringComparison.Ordinal);
                    Assert.Contains("w:styleId=\"Heading2\"", doc.Styles, StringComparison.Ordinal);
                    Assert.Contains("w:styleId=\"Title\"", doc.Styles, StringComparison.Ordinal);
                    Assert.Contains("Calibri", doc.Styles, StringComparison.Ordinal);
                    Assert.Contains(OutputCopy.Disclaimer, doc.Footer, StringComparison.Ordinal);
                }

                Assert.True(MaxColumns(Docx(Path.Combine(folder, "03 AI tools register.docx")).Document) <= 5);
                Assert.True(MaxColumns(Docx(Path.Combine(folder, "04 Action plan.docx")).Document) <= 5);
                Assert.Contains("w:w=\"11906\"", Docx(Path.Combine(folder, "03 AI tools register.docx")).Document, StringComparison.Ordinal);
                Assert.Contains("w:h=\"16838\"", Docx(Path.Combine(folder, "03 AI tools register.docx")).Document, StringComparison.Ordinal);
                var xlsx = XlsxXml(Path.Combine(specialist, "registers.xlsx"));
                Assert.Contains("orientation=\"landscape\"", xlsx, StringComparison.Ordinal);
                Assert.Contains("fitToWidth=\"1\"", xlsx, StringComparison.Ordinal);
            }

            var offWriter = new StringWriter();
            Assert.Equal(0, RunWorkflow.RunCompany(
                Path.Combine(root, "companies", "c00-testbed.yaml"),
                Path.Combine(root, "content"),
                "2026-10-01",
                quiet,
                null,
                offWriter,
                pack: true,
                explanations: false));
            var quietFolder = Directory.GetDirectories(quiet).Single();
            var policyOn = Docx(Path.Combine(Directory.GetDirectories(output).Single(path => Path.GetFileName(path).Contains("Testbed", StringComparison.Ordinal)), "01 AI Policy.docx")).Document;
            var policyOff = Docx(Path.Combine(quietFolder, "01 AI Policy.docx")).Document;
            Assert.Contains("Why this applies to you", policyOn, StringComparison.Ordinal);
            Assert.DoesNotContain("Implements:", policyOn, StringComparison.Ordinal);
            Assert.Contains("These rules follow: EU AI Act Art.", policyOn, StringComparison.Ordinal);
            Assert.DoesNotContain("euaia:", policyOn, StringComparison.Ordinal);
            Assert.DoesNotContain("GPAI Model Provider", policyOn, StringComparison.Ordinal);
            Assert.DoesNotContain("Why this applies to you", policyOff, StringComparison.Ordinal);
            Assert.DoesNotContain("Implements:", policyOff, StringComparison.Ordinal);
            // A rule repeated per AI tool with only the name changed is written once, with an "Applies to:" line.
            Assert.Contains("Applies to: Code Assist, CV Parser, Help Bot, Hire Rank and Mood Monitor.", policyOff, StringComparison.Ordinal);
            Assert.DoesNotContain("in the inventory entry for Hire Rank", policyOff, StringComparison.Ordinal);
            Assert.Contains("Glossary", policyOff, StringComparison.Ordinal);
            var study = Docx(Path.Combine(Directory.GetDirectories(output).Single(path => Path.GetFileName(path).Contains("Testbed", StringComparison.Ordinal)), PackLayout.SpecialistFolder, "policies", "POL-AI-AUP.docx"));
            var clean = Docx(Path.Combine(quietFolder, PackLayout.SpecialistFolder, "policies", "POL-AI-AUP.docx"));
            Assert.Contains("Implements:", study.Document, StringComparison.Ordinal);
            Assert.DoesNotContain("Implements:", clean.Document, StringComparison.Ordinal);
            Assert.DoesNotContain(Path.Combine(output, "c00-testbed"), Directory.GetDirectories(output));

            var calisi = Directory.GetDirectories(output).Single(path => Path.GetFileName(path).Contains("Calisi Hotel", StringComparison.Ordinal));
            var calisiPolicy = Docx(Path.Combine(calisi, "01 AI Policy.docx")).Document;
            Assert.Contains("Allowed and forbidden uses", calisiPolicy, StringComparison.Ordinal);
            Assert.DoesNotContain("AI Acceptable Use Policy", calisiPolicy, StringComparison.Ordinal);
            Assert.Equal(1, CountOf(calisiPolicy, "Sign-off"));
            Assert.True(CountOf(calisiPolicy, "must issue this policy") <= 2, "issue lines " + CountOf(calisiPolicy, "must issue this policy"));
            var words = WordCount(calisiPolicy);
            Assert.True(words <= 5600, "words " + words);
            Assert.True(CountOf(calisiPolicy, "must issue this policy") <= 2);
        }
    }

    [Fact]
    public void Combined_policy_keeps_the_stricter_rule_and_a_unique_obligation()
    {
        var report = Sample();
        report = report with
        {
            Obligations =
            [
                new StudyObligation { RequirementId = "euaia:art-4", FrameworkId = "euaia", SystemId = "", Temporal = "in_force", Controls = ["PAI-GOV-05"] },
                new StudyObligation { RequirementId = "euaia:art-10", FrameworkId = "euaia", SystemId = "", Temporal = "in_force", Controls = ["PAI-DATA-01"] },
                new StudyObligation { RequirementId = "euaia:art-11", FrameworkId = "euaia", SystemId = "", Temporal = "in_force", Controls = ["PAI-AUD-09"] },
            ],
        };
        using var temp = new TempFolder();
        var directory = temp.Path;
        {
            PackWriter.Write(report, [], directory, explanations: false, MergePolicies(), []);
            var text = Docx(Path.Combine(directory, "01 AI Policy.docx")).Document;
            Assert.Contains("sooner after a serious AI incident", text, StringComparison.Ordinal);
            Assert.DoesNotContain("review this policy at least every twelve months.", text, StringComparison.Ordinal);
            Assert.Contains("keep the data record", text, StringComparison.Ordinal);
            Assert.Contains("issue this procedure", text, StringComparison.Ordinal);
            Assert.Contains("issue this policy", text, StringComparison.Ordinal);
            Assert.Equal(1, CountOf(text, "Sign-off"));
            var outline = AiPolicyOutline.Combine(MergePolicies(), report);
            Assert.Contains(outline.Dropped, item => item.ClauseId == "POL-AI-AUP-090" && item.KeptClauseId == "POL-AI-GOV-090");
            Assert.DoesNotContain(outline.Dropped, item => item.ClauseId == "POL-AI-DATA-090");
            Assert.DoesNotContain(outline.Dropped, item => item.ClauseId == "POL-AI-DEV-090");
        }
    }

    private static IReadOnlyList<AssembledPolicy> MergePolicies() =>
    [
        new AssembledPolicy
        {
            Id = "POL-AI-AUP",
            Title = "AI Acceptable Use Policy",
            Sections =
            [
                new AssembledSection
                {
                    Id = "review",
                    Heading = "Review",
                    Clauses =
                    [
                        new AssembledClause
                        {
                            Id = "POL-AI-AUP-090",
                            Text = "The lead must review this policy at least every twelve months.",
                            Implements = ["PAI-GOV-05"],
                            Sources = ["euaia:art-4"],
                        },
                    ],
                },
                new AssembledSection
                {
                    Id = "document-control",
                    Heading = "Document control",
                    Clauses =
                    [
                        new AssembledClause
                        {
                            Id = "POL-AI-AUP-091",
                            Text = "The lead must issue this policy for Acme as pack peritum-core version 0.1.0, dated 2026-10-01.",
                            Implements = ["PAI-AUD-01"],
                            Sources = ["euaia:art-4"],
                        },
                    ],
                },
            ],
        },
        new AssembledPolicy
        {
            Id = "POL-AI-GOV",
            Title = "AI Governance Charter and Roles",
            Sections =
            [
                new AssembledSection
                {
                    Id = "review",
                    Heading = "Review",
                    Clauses =
                    [
                        new AssembledClause
                        {
                            Id = "POL-AI-GOV-090",
                            Text = "The owner must review this charter at least every twelve months. Review it sooner after a serious AI incident.",
                            Implements = ["PAI-GOV-05"],
                            Sources = ["euaia:art-4"],
                        },
                    ],
                },
            ],
        },
        new AssembledPolicy
        {
            Id = "POL-AI-DATA",
            Title = "AI Data Governance",
            Sections =
            [
                new AssembledSection
                {
                    Id = "fitness",
                    Heading = "Fitness of data",
                    Clauses =
                    [
                        new AssembledClause
                        {
                            Id = "POL-AI-DATA-090",
                            Text = "The lead must keep the data record.",
                            Implements = ["PAI-DATA-01"],
                            Sources = ["euaia:art-10"],
                        },
                    ],
                },
            ],
        },
        new AssembledPolicy
        {
            Id = "POL-AI-DEV",
            Title = "AI Lifecycle and Development",
            Sections =
            [
                new AssembledSection
                {
                    Id = "document-control",
                    Heading = "Document control",
                    Clauses =
                    [
                        new AssembledClause
                        {
                            Id = "POL-AI-DEV-090",
                            Text = "The lead must issue this procedure for Acme as pack peritum-core version 0.1.0, dated 2026-10-01.",
                            Implements = ["PAI-AUD-09"],
                            Sources = ["euaia:art-11"],
                        },
                    ],
                },
            ],
        },
    ];

    private static int CountOf(string xml, string text)
    {
        var count = 0;
        var start = 0;
        while (start < xml.Length)
        {
            var found = xml.IndexOf(text, start, StringComparison.Ordinal);
            if (found < 0)
                break;
            count++;
            start = found + text.Length;
        }

        return count;
    }

    private static int WordCount(string xml)
    {
        var texts = Regex.Matches(xml, "<w:t[^>]*>([^<]*)</w:t>");
        var joined = string.Concat(texts.Select(match => match.Groups[1].Value + " "));
        return joined.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
    }

    private static StudyReport Sample() => new()
    {
        CompanyId = "acme",
        CompanyName = "Acme North",
        Fictional = true,
        AsOf = "2026-10-01",
        PackId = "peritum-core",
        PackVersion = "0.1.0",
        PackHash = new string('a', 64),
        Disclaimer = OutputCopy.Disclaimer,
        AiLiteracyApplies = true,
        LiteracyLine = "Art. 4 AI literacy applies to the organisation.",
        AnyDraft = true,
        Systems =
        [
            new StudySystem
            {
                Id = "bot",
                Name = "Bot",
                Description = "Answers questions.",
                Tier = "limited",
                Confidence = "determined",
                Summary = "People interact with Bot.",
                Transparency = ["art-50-1"],
            },
        ],
        Frameworks =
        [
            new StudyFramework
            {
                Id = "euaia",
                Name = "EU AI Act",
                Result = "mandatory",
                Sentence = "Applies because the organisation is in the EU.",
            },
        ],
        Controls =
        [
            new StudyControlRow
            {
                Id = "PAI-GOV-01",
                Title = "Charter",
                Domain = "governance",
                Objective = "Keep a charter.",
                Status = "gap",
                Evidence = ["EV-GOV-01"],
                Frameworks = ["euaia"],
                Requirements = ["euaia:art-4"],
            },
            new StudyControlRow
            {
                Id = "PAI-OVS-01",
                Title = "Review",
                Domain = "oversight",
                Objective = "A person reviews the output.",
                Status = "none",
            },
        ],
        Evidence = [new StudyEvidenceRow { Id = "EV-GOV-01", Title = "Charter file" }],
        Risks =
        [
            new StudyRiskRow
            {
                RiskId = "RSK-OPS-01",
                Title = "Inventory gap",
                Level = "org",
                EffectiveBand = "High",
                AboveAppetite = true,
                ProposedTreatment = "mitigate",
                Owner = "Ada",
            },
        ],
        Roadmap =
        [
            new StudyRoadmapRow
            {
                Days = 30,
                RiskId = "RSK-OPS-01",
                Title = "Inventory gap",
                Band = "High",
                Score = 12,
                Treatment = "mitigate",
                Owner = "Ada",
            },
        ],
        FirstSteps =
        [
            new StudyRoadmapRow
            {
                Days = 30,
                RiskId = "RSK-OPS-01",
                Title = "Inventory gap",
                Owner = "Ada",
            },
        ],
    };

    private static IReadOnlyList<AssembledPolicy> PlainPolicies() =>
    [
        new AssembledPolicy
        {
            Id = "POL-AI-AUP",
            Title = "AI Acceptable Use Policy",
            OwnerRole = "ai_governance_lead",
            OwnerName = "Ada",
            ReviewCycleMonths = 12,
            Sections =
            [
                new AssembledSection
                {
                    Id = "permitted-use",
                    Heading = "Permitted use",
                    Clauses =
                    [
                        new AssembledClause
                        {
                            Id = "POL-AI-AUP-001",
                            Text = "You must use only listed tools.",
                            Implements = ["PAI-GOV-01"],
                            Sources = ["euaia:art-4"],
                            Status = "draft",
                        },
                    ],
                },
                new AssembledSection
                {
                    Id = "prohibited-use",
                    Heading = "Prohibited use",
                    Clauses =
                    [
                        new AssembledClause
                        {
                            Id = "POL-AI-AUP-002",
                            Text = "You must not hide an AI tool.",
                            Implements = ["PAI-GOV-01"],
                            Sources = ["euaia:art-5-1-a"],
                            Status = "draft",
                        },
                    ],
                },
            ],
        },
    ];

    private static IReadOnlyList<GlossaryTerm> Glossary() =>
    [
        new GlossaryTerm
        {
            Term = "control",
            Definition = "A control is a measure you keep in place.",
            Source = "NIST CSF 2.0",
        },
    ];

    private static int MaxColumns(string documentXml)
    {
        var max = 0;
        foreach (Match match in Regex.Matches(documentXml, "<w:tblGrid>(.*?)</w:tblGrid>", RegexOptions.Singleline))
        {
            var count = Regex.Matches(match.Groups[1].Value, "<w:gridCol\\b").Count;
            if (count > max)
                max = count;
        }

        return max;
    }

    private static (string Styles, string Document, string Footer) Docx(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        var footer = zip.Entries.Single(entry => entry.FullName.StartsWith("word/footer", StringComparison.Ordinal) && entry.FullName.EndsWith(".xml", StringComparison.Ordinal));
        return (Entry(zip, "word/styles.xml"), Entry(zip, "word/document.xml"), ReadEntry(footer));
    }

    private static string XlsxXml(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        var builder = new StringBuilder();
        foreach (var entry in zip.Entries.OrderBy(item => item.FullName, StringComparer.Ordinal))
        {
            if (!entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                continue;
            builder.Append(ReadEntry(entry));
        }

        return builder.ToString();
    }

    private static string Entry(ZipArchive zip, string name)
    {
        var entry = zip.GetEntry(name);
        Assert.NotNull(entry);
        return ReadEntry(entry);
    }

    private static string ReadEntry(ZipArchiveEntry entry)
    {
        using var reader = new StreamReader(entry.Open());
        return reader.ReadToEnd();
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "pack.yaml")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("content/pack.yaml was not found.");
    }
}
