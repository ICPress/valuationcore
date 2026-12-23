namespace Platform.Valuation;
public sealed class CorporateAction
{
    public long EventId {get;set;}
    public long StockTickerId {get;set;}
    public string EventKey {get;set;}="";
    public DateTime EffectiveDate {get;set;}
    public string EventType {get;set;}="";
    public string OldSymbol {get;set;}="";
    public string? NewSymbol {get;set;}
    public string Description {get;set;}="";
    public double? SplitRatio {get;set;}
    public DateTime CreatedAt {get;set;}
    public string Status {get;set;}="Pending";
}
public sealed class ActionCoverage
{
    public long StockTickerId {get;set;}
    public DateTime RequiredFrom {get;set;}
    public DateTime VisibleFrom {get;set;}
    public DateTime CheckedThrough {get;set;}
    public bool IsComplete {get;set;}
    public string Description {get;set;}="";
}
public sealed class ModelAssignment
{
    public long AssignmentId {get;set;}
    public long? StockTickerId {get;set;}
    public long? PeerGroupId {get;set;}
    public int? GroupId {get;set;}
    public string ModelId {get;set;}="";
    public string Description {get;set;}="";
}
public sealed class ReportRetry
{
    public long ReportId {get;set;}
    public DateTime NextAttemptAt {get;set;}
    public int Attempts {get;set;}
    public string Reason {get;set;}="";
}
public sealed class ReportBasis
{
    public long ReportId {get;set;}
    public double ShareMultiplier {get;set;}=1;
    public string Currency {get;set;}="USD";
    public string Description {get;set;}="";
}
public sealed class ScenarioRequest
{
    public long ReportId {get;set;}
    public Dictionary<string,double> Overrides {get;set;}=[];
}
public sealed class ValuationDashboard
{
    public string DataNotice {get;set;}="";
    public ValuationCalculation Focus {get;set;}=new();
    public ModelDefinition Model {get;set;}=new();
    public List<ValuationCalculation> Peers {get;set;}=[];
    public List<ValuationCalculation> ComparisonPeers {get;set;}=[];
    public string ComparisonPeerPolicy {get;set;}="Up to three peers from the ticker mapping, ranked by sector match and direct relationships.";
    public List<ValuationSnapshot> Periods {get;set;}=[];
    public List<MetricBand> Bands {get;set;}=[];
    public string PeerDescription {get;set;}="";
    public string EngineVersion {get;set;}=new ValuationSnapshot().ModelVersion;
    public List<HealthMetricDefinition> MetricDefinitions {get;set;}=[];
}

public sealed class PeerInput:ValuationInputs { public long SubjectReportId {get;set;} public long PeerStockTickerId {get;set;} }
public sealed class PeerSnapshot:ValuationSnapshot { public long SubjectReportId {get;set;} }
public sealed class PeerRatio:ValuationRatio { public long SubjectReportId {get;set;} public long PeerStockTickerId {get;set;} }

public sealed class PriceCheckpoint {public long StockTickerId {get;set;} public DateTime TradingDate {get;set;} public decimal ClosePrice {get;set;} }
public sealed class PeerEdge {public long StockTickerId {get;set;} public long StockTickerIdPeerId {get;set;} }
public sealed class GroupMembership {public long StockTickerId {get;set;} public int GroupId {get;set;} }
public sealed class PeerMembership {public long StockTickerId {get;set;} public long PeerGroupId {get;set;} }

public sealed class SymbolModelAssignment {public string CountryCode {get;set;}="US";public string TickerSymbol {get;set;}="";public string ModelId {get;set;}="";public string Description {get;set;}="";}
