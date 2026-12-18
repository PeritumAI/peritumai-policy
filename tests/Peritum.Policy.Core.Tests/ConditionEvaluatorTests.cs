using Peritum.Policy.Core.Conditions;
using Peritum.Policy.Core.Facts;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Core.Tests;

public class ConditionEvaluatorTests
{
    [Fact]
    public void Eq_matches_booleans_numbers_and_strings()
    {
        Assert.True(Eval(LeafNode("system.profiling", "eq", true), ("system.profiling", FactValue.Bool(true))).Result);
        Assert.False(Eval(LeafNode("system.profiling", "eq", true), ("system.profiling", FactValue.Bool(false))).Result);
        Assert.True(Eval(LeafNode("org.employees", "eq", 120), ("org.employees", FactValue.Number(120))).Result);
        Assert.False(Eval(LeafNode("org.employees", "eq", 50), ("org.employees", FactValue.Number(120))).Result);
        Assert.True(Eval(LeafNode("system.status", "eq", "production"), ("system.status", FactValue.Text("production"))).Result);
        Assert.False(Eval(LeafNode("system.status", "eq", "retired"), ("system.status", FactValue.Text("production"))).Result);
    }

    [Fact]
    public void Ne_is_the_opposite_of_eq()
    {
        var result = Eval(LeafNode("system.status", "ne", "retired"), ("system.status", FactValue.Text("production")));
        Assert.True(result.Result);
        Assert.Equal(["system.status"], result.FactsUsed);
        Assert.False(Eval(LeafNode("system.status", "ne", "production"), ("system.status", FactValue.Text("production"))).Result);
    }

    [Fact]
    public void In_checks_scalar_membership()
    {
        var node = LeafNode("system.decision_impact", "in", new List<object?> { "significant", "consequential" });
        Assert.True(Eval(node, ("system.decision_impact", FactValue.Text("consequential"))).Result);
        Assert.False(Eval(node, ("system.decision_impact", FactValue.Text("minor"))).Result);
    }

    [Fact]
    public void Contains_checks_list_membership()
    {
        var fact = FactValue.List([FactValue.Text("employment_recruitment"), FactValue.Text("biometrics")]);
        var hit = Eval(LeafNode("system.annex_iii", "contains", "employment_recruitment"), ("system.annex_iii", fact));
        var miss = Eval(LeafNode("system.annex_iii", "contains", "law_enforcement"), ("system.annex_iii", fact));
        Assert.True(hit.Result);
        Assert.False(miss.Result);
        Assert.Equal(["system.annex_iii"], hit.FactsUsed);
        Assert.Equal(["system.annex_iii"], miss.FactsUsed);
    }

    [Fact]
    public void Contains_on_an_empty_list_is_false()
    {
        var result = Eval(LeafNode("system.art5_flags", "contains", "social_scoring"), ("system.art5_flags", FactValue.List([])));
        Assert.False(result.Result);
    }

    [Fact]
    public void Gte_and_lte_include_the_boundary()
    {
        Assert.True(Eval(LeafNode("org.employees", "gte", 120), ("org.employees", FactValue.Number(120))).Result);
        Assert.True(Eval(LeafNode("org.employees", "lte", 120), ("org.employees", FactValue.Number(120))).Result);
        Assert.False(Eval(LeafNode("org.employees", "gte", 121), ("org.employees", FactValue.Number(120))).Result);
        Assert.False(Eval(LeafNode("org.employees", "lte", 119), ("org.employees", FactValue.Number(120))).Result);
    }

    [Fact]
    public void Gte_compares_iso_dates_ordinally()
    {
        var result = Eval(LeafNode("org.as_of", "gte", "2026-01-01"), ("org.as_of", FactValue.Text("2026-10-01")));
        Assert.True(result.Result);
        Assert.False(Eval(LeafNode("org.as_of", "lte", "2026-01-01"), ("org.as_of", FactValue.Text("2026-10-01"))).Result);
    }

    [Fact]
    public void Exists_is_false_when_the_fact_is_missing_and_true_for_a_present_false()
    {
        var missing = Eval(LeafNode("system.vendor", "exists", false), []);
        Assert.True(missing.Result);
        Assert.Equal(["system.vendor"], missing.FactsUsed);

        var presentFalse = Eval(LeafNode("system.profiling", "exists", true), ("system.profiling", FactValue.Bool(false)));
        Assert.True(presentFalse.Result);

        var presentWhenMustNot = Eval(LeafNode("system.vendor", "exists", false), ("system.vendor", FactValue.Text("Acme")));
        Assert.False(presentWhenMustNot.Result);
    }

    [Fact]
    public void Missing_fact_is_an_error_for_comparison_operators()
    {
        var node = LeafNode("org.eu_nexus", "eq", true);
        var error = Assert.Throws<MissingFactException>(() => Eval(node, []));
        Assert.Equal("org.eu_nexus", error.Fact);
    }

