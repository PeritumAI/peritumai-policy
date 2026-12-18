using System.Globalization;
using System.Text;
using Peritum.Policy.Content.Pipeline;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Content.Tools;

/// <summary>
/// Prints the decision trace for one system, requirement, clause, or risk.
/// A subject matches a trace row when it equals the subject or the rule id.
/// <c>RISK+system</c> also matches rows scored for that system under that risk.
/// A risk id matches rows whose subject is <c>RISK+system</c>.
/// </summary>
public static class ExplainTrace
{
    public static bool Matches(TraceEntry entry, string subject)
    {
        if (subject.Length == 0)
            return false;
        if (string.Equals(entry.Subject, subject, StringComparison.Ordinal) ||
            string.Equals(entry.RuleId, subject, StringComparison.Ordinal))
            return true;

        var plus = subject.IndexOf('+', StringComparison.Ordinal);
        if (plus > 0 && plus < subject.Length - 1)
        {
            var risk = subject[..plus];
            var system = subject[(plus + 1)..];
            return string.Equals(entry.RuleId, risk, StringComparison.Ordinal) &&
                   string.Equals(entry.Subject, system, StringComparison.Ordinal);
        }

        return entry.Subject.StartsWith(subject + "+", StringComparison.Ordinal);
    }

    public static string Format(string subject, IReadOnlyList<TraceEntry> trace, out int matches)
    {
        var found = new List<TraceEntry>();
        foreach (var entry in trace)
        {
            if (Matches(entry, subject))
                found.Add(entry);
        }

        matches = found.Count;
        var builder = new StringBuilder();
        builder.Append("subject: ").Append(subject).AppendLine();
        builder.Append("matches: ").Append(found.Count.ToString(CultureInfo.InvariantCulture)).AppendLine();
        foreach (var entry in found)
        {
            builder.Append(entry.Step).Append(" | ")
                .Append(entry.Subject).Append(" | ")
                .Append(entry.RuleId).Append(" | ")
                .Append(entry.Result).Append(" | ")
                .Append(string.Join(", ", entry.FactsUsed))
                .AppendLine();
        }

        return builder.ToString();
    }

    public static string Run(ContentPack pack, Company company, DateOnly asOf, string subject, out int matches) =>
        Format(subject, StudyPipeline.Run(pack, company, asOf).Trace, out matches);
}
