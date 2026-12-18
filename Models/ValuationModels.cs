namespace Platform.Valuation;

// Financial observations and computations are typed throughout; no serialized model payloads.
public class FinancialValues
{
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public double? ReportedGmvGrowth {get;set;}

    public double? ReportedBorrowingRate {get;set;}
    public double? Revenue { get; set; }
    public double? GrossProfit { get; set; }
    public double? OperatingIncome { get; set; }
    public double? NetIncome { get; set; }
    public double? ConsolidatedNetIncome { get; set; }
    public double? CommonEarnings {get;set;}
    public double? Cfo { get; set; }
    public double? Capex { get; set; }
    public double? TotalCapex {get;set;}
    public double? DepreciationAmortization {get;set;}
    public double? CurrentDebt {get;set;}
    public double? DebtDueYear1 {get;set;}
    public double? DebtDueYear2 {get;set;}
    public double? DebtDueYear3 {get;set;}
    public double? DebtDueYear4 {get;set;}
    public double? DebtDueYear5 {get;set;}
    public double? RestrictedCash {get;set;}

    public double? DebtPrincipalPaid {get;set;}
    public double? DebtIssued {get;set;}
    public double? FinancingInterestPaid {get;set;}
    public double? RemainingPerformanceObligations {get;set;}
    public double? NetRevenueRetention {get;set;}
    public double? CombinedRatio {get;set;}
    public double? CreditLossProvision {get;set;}
    public double? AllInSustainingCost {get;set;}
    public double? Fcf { get; set; }
    public double? Sbc { get; set; }
    public double? InterestExpense { get; set; }
    public double? Ebitda { get; set; }
    public double? Debt { get; set; }
    public double? Cash { get; set; }
    public double? Assets { get; set; }
    public double? Liabilities { get; set; }
    public double? Equity { get; set; }
    public double? CommonEquity { get; set; }
    public double? CommonBookPerShare { get; set; }
    public double? TangibleBookPerShare { get; set; }
    public double? TangibleCommonEquity { get; set; }
    public double? ProductionOunces { get; set; }
    public double? PreferredEquity { get; set; }
    public double? PreferredDividends { get; set; }
    public double? IntangibleAmortization { get; set; }
    public double? AcquiredIprd { get; set; }
    public double? TransactionMargin { get; set; }
    public double? TransactionOverheadExSbc { get; set; }
    public double? RateBase { get; set; }
    public double? AllowedRoe { get; set; }
    public double? RegulatedEquityRatio { get; set; }
    public double? ResourceNav { get; set; }
    public double? TotalEquity { get; set; }
    public double? NoncontrollingInterest { get; set; }
    public double? Nav { get; set; }
    public double? NavPerShare { get; set; }
    public double? Ffo { get; set; }
    public double? Affo { get; set; }
    public double? Nii { get; set; }
    public double? NetInterestIncome { get; set; }
    public double? GrossInterestIncome { get; set; }
    public double? FundingExpense { get; set; }
    public double? NonFundingOperatingCost { get; set; }
    public double? EarningAssets { get; set; }
    public double? LoanAssets { get; set; }
    public double? BasicShares { get; set; }
    public double? DilutedShares { get; set; }
    public double? EndShares { get; set; }
    public double? Shares { get; set; }
    public double? Gmv { get; set; }
    public double? PaymentVolume { get; set; }
    public double? Arr { get; set; }
    public double? ActiveCustomers { get; set; }
    public double? TaxExpense { get; set; }
    public double? PretaxIncome { get; set; }
    public double? ReportedGrowth { get; set; }
    // Supplemental filing facts feed persisted health ratios; they are not scenario/model inputs.
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? Inventory {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? InventoryDaysReported {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? AverageInventory {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? CostOfRevenue {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? ResearchAndDevelopment {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? Rotce {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? NetInterestMargin {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? Cet1Ratio {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? EfficiencyRatio {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? Tier1Ratio {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? LoanDepositRatio {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? NetChargeOffRatio {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? ReturnOnAssets {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? PassengerLoadFactor {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? RevenuePerAsm {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? CostPerAsm {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? PassengerYield {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? AvailableSeatMiles {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? RevenuePassengerMiles {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? HotelRevpar {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? HotelAdr {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? HotelOccupancy {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? OilProductionDaily {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? OilCostPerBoe {get;set;}
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, System.Text.Json.Serialization.JsonIgnore]
    public double? StandardizedReserveValue {get;set;}
    public FinancialValues Copy() => (FinancialValues)MemberwiseClone();
}
public sealed class FinancialReport
{
    public long ReportId { get; set; }
    public long StockTickerId { get; set; }
    public string PeriodType { get; set; } = "";
    public string FormType { get; set; } = "";
    public string AccessionNumber { get; set; } = "";
    public DateTime PeriodStartDate { get; set; }
    public DateTime PeriodEndDate { get; set; }
    public DateTime FiledDate { get; set; }
    public int FiscalYear { get; set; }
    public int? FiscalQuarter { get; set; }
}
public sealed class FinancialObservation
{
    public long ReportId { get; set; }
    public string SourceKind { get; set; } = "";
    public string Key { get; set; } = "";
    public string Unit { get; set; } = "";
    public double Value { get; set; }
    public DateTime? Start { get; set; }
    public DateTime? End { get; set; }
    public string Status { get; set; } = "";
}
public sealed class MetricAlias
{
    public string FieldKey { get; set; } = "";
    public string SourceKind { get; set; } = "";
    public string AliasKey { get; set; } = "";
    public string UnitCode { get; set; } = "USD";
    public string ContextKind { get; set; } = "flow";
    public int Priority { get; set; }
    public double Multiplier { get; set; } = 1;
    public string Description { get; set; } = "";
}
public sealed class ReportFinancials
{
    public double? OpeningDebt {get;set;}
    public DateTime? OpeningDebtDate {get;set;}
    public DateTime? ShareObservationDate {get;set;}
    public long? ShareSourceReportId {get;set;}
    public string ShareSource {get;set;}="";
    public FinancialReport Report { get; set; } = new();
    public FinancialValues Values { get; set; } = new();
    public string Currency { get; set; } = "";
    public List<ValuationIssue> Issues { get; set; } = [];
    public List<CurrencyConversion> Conversions {get;set;}=[];
}
public class ValuationInputs : FinancialValues
{
    public string ReportingCurrency {get;set;}="USD";
    public bool ListedShareBasisVerified {get;set;}=true;
    [System.ComponentModel.DataAnnotations.Schema.NotMapped,System.Text.Json.Serialization.JsonIgnore]
    public List<CurrencyConversion> FxConversions {get;set;}=[];
    [System.ComponentModel.DataAnnotations.Schema.NotMapped,System.Text.Json.Serialization.JsonIgnore]
    public List<ValuationIssue> ResolutionIssues {get;set;}=[];
    public long ReportId { get; set; }
    public bool CapitalCoverageVerified {get;set;}=true;
    public string CapitalBasis {get;set;}="";
    public double? TtmCfo {get;set;}
    public double? TtmCapex {get;set;}
    public double? TtmFcf {get;set;}
    public double? LatestQuarterFcf {get;set;}
    public double? LatestQuarterCapex {get;set;}
    public double? HistoricalUnitMargin {get;set;}
    public double? HistoricalCfoMargin {get;set;}
    public double? HistoricalCapexMargin {get;set;}
    public double? DebtPaydownYears {get;set;}
    public double? TargetNetDebtEbitda {get;set;}
    public double? DebtRefinanceFraction {get;set;}
    public double? AssumedDebtRate {get;set;}
    public double? ReportedDebtRate {get;set;}
    public double? DebtCostRate {get;set;}
    public double? FundingCostCarry {get;set;}
    public long? FundingCostCarrySourceReportId {get;set;}
    public double? FundingCostCarryPeriodDays {get;set;}
    public string DebtRateMethod {get;set;}="";
    public long? DebtRateSourceReportId {get;set;}
    public DateTime? DebtRatePeriodStart {get;set;}
    public DateTime? DebtRatePeriodEnd {get;set;}
    public int DebtRatePeriodCount {get;set;}
    public double? DebtRateInterest {get;set;}
    public double? DebtRateExposure {get;set;}
    public double? FundingInterestReference {get;set;}
    public long? DebtSourceReportId {get;set;}
    public DateTime? DebtObservationDate {get;set;}
    public long? HealthTransactionReportId {get;set;}
    public DateTime? HealthTransactionPeriodEnd {get;set;}
    public double? GrowthCapexFadeYears {get;set;}
    public double? MaintenanceCapexFloor {get;set;}
    public double? DebtRepaymentFraction {get;set;}
    public double? UnitActivityGrowth {get;set;}
    public double? UnitMarginRecoveryCap {get;set;}
    public double? HealthTransactionMargin {get;set;}
    public double? HealthGmv {get;set;}
    public double? HealthRevenue {get;set;}
    public string PeerClass { get; set; } = "";
    public string BookBasis { get; set; } = "";
    public long? ShareSourceReportId { get; set; }
    public DateTime? ShareObservationDate { get; set; }
    public string ShareSource { get; set; } = "";
    public double? HistoricalOwnerCashMargin { get; set; }
    public double? HistoricalFranchiseMargin { get; set; }
    public double? ProfitabilityRecoveryRatio { get; set; }
    public double? MaximumMarginRecovery { get; set; }
    public double? CashConversionCap { get; set; }
    public double? RAndDNormalizationYears { get; set; }
    public double? ReplacementAmortizationRatio { get; set; }
    public double? ResourceRunoffRate { get; set; }
    public double Rf { get; set; }
    public double Rp { get; set; }
    public double? RevenueGrowth { get; set; }
    public double? ObservedActivityGrowth { get; set; }
    public double? ObservedRevenueGrowth { get; set; }
    public double? HistoricalCashMargin {get;set;}
    public double? LatestGrowth { get; set; }
    public double? GrowthMomentum { get; set; }
    public double? LatestGrowthWeight { get; set; }
    public double? GrowthCapture { get; set; }
    public double? GrowthPersistenceYears { get; set; }
    public double? GrowthFadeYears { get; set; }
    public double? MarginPersistenceYears { get; set; }
    public double? MarginFadeYears { get; set; }
    public double? GrowthAccelerationResponse { get; set; }
    public double? GrowthDecelerationResponse { get; set; }
    public double? GrowthDurationSensitivity { get; set; }
    public double GrowthSlowdown { get; set; }
    public double ForwardDilution { get; set; }
    public double BookGrowth { get; set; }
    public double BookVolatility { get; set; }
    public double Quality { get; set; } = 1;
    public double TaxRate { get; set; }
    public double? UnitVolume { get; set; }
    public double? UnitRevenue { get; set; }
    public double? UnitIncome { get; set; }
    public double? UnitFcf { get; set; }
    public double? UnitSbc { get; set; }
    public string UnitKey { get; set; } = "revenue_dollar";
    public string IncomeSource { get; set; } = "";
    public string FundingSource { get; set; } = "";
    public string GrowthSource { get; set; } = "";
    public double? HistoricalMargin { get; set; }
    public double? HistoricalRoe { get; set; }
    public double? MarketPrice { get; set; }
    public DateTime? MarketDate { get; set; }
    public long? AnnualAnchorReportId { get; set; }
    public DateTime? AnnualAnchorEnd { get; set; }
    public long? UnitReportId { get; set; }
    public DateTime? UnitPeriodEnd { get; set; }
    public int QuartersUsed { get; set; }
    public int GrowthChangeCount { get; set; }
    public bool CurrentReportComplete {get;set;}=true;
}
public sealed class TickerIdentity
{
    public long StockTickerId { get; set; }
    public string TickerSymbol { get; set; } = "";
    public string ExchangeCode { get; set; } = "";
    public string CountryCode { get; set; } = "";
    public string EntityName { get; set; } = "";
    public bool HasSecFilings { get; set; }
    public int? GroupId { get; set; }
    public string GroupName { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public bool IsArchived { get; set; }
    public bool IsDelisting { get; set; }
    public bool IsRename { get; set; }
    public bool IsMerger { get; set; }
    public string? Redirect { get; set; }
    public string? SuccessorName { get; set; }
    public DateTime? ArchivedAt { get; set; }
    public DateTime? EffectiveDate { get; set; }
    public DateTime? TerminalEventDate { get; set; }
    public DateTime? OldestReportStart { get; set; }
}
public class ModelDefinition
{
    public bool GrowthCeilingEnabled {get;set;}=true;
    public double DebtRateMaximumBalanceChange {get;set;}=.5;
    public double DebtRateMaximumEstimatedYield {get;set;}=.5;
    public double DebtRateMinimumDebtAssetShare {get;set;}=.01;
    public int DebtRateMaximumAgeDays {get;set;}=140;
    public double GrowthCapexFadeYears {get;set;}=5;
    public double MaintenanceCapexFloor {get;set;}=.65;
    public double DebtRepaymentFraction {get;set;}=.25;
    public double UnitMarginRecoveryCap {get;set;}=.005;
    public string FundingTreatment {get;set;}="levered_cash";
    public bool RequireBroadCapex {get;set;}
    public double DebtPaydownYears {get;set;}=5;
    public double TargetNetDebtEbitda {get;set;}=2;
    public double DebtRefinanceFraction {get;set;}=.9;
    public string PeerClass {get;set;}="";
    public double MaximumMarginRecovery {get;set;}=.05;
    public double CashConversionCap {get;set;}
    public double MissingFundingPremium {get;set;}=.005;
    public double RAndDNormalizationYears {get;set;}=5;
    public double ReplacementAmortizationRatio {get;set;}=.5;
    public double ResourceRunoffRate {get;set;}=.05;
    public bool RequireCommonEquity {get;set;}
    public bool UseHistoricalMargins {get;set;}
    public double RecentWeightLatest { get; set; } = 1;
    public double RecentWeightPrevious { get; set; } = 1;
    public double RecentWeightOldest { get; set; } = 1;
    public double ResponsiveGrowthCapture { get; set; } = .75;
    public double GrowthPersistenceYears { get; set; } = 2;
    public double MarginPersistenceYears { get; set; } = 2;
    public double MarginFadeYears { get; set; } = 6;
    public double GrowthAccelerationResponse { get; set; } = .25;
    public double GrowthDecelerationResponse { get; set; } = .75;
    public string GrowthMethod { get; set; } = "reported_then_trend";
    public string ModelId { get; set; } = "";
    public string Name { get; set; } = "";
    public string BaseModelCode { get; set; } = "cash_dcf";
    public string UnitModelCode { get; set; } = "operating_unit";
    public string PreferredUnit { get; set; } = "revenue_dollar";
    public bool IsFinancial { get; set; }
    public double AnnualWeight { get; set; } = .5;
    public double PeerWeight { get; set; } = .5;
    public int ForecastYears { get; set; } = 10;
    public double GrowthCap { get; set; } = .2;
    public double GrowthFloor { get; set; } = -.2;
    public double TerminalGrowth { get; set; } = .025;
    public double GrowthFadeYears { get; set; } = 5;
    public double SlowdownSensitivity { get; set; } = 2;
    public double TerminalMarginCap { get; set; } = .25;
    public double TerminalMarginFloor { get; set; } = 0;
    public double TerminalRoeCap { get; set; } = .15;
    public double TerminalRoeFloor { get; set; } = .05;
    public double AssumedTaxRate { get; set; } = .21;
    public double AssumedDebtRate { get; set; } = .06;
    public double AssumedOperatingCostRatio { get; set; } = .15;
    public double SectorRiskPremium { get; set; }
    public double LeveragePremiumPerTurn { get; set; } = .005;
    public double MaximumLeveragePremium { get; set; } = .04;
    public double DebtCostPremiumWeight { get; set; } = .25;
    public double DebtCostReferenceRate { get; set; } = .06;
    public double AssetHaircut { get; set; }
    public double BookVolatilityWeight { get; set; } = .25;
    public double BookGrowthCap { get; set; } = .1;
    public double FutureSbcReserveYears { get; set; } = 1;
    public double BookRealisationYears { get; set; } = 1;
    public int MinimumPeers { get; set; } = 2;
    public bool AllowRevenueFallback { get; set; } = true;
    public string Description { get; set; } = "";
    public string BaseDescription { get; set; } = "";
    public string UnitDescription { get; set; } = "";
    public string BaseFormula { get; set; } = "";
    public string UnitFormula { get; set; } = "";
    public DateTime UpdatedAt { get; set; }
}
public sealed class RuntimeConfiguration
{
    public bool FxEnabled {get;set;}=true;
    public string FxDailyUrl {get;set;}="https://www.ecb.europa.eu/stats/eurofxref/eurofxref-daily.xml";
    public string FxHistoryUrl {get;set;}="https://www.ecb.europa.eu/stats/eurofxref/eurofxref-hist.xml";
    public string FxRecentUrl {get;set;}="https://www.ecb.europa.eu/stats/eurofxref/eurofxref-hist-90d.xml";
    public int FxRefreshSeconds {get;set;}=21600;
    public int FxMaximumGapDays {get;set;}=7;
    public DateTime? FxLastRefreshAt {get;set;}
    public DateTime? FxHistoryLoadedAt {get;set;}
    public string FxLastStatus {get;set;}="Not loaded";
    public int Id { get; set; } = 1;
    public long LatestProcessedReportId { get; set; }
    public string DefinitionFingerprint {get;set;}="";
    public double Treasury20y { get; set; } = .0542;
    public DateTime TreasuryDate { get; set; } = new(2026,12,4);
    public double RiskPremium { get; set; } = .02;
    public int ReportBatchSize { get; set; } = 50;
    public int CorporateActionRefreshSeconds { get; set; } = 3600;
    public int PriceRefreshSeconds {get;set;}=900;
    public DateTime? LastPriceScanAt {get;set;}
    public int NoReportHistoryDays { get; set; } = 365;
    public bool RequireCompleteActionHistory { get; set; }
    public DateTime? LastActionScanAt { get; set; }
    public DateTime? LastCompletedAt { get; set; }
    public string LastActionStatus { get; set; } = "Never scanned";
}
public sealed class PeerGroup
{
    public long PeerGroupId { get; set; }
    public string Name { get; set; } = "";
    public List<long> MemberIds { get; set; } = [];
}
public sealed class ValuationIssue
{
    public long ReportId { get; set; }
    public string IssueKey { get; set; } = "";
    public string Severity { get; set; } = "Warning";
    public string Description { get; set; } = "";
}
public sealed class ValuationAssumption
{
    public long ReportId { get; set; }
    public string AssumptionKey { get; set; } = "";
    public string Label { get; set; } = "";
    public double? NumericValue { get; set; }
    public string? TextValue { get; set; }
    public string Unit { get; set; } = "number";
    public string Description { get; set; } = "";
    public bool Editable { get; set; }
}
public sealed class AssumptionDefinition
{
    public string AssumptionKey { get; set; } = "";
    public string Label { get; set; } = "";
    public string Unit { get; set; } = "number";
    public string Description { get; set; } = "";
    public bool Editable { get; set; }
}
public class ValuationRatio
{
    public long ReportId { get; set; }
    public string MetricKey { get; set; } = "";
    public double? Value { get; set; }
    public string Unit { get; set; } = "ratio";
    public string Description { get; set; } = "";
    public string? UnavailableReason { get; set; }
}
public sealed class MetricBand
{
    public int GroupId { get; set; }
    public string MetricKey { get; set; } = "";
    public double BadWeak { get; set; }
    public double WeakAverage { get; set; }
    public double AverageGood { get; set; }
    public double GoodExcellent { get; set; }
    public string Preference { get; set; } = "higher";
    public string Description { get; set; } = "";
}
public sealed class ValuationContribution
{
    public string Description { get; set; } = "";
    public long ReportId { get; set; }
    public int Position { get; set; }
    public string Label { get; set; } = "";
    public double Value { get; set; }
}
public sealed class ValuationPeer
{
    public long ReportId { get; set; }
    public long PeerStockTickerId { get; set; }
    public long? PeerReportId { get; set; }
}
public class ValuationSnapshot
{
    public long ReportId { get; set; }
    public long StockTickerId { get; set; }
    public long PeerGroupId { get; set; }
    public string ModelId { get; set; } = "";
    public string ModelVersion { get; set; } = "4.9.3";
    public string AccessionNumber { get; set; } = "";
    public string TickerSymbol { get; set; } = "";
    public string EntityName { get; set; } = "";
    public string CountryCode { get; set; } = "";
    public string ExchangeCode { get; set; } = "";
    public int? GroupId { get; set; }
    public string GroupName { get; set; } = "";
    public string PeriodType { get; set; } = "";
    public int FiscalYear { get; set; }
    public int? FiscalQuarter { get; set; }
    public DateTime PeriodStartDate { get; set; }
    public DateTime PeriodEndDate { get; set; }
    public DateTime FiledDate { get; set; }
    public DateTime CalculatedAt { get; set; }
    public DateTime ShareBasisDate { get; set; }
    public double? BaseValue { get; set; }
    public double? UnitValue { get; set; }
    public double? MidpointValue { get; set; }
    public string BaseStatus { get; set; } = "Not calculated";
    public string UnitStatus { get; set; } = "Not calculated";
    public string OverallStatus { get; set; } = "Pending";
    public string BaseSource { get; set; } = "";
    public string UnitBasis { get; set; } = "";
    public double RequiredReturn { get; set; }
    public double? InitialGrowth { get; set; }
    public double GrowthSlowdown { get; set; }
    public double ForwardDilution { get; set; }
    public double QualityFactor { get; set; }
    public double? MarketPrice { get; set; }
    public DateTime? MarketPriceDate { get; set; }
    public double? MarketCap { get; set; }
    public double? EnterpriseValue { get; set; }
    public bool IsArchived { get; set; }
    public int QuartersUsed { get; set; }
    public int GrowthChangeCount { get; set; }
    public long? AnnualAnchorReportId { get; set; }
    public DateTime? AnnualAnchorEnd { get; set; }
    public long? UnitReportId { get; set; }
    public DateTime? UnitPeriodEnd { get; set; }
    public string ModelDescription { get; set; } = "";
    public string BaseDescription { get; set; } = "";
    public string UnitDescription { get; set; } = "";
    public string BaseFormula { get; set; } = "";
    public string UnitFormula { get; set; } = "";
}
public sealed class ValuationProjection
{
    public long ReportId {get;set;}
    public int Year {get;set;}
    public double Growth {get;set;}
    public double RevenueIndex {get;set;}
    public double MarginWeight {get;set;}
}
public sealed class ValuationCalculation
{
    public ModelDefinition? Definition {get;set;}
    public List<CapitalProjection> CapitalProjections {get;set;}=[];
    public ValuationSnapshot Snapshot { get; set; } = new();
    public ValuationInputs Inputs { get; set; } = new();
    public List<ValuationRatio> Ratios { get; set; } = [];
    public List<ValuationAssumption> Assumptions { get; set; } = [];
    public List<ValuationIssue> Issues { get; set; } = [];
    public List<ValuationContribution> Contributions { get; set; } = [];
    public List<CurrencyConversion> CurrencyConversions {get;set;}=[];
    public List<ValuationProjection> Projections { get; set; } = [];
    public List<ValuationSensitivity> Sensitivities { get; set; } = [];
    public List<ValuationPeer> Peers { get; set; } = [];
    public List<ValuationCalculation> PeerCalculations {get;set;}=[];
}
public sealed class SecurityBasis
{
    public string OhlcCurrency {get;set;}="USD";
    public long StockTickerId { get; set; }
    public double SecuritiesPerCommonShare { get; set; } = 1;
    public double CommonClaimWeight { get; set; } = 1;
    public string Description { get; set; } = "";
}
public sealed class OhlcRow
{
    public long StockDailyOhlcId { get; set; }
    public long StockTickerId { get; set; }
    public DateTime TradingDate { get; set; }
    public decimal OpenPrice { get; set; }
    public decimal HighPrice { get; set; }
    public decimal LowPrice { get; set; }
    public decimal ClosePrice { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class HealthMetricDefinition
{
    public int GroupId {get;set;}
    public string MetricKey {get;set;}="";
    public string Name {get;set;}="";
    public string Category {get;set;}="sector";
    public string Preference {get;set;}="context";
    public string LatexSymbol {get;set;}="";
    public int Priority {get;set;}
}
public sealed class ValuationSensitivity
{
    public long ReportId {get;set;}
    public string MetricKey {get;set;}="";
    public string Label {get;set;}="";
    public double BaselineInput {get;set;}
    public double ScenarioInput {get;set;}
    public double MidpointChange {get;set;}
}

public sealed class ReportModel:ModelDefinition {public long ReportId {get;set;}}
public sealed class CapitalProjection
{
    public double OtherFundingCost {get;set;}
 public long ReportId {get;set;}
 public int Year {get;set;}
 public double Revenue {get;set;}
 public double PreInterestOperatingCash {get;set;}
 public double Capex {get;set;}
 public double Sbc {get;set;}
 public double DebtOpening {get;set;}
 public double Interest {get;set;}
 public double DebtRepayment {get;set;}
 public double DebtClosing {get;set;}
 public double ShareholderCash {get;set;}
 public double DiscountFactor {get;set;}
}
