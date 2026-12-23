namespace Platform.Valuation;

// Public, crawlable default results. Protected scenario inputs remain on the metered route.
public sealed class PublicResearchSnapshot
{
    public string DataNotice { get; set; } = "";
    public PublicResearchCompany Focus { get; set; } = new();
    public List<PublicResearchCompany> Peers { get; set; } = [];
    public List<HealthMetricDefinition> MetricDefinitions { get; set; } = [];
    public string PeerDescription { get; set; } = "";
}
public sealed class PublicResearchCompany
{
    public ValuationSnapshot Snapshot { get; set; } = new();
    public List<ValuationRatio> Ratios { get; set; } = [];
    public List<ValuationIssue> Issues { get; set; } = [];
}
