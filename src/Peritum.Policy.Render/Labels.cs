namespace Peritum.Policy.Render;

public static class Labels
{
    public static string Content(string? status) => status switch
    {
        "draft" => "Draft",
        "reviewed" => "Reviewed",
        "approved" => "Approved",
        _ => status ?? "",
    };

    public static string Tier(string? tier) => tier switch
    {
        "prohibited" => "Prohibited",
        "high" => "High-risk",
        "limited" => "Transparency",
        "minimal" => "Minimal",
        "out_of_scope" => "Not applicable",
        _ => tier ?? "",
    };

    public static string Confidence(string? confidence) => confidence switch
    {
        "determined" => "Determined",
        "needs_review" => "Needs review",
        _ => confidence ?? "",
    };

    public static string Applicability(string? result) => result switch
    {
        "mandatory" => "Applies",
        "voluntary" => "Chosen",
        "not_applicable" => "Not applicable",
        "needs_review" => "Needs review",
        _ => result ?? "",
    };

    public static string Control(string? status) => status switch
    {
        "implemented" or "met" => "Met",
        "partial" => "Partial",
        "none" or "gap" => "Gap",
        "needs_review" => "Needs review",
        _ => status ?? "",
    };

    public static string Temporal(string? temporal) => temporal switch
    {
        "in_force" => "In force",
        "upcoming" => "Upcoming",
        _ => temporal ?? "",
    };

    public static string Type(string? type) => type switch
    {
        "law" => "Law",
        "standard" => "Standard",
        "framework" => "Framework",
        "criteria" => "Criteria",
        "principles" => "Principles",
        _ => type ?? "",
    };

    public static string YesNo(bool value) => value ? "yes" : "no";
}