    [Fact]
    public void Gte_on_a_non_numeric_string_is_an_error()
    {
        Assert.Throws<ConditionEvaluationException>(() =>
            Eval(LeafNode("system.status", "gte", 1), ("system.status", FactValue.Text("production"))));
    }

    [Fact]
    public void All_any_and_not()
    {
        var both = new AllCondition([LeafNode("a", "eq", true), LeafNode("b", "eq", true)]);
        Assert.True(Eval(both, ("a", FactValue.Bool(true)), ("b", FactValue.Bool(true))).Result);
        Assert.False(Eval(both, ("a", FactValue.Bool(false)), ("b", FactValue.Bool(true))).Result);

        var either = new AnyCondition([LeafNode("a", "eq", true), LeafNode("b", "eq", true)]);
        Assert.True(Eval(either, ("a", FactValue.Bool(false)), ("b", FactValue.Bool(true))).Result);
        Assert.False(Eval(either, ("a", FactValue.Bool(false)), ("b", FactValue.Bool(false))).Result);

        var negated = new NotCondition(LeafNode("system.status", "eq", "retired"));
        var result = Eval(negated, ("system.status", FactValue.Text("production")));
        Assert.True(result.Result);
        Assert.Equal(["system.status"], result.FactsUsed);
    }

    [Fact]
    public void Empty_all_is_true_and_empty_any_is_false()
    {
        Assert.True(Eval(new AllCondition([]), []).Result);
        Assert.False(Eval(new AnyCondition([]), []).Result);
        Assert.Empty(Eval(new TrueCondition(), []).FactsUsed);
    }

    [Fact]
    public void All_stops_before_a_later_missing_fact()
    {
        var node = new AllCondition([
            LeafNode("a", "eq", false),
            LeafNode("b", "eq", true),
        ]);
        var result = Eval(node, ("a", FactValue.Bool(true)));
        Assert.False(result.Result);
        Assert.Equal(["a"], result.FactsUsed);
    }

    [Fact]
    public void Any_stops_after_the_first_match()
    {
        var node = new AnyCondition([
            LeafNode("a", "eq", true),
            LeafNode("b", "eq", true),
        ]);
        var result = Eval(node, ("a", FactValue.Bool(true)));
        Assert.True(result.Result);
        Assert.Equal(["a"], result.FactsUsed);
    }

    [Fact]
    public void Nested_spec_example_records_only_facts_it_reads()
    {
        var node = SpecExample();
        var bag = new FactBag();
        bag.Set("org.eu_nexus", FactValue.Bool(true));
        bag.Set("system.annex_iii", FactValue.List([FactValue.Text("employment_recruitment")]));
        bag.Set("system.decision_impact", FactValue.Text("consequential"));
        bag.Set("system.status", FactValue.Text("production"));

        var result = ConditionEvaluator.Evaluate(node, bag);
        Assert.True(result.Result);
        Assert.Equal(["org.eu_nexus", "system.annex_iii", "system.status"], result.FactsUsed);
    }

    [Fact]
    public void Nested_spec_example_reads_the_second_any_branch_when_the_first_misses()
    {
        var bag = new FactBag();
        bag.Set("org.eu_nexus", FactValue.Bool(true));
        bag.Set("system.annex_iii", FactValue.List([FactValue.Text("biometrics")]));
        bag.Set("system.decision_impact", FactValue.Text("consequential"));
        bag.Set("system.status", FactValue.Text("production"));

        var result = ConditionEvaluator.Evaluate(SpecExample(), bag);
        Assert.True(result.Result);
        Assert.Equal(
            ["org.eu_nexus", "system.annex_iii", "system.decision_impact", "system.status"],
            result.FactsUsed);
    }

    [Fact]
    public void Repeated_facts_are_listed_once_in_read_order()
    {
        var node = new AllCondition([
            LeafNode("org.employees", "gte", 10),
            LeafNode("org.employees", "lte", 500),
        ]);
        var result = Eval(node, ("org.employees", FactValue.Number(120)));
        Assert.True(result.Result);
        Assert.Equal(["org.employees"], result.FactsUsed);
    }

    private static ConditionNode SpecExample() => new AllCondition([
        LeafNode("org.eu_nexus", "eq", true),
        new AnyCondition([
            LeafNode("system.annex_iii", "contains", "employment_recruitment"),
            LeafNode("system.decision_impact", "in", new List<object?> { "consequential" }),
        ]),
        new NotCondition(LeafNode("system.status", "eq", "retired")),
    ]);

    private static ConditionNode LeafNode(string fact, string op, object? value) =>
        ConditionParser.Parse(Leaf(fact, op, value));

    private static Dictionary<string, object?> Leaf(string fact, string op, object? value) =>
        new(StringComparer.Ordinal)
        {
            ["fact"] = fact,
            [op] = value,
        };

    private static EvaluationResult Eval(ConditionNode node, params (string Path, FactValue Value)[] facts)
    {
        var bag = new FactBag();
        foreach (var (path, value) in facts)
            bag.Set(path, value);
        return ConditionEvaluator.Evaluate(node, bag);
    }
}
