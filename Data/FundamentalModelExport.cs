using System.Globalization;
using System.Reflection;
using System.Text;
using MySql.Data.MySqlClient;
namespace Platform.Valuation;

// A self-contained, round-trip-precision TSV. Export reads persisted calculations only.
public static class FundamentalModelExport
{
 public static string Cell(object? value)
 {
  var text=value switch {null=>"UNAVAILABLE",double d=>d.ToString("R",CultureInfo.InvariantCulture),DateTime d=>d.ToString("O",CultureInfo.InvariantCulture),bool b=>b?"true":"false",_=>Convert.ToString(value,CultureInfo.InvariantCulture)??""};
  if(text.Length>0&&"=+-@".Contains(text[0])&&!double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out _))text="'"+text;
  return text.IndexOfAny(['\t','\n','\r','"'])>=0?"\""+text.Replace("\"","\"\"")+"\"":text;
 }
 public static async Task<string> Build(MySqlConnection c,long tickerId)
 {
  var repo=new FinancialRepository(c);var ticker=await repo.Ticker(tickerId)??throw new InvalidOperationException("Unknown instrument");
  var reports=(await repo.Reports(tickerId)).Where(r=>r.FiledDate<=DateTime.UtcNow.Date).OrderBy(r=>r.PeriodEndDate).ThenBy(r=>r.FiledDate).ThenBy(r=>r.ReportId).ToList();
  var b=new StringBuilder();b.AppendLine("section\tfiling_report_id\tentity\tentity_report_id\tterm\tsymbol\tvalue\tunit\tdescription");
  void Row(string section,long? filing,string entity,long? source,string term,string symbol,object? value,string unit,string description)=>b.AppendLine(string.Join('\t',new object?[]{section,filing,entity,source,term,symbol,value,unit,description}.Select(Cell)));
  Row("MANIFEST",null,ticker.TickerSymbol,null,"format","","fundamental_model.tsv/v1","","Current calculation engine: "+new ValuationSnapshot().ModelVersion+". Prices are USD per listed share. UNAVAILABLE is not zero. Each filing is separate; peers are the valuation cohort, not presentation replacements.");
  Row("REPRODUCTION",null,ticker.TickerSymbol,null,"instructions","", "Read MODEL fields and INPUT fields for one filing and PEER_INPUT rows for that same filing; instantiate the supplied typed C# classes and call ValuationEngine.Calculate with the filing and share-basis date. Match EXPECTED values before applying overrides.","","Executable source below supplies all branches, caps, taxes, cash/debt schedules, terminal rules and missing-data gates. No online financial data or outside assumptions are required.");
  var assembly=typeof(ValuationEngine).Assembly;
  foreach(var resource in assembly.GetManifestResourceNames().Where(n=>n.StartsWith("ValuationSource.")).Order())
  {
   using var stream=assembly.GetManifestResourceStream(resource)!;using var reader=new StreamReader(stream);var text=await reader.ReadToEndAsync();var number=0;
   foreach(var line in text.Replace("\r","").Split('\n'))Row("EXECUTABLE_SOURCE",null,"engine",null,resource+":"+(++number),"",line,"C#","Exact build source. All rows for a resource, in line order, reconstruct that source file. References are standard .NET; database source classes are unnecessary for valuation replay.");
  }
  var definitions=await SqlStore.Query<AssumptionDefinition>(c,"SELECT * FROM valuation_assumption_definition");
  var aliases=await SqlStore.Query<MetricAlias>(c,"SELECT * FROM valuation_metric_alias ORDER BY priority");
  var calculations=new List<(FinancialReport report,ValuationCalculation? value)>();
  foreach(var report in reports)
  {
   var value=await new ValuationStore(c).Load(report.ReportId);calculations.Add((report,value));
   Row("FILING_BEGIN",report.ReportId,ticker.TickerSymbol,report.ReportId,"filing","",report.FormType,"",$"Period {report.PeriodStartDate:yyyy-MM-dd} to {report.PeriodEndDate:yyyy-MM-dd}; filed {report.FiledDate:yyyy-MM-dd}; fiscal {report.FiscalYear} Q{report.FiscalQuarter}; {report.PeriodType}");
   foreach(var p in typeof(FinancialReport).GetProperties())Row("REPORT",report.ReportId,ticker.TickerSymbol,report.ReportId,p.Name,"",p.GetValue(report),"",Term(p.Name));
   if(value?.Definition is null||value.Snapshot.ModelVersion!=new ValuationSnapshot().ModelVersion)
   {Row("STATUS",report.ReportId,ticker.TickerSymbol,report.ReportId,"unprocessed","", "No reproducible current-version model snapshot is available yet","","Wait for the eventplatform historical recalculation queue. An old cached result is not combined with current assumptions.");continue;}
   var model=value.Definition;
   Row("MODEL_BASE",report.ReportId,ticker.TickerSymbol,report.ReportId,"equation","V_B",value.Snapshot.BaseFormula,"USD/share",value.Snapshot.BaseDescription);
   Row("MODEL_UNIT",report.ReportId,ticker.TickerSymbol,report.ReportId,"equation","V_U",value.Snapshot.UnitFormula,"USD/share",value.Snapshot.UnitDescription);
   foreach(var p in typeof(ModelDefinition).GetProperties())Row("MODEL",report.ReportId,ticker.TickerSymbol,report.ReportId,p.Name,"",p.GetValue(model),"model coefficient",Term(p.Name));
   void Inputs(string section,string entity,long id,ValuationInputs x)
   {
    foreach(var p in typeof(ValuationInputs).GetProperties().Where(p=>!Attribute.IsDefined(p,typeof(System.ComponentModel.DataAnnotations.Schema.NotMappedAttribute))))
    {
     var key=char.ToLowerInvariant(p.Name[0])+p.Name[1..];var def=definitions.FirstOrDefault(d=>d.AssumptionKey==key);
     Row(section,report.ReportId,entity,id,p.Name,Symbol(p.Name),p.GetValue(x),def?.Unit??Unit(p.Name),def?.Description??aliases.FirstOrDefault(a=>a.FieldKey==p.Name)?.Description??Term(p.Name));
    }
   }
   Inputs("INPUT",ticker.TickerSymbol,report.ReportId,value.Inputs);
   var peerInputs=await SqlStore.Query<PeerInput>(c,"SELECT * FROM ticker_valuation_peer_input WHERE subject_report_id=@id ORDER BY peer_stock_ticker_id",null,("@id",report.ReportId));
   var allowed=value.Peers.Select(p=>p.PeerStockTickerId).Where(id=>id!=tickerId).ToHashSet();
   foreach(var peer in peerInputs.Where(p=>allowed.Contains(p.PeerStockTickerId))){var identity=await repo.Ticker(peer.PeerStockTickerId);Inputs("PEER_INPUT",identity?.TickerSymbol??peer.PeerStockTickerId.ToString(),peer.ReportId,peer);}
   foreach(var p in typeof(ValuationSnapshot).GetProperties())Row("EXPECTED",report.ReportId,ticker.TickerSymbol,report.ReportId,p.Name,Symbol(p.Name),p.GetValue(value.Snapshot),Unit(p.Name),Term(p.Name));
   foreach(var year in value.CapitalProjections)foreach(var p in typeof(CapitalProjection).GetProperties())Row("CAPITAL_YEAR_"+year.Year,report.ReportId,ticker.TickerSymbol,report.ReportId,p.Name,Symbol(p.Name),p.GetValue(year),Unit(p.Name),Term(p.Name));
   foreach(var issue in value.Issues)Row("ISSUE",report.ReportId,ticker.TickerSymbol,report.ReportId,issue.IssueKey,"",issue.Severity,"",issue.Description);
  }
  // Final sections intentionally repeat every term value per filing, followed by user-facing assumptions.
  foreach(var (report,value) in calculations)
  {
   Row("ASSUMPTIONS_BEGIN",report.ReportId,ticker.TickerSymbol,report.ReportId,"filing_assumptions","",report.PeriodEndDate,"date","Separate assumptions for this SEC filing; defaults are frozen with the calculation, not read from today's model table.");
   if(value?.Definition is null||value.Snapshot.ModelVersion!=new ValuationSnapshot().ModelVersion)continue;
   foreach(var p in typeof(ModelDefinition).GetProperties())Row("ASSUMPTION_MODEL",report.ReportId,ticker.TickerSymbol,report.ReportId,p.Name,"",p.GetValue(value.Definition),"",Term(p.Name));
   foreach(var p in typeof(ValuationInputs).GetProperties().Where(p=>!Attribute.IsDefined(p,typeof(System.ComponentModel.DataAnnotations.Schema.NotMappedAttribute))))Row("ASSUMPTION_INPUT",report.ReportId,ticker.TickerSymbol,report.ReportId,p.Name,Symbol(p.Name),p.GetValue(value.Inputs),Unit(p.Name),Term(p.Name));
   foreach(var a in value.Assumptions)Row("ASSUMPTION",report.ReportId,ticker.TickerSymbol,report.ReportId,a.AssumptionKey,Symbol(char.ToUpperInvariant(a.AssumptionKey[0])+a.AssumptionKey[1..]),(object?)a.NumericValue??a.TextValue,a.Unit,a.Description+" Editable="+a.Editable);
  }
  return b.ToString();
 }
 static string Unit(string name)=>name=="DebtRateInterest"?"USD":name=="DebtRateExposure"?"USD-years":name=="DebtRatePeriodCount"?"count":name.EndsWith("ReportId")?"report ID":name.EndsWith("PeriodStart")||name.EndsWith("PeriodEnd")?"date":name.Contains("Date")||name.EndsWith("At")?"date":name.Contains("Margin")||name.Contains("Growth")||name.Contains("Rate")||name is "Rf" or "Rp" or "TaxRate" or "ForwardDilution"?"decimal ratio":name.Contains("Shares")?"shares":name.Contains("Value")?"USD/share":"see definition/source";
 static string Symbol(string name)=>name switch {"Cfo"=>"CFO","Capex"=>"CapEx","Sbc"=>"SBC","Debt"=>"D","Cash"=>"C","InterestExpense"=>"I_H","Revenue"=>"R","Shares"=>"S","NetIncome"=>"NI","TaxRate"=>"tau","ForwardDilution"=>"d","DebtCostRate"=>"k_d","ReportedDebtRate"=>"k_d^{obs}","Rf"=>"r_f","Rp"=>"p","AssumedDebtRate"=>"k_d","DebtPaydownYears"=>"T_D","TargetNetDebtEbitda"=>"L_D","DebtRefinanceFraction"=>"r_D","RequiredReturn"=>"k","PreInterestOperatingCash"=>"C_t^{preI}","DebtRepayment"=>"P_t","DebtOpening"=>"D_{t-1}","DebtClosing"=>"D_t","ShareholderCash"=>"C_t^{owner}","BaseValue"=>"V_B","UnitValue"=>"V_U","MidpointValue"=>"(V_B+V_U)/2",_=>name};
 static string Term(string name)=>Descriptions.GetValueOrDefault(name,"Typed "+name+" observation or configuration. Its exact use, units and missing-data guards are specified in the complete executable source above; null remains UNAVAILABLE.");
 static readonly Dictionary<string,string> Descriptions=new(){
 ["GrowthCapexFadeYears"]="Years over which elevated growth capex fades from the initial amount. First-year growth spend is fully charged; maintenance continues with revenue and in terminal cash.",
 ["MaintenanceCapexFloor"]="Minimum share of current capex treated as maintenance; the larger of this floor and reported D&A, capped at current capex. Remaining growth spend fades nominally and can be outgrown by revenue.",
 ["DebtRepaymentFraction"]="Fraction of excess net debt voluntarily paid down over DebtPaydownYears. Other debt is refinanced and keeps paying interest; reported current maturities use the separate refinancing fraction.",
 ["DebtSourceReportId"]="SEC report supplying the last known debt balance, including an explicit zero; never a future filing.",
 ["DebtObservationDate"]="Period-end of the debt observation. A missing current balance can use the latest known balance for at most 370 days, with an explicit stale-basis issue.",
 ["HealthTransactionReportId"]="Report supplying transaction margin and GMV for exactly the same reporting period.",
 ["HealthTransactionPeriodEnd"]="Period-end of the matched transaction-margin and GMV observations; may be earlier than the selected valuation filing.",
 ["UnitActivityGrowth"]="Separately observed GMV growth. Missing GMV growth means a flat volume assumption, not revenue growth relabelled as transaction growth.",
 ["UnitMarginRecoveryCap"]="Maximum upward recovery in earnings per GMV dollar, in decimal margin points; distinct from the earnings/revenue base margin cap.",
 ["BaseModelCode"]="Primary algorithm branch; all branch equations and missing-data gates are included in executable source.",
 ["UnitModelCode"]="Secondary algorithm branch; revenue-dollar, transaction, capital or book-growth basis as explicitly labelled.",
 ["PreferredUnit"]="Preferred reported activity denominator; a revenue-dollar fallback is explicit and is not inferred physical transaction volume.",
 ["IsFinancial"]="Whether funding liabilities belong to financial intermediation rather than industrial leverage; affects risk/quality interpretation.",
 ["AnnualWeight"]="Weight of a compatible annual anchor when multiple-quarter levels/growth also exist; a single quarter is never multiplied by four.",
 ["RecentWeightLatest"]="Weight of the newest available quarter among up to three recent-quarter observations.",
 ["RecentWeightPrevious"]="Weight of the second newest quarter in recent signal normalization.",
 ["RecentWeightOldest"]="Weight of the third recent quarter in recent signal normalization.",
 ["GrowthCap"]="Upper bound only for non-responsive growth profiles; semiconductor-responsive growth is deliberately uncapped.",
 ["GrowthFloor"]="Lower growth bound to keep forecast activity in its declared domain.",
 ["SlowdownSensitivity"]="How observed slowdown shortens the growth fade/hold; see the exponential and rational duration functions in source.",
 ["TerminalMarginFloor"]="Configured lower bound; a negative own-company margin is not automatically forced to break even.",
 ["TerminalMarginCap"]="Upper terminal profitability bound on the model's compatible margin definition.",
 ["TerminalRoeFloor"]="Lower common-capital return bound, preserving observed losses where more negative.",
 ["TerminalRoeCap"]="Upper common-capital return bound; common and tangible-common denominators are matched.",
 ["AssumedTaxRate"]="Fallback tax assumption when compatible positive pretax income and reported tax do not establish an effective rate.",
 ["AssumedOperatingCostRatio"]="Explicit non-funding operating-cost assumption for financial net-interest proxies when a separate reported cost is missing.",
 ["LeveragePremiumPerTurn"]="Required-return addition per net-debt/EBITDA turn above two, bounded by MaximumLeveragePremium.",
 ["MaximumLeveragePremium"]="Maximum required-return addition from industrial net leverage.",
 ["DebtCostPremiumWeight"]="Weight on the excess of reported debt cost above DebtCostReferenceRate; distinct from charging interest in cash.",
 ["DebtCostReferenceRate"]="Financing-rate reference above which a separate funding-risk premium is applied.",
 ["AssetHaircut"]="Configured reserve against common net-asset value; market capitalization is not used.",
 ["BookVolatilityWeight"]="Haircut increment per unit of observed book-value-change volatility.",
 ["BookGrowthCap"]="Absolute cap on the observed common-book growth rate used by book models.",
 ["FutureSbcReserveYears"]="Years of explicit annual SBC reserved against a common net-asset claim.",
 ["BookRealisationYears"]="Horizon to realization/discounting of the net-asset claim; also governs explicit liquidity carry reserves.",
 ["MinimumPeers"]="Minimum compatible peer observations needed for a profitability benchmark; otherwise own history is used.",
 ["AllowRevenueFallback"]="Permits an explicitly labelled revenue-dollar unit only when the preferred reported activity is absent.",
 ["UseHistoricalMargins"]="Uses compatible own historical margin anchors rather than automatically perpetuating the latest margin.",
 ["ResponsiveGrowthCapture"]="Power c applied to 1 plus the semiconductor growth signal, after acceleration/slowdown response.",
 ["GrowthAccelerationResponse"]="Coefficient on positive latest-versus-previous growth momentum.",
 ["GrowthDecelerationResponse"]="Coefficient on negative growth momentum; larger values reduce the starting growth more during slowdown.",
 ["RAndDNormalizationYears"]="Years over which observed acquired R&D is charged in normalized franchise earnings; recurring R&D remains expensed.",
 ["ReplacementAmortizationRatio"]="Share of reported acquired-intangible amortization retained as a recurring replacement cost.",
 ["ResourceRunoffRate"]="Annual activity runoff assumption for royalty/resource cash; not a reported production-growth figure.",
 ["CashConversionCap"]="Maximum sustainable cash relative to normalized positive common earnings for configured airline and managed-care models. Negative post-capex/funding cash is never raised to earnings.",
 ["RequireCommonEquity"]="Requires a verified common or tangible-common claim rather than preferred-inclusive total book.",
 ["PeerClass"]="Configured business classification. Numerical peers come from the selected main instrument in stock_ticker_peer.",
 ["MissingFundingPremium"]="Additional configured uncertainty premium when industrial leverage observations are incomplete.",
 ["ReportedDebtRate"]="Observed matched-period yield or an issuer-reported weighted borrowing rate. It is never normalized annual P&L interest divided by current-quarter debt. Missing exposure remains UNAVAILABLE.",
 ["FundingCostCarry"]="Annual-equivalent gross funding expense retained separately when no reliable debt yield exists. Positive recent funding expense above the configured debt-rate charge is NOT silently removed. It scales with activity and can be changed explicitly as a scenario assumption.",
 ["FundingCostCarrySourceReportId"]="Report providing the recent funding expense used for the conservative carry assumption; not a new reported annual financial observation.",
 ["FundingCostCarryPeriodDays"]="Actual reported days used to express the funding-expense observation on an annual-equivalent basis; operating revenue and earnings are not extrapolated from one quarter.",
 ["OtherFundingCost"]="Forecast residual funding cost F_t retained separately from borrowing interest I_t. Both are charged after tax once.",
 ["DebtRateMinimumDebtAssetShare"]="Reliability threshold for a high exposure-based yield on immaterial residual debt. It prevents ancillary financing fees on a tiny residual balance from being treated as company-wide borrowing cost. Explicit issuer-weighted rates are unaffected.",
 ["DebtCostRate"]="Annual forward funding-rate assumption: starts at the matched/reported yield when available, otherwise configured debt cost. What-if changes do not restate historical interest or CFO.",
 ["DebtRateMethod"]="Selected debt-rate source and scope/coverage guard. A configured fallback is explicitly labelled and is not an observed financial fact.",
 ["DebtRateSourceReportId"]="Latest report contributing to the selected observed debt rate, as-of the selected filing.",
 ["DebtRatePeriodStart"]="Beginning of the interest/exposure window; all observations were available by the selected filing.",
 ["DebtRatePeriodEnd"]="End of the matched interest/exposure window.",
 ["DebtRatePeriodCount"]="Number of consecutive matching quarters (up to three), or one matching annual/issuer-rate observation.",
 ["DebtRateInterest"]="Sum of reported interest flow over the matching non-overlapping debt-rate periods, USD.",
 ["DebtRateExposure"]="Sum of average opening/closing debt multiplied by actual period days / 365.25, in USD-years; observed yield equals matching interest divided by this exposure.",
 ["ReportedBorrowingRate"]="Issuer-reported weighted borrowing yield from a specifically named DB metric; individual instrument coupons are not treated as company-wide weighted debt cost.",
 ["GrowthCeilingEnabled"]="When false, the legacy growth ceiling is disabled; the lower growth guard, finite-value checks and terminal-growth/discount-spread guard remain active.",
 ["DebtRateMaximumEstimatedYield"]="Upper reliability limit for an estimated exposure-based yield, not a cap on issuer-reported borrowing rates. Beyond it, the estimate stays unavailable and the explicit configured fallback is used; transaction fees or mismatched financing scope may be present.",
 ["DebtRateMaximumBalanceChange"]="Maximum opening-to-closing debt change relative to the larger balance allowed for an average-exposure proxy. Larger latest changes require a reported rate or configured fallback.",
 ["DebtRateMaximumAgeDays"]="Maximum age of an observed debt-rate window relative to the selected statement; a regime-changing debt balance prevents reuse of an old rate.",
 ["FundingInterestReference"]="Expensed interest reference used to reconcile observed CFO to before-interest cash. A fallback debt-rate scenario does not change this frozen historical add-back, preventing cancellation or double charging.",
 ["Cfo"]="Annual operating cash after reported operating interest and cash taxes; use the before-interest reconciliation to avoid charging reported interest twice.",
 ["Capex"]="Annual capital spending, including required broad productive-asset spending where the profile demands it. Cash outflow is positive.",
 ["Debt"]="Interest-bearing debt claim. Principal repayments reduce the projected debt balance; debt already netted in common NAV is not subtracted again.",
 ["Cash"]="Cash available to reconcile net debt; market capitalization never enters fundamental value.",
 ["InterestExpense"]="Historical normalized interest expense I_H already present in reported earnings/CFO. It is reconciled before future interest is charged once; it is not divided by current-quarter debt to infer a forward yield.",
 ["DebtPaydownYears"]="Years over which net debt above the configured debt/EBITDA target is repaid from shareholder cash. Repayments are bounded by remaining debt.",
 ["TargetNetDebtEbitda"]="Target net debt / positive annual operating EBITDA. Absent positive EBITDA implies no demonstrated target debt capacity, not free financing.",
 ["DebtRefinanceFraction"]="Assumed fraction of current debt refinanced rather than repaid in year one. The remaining maturity is an explicit shareholder cash use.",
 ["AssumedDebtRate"]="Explicit fallback financing-rate assumption only when a reported debt cost cannot be obtained. Add-back and deduction reconcile at the starting CFO basis.",
 ["FundingTreatment"]="Model family defining debt/capex treatment: levered cash, financial capital, financial NAV, net asset or resource NAV. Common book already includes funding liabilities.",
 ["RequireBroadCapex"]="Requires complete productive-asset/aircraft capital spending. A small PPE component cannot establish that coverage.",
 ["HistoricalCfoMargin"]="Median available historical operating-cash/revenue ratios; scenario deltas also move this terminal normalization anchor.",
 ["HistoricalCapexMargin"]="Median available capex/revenue ratios on the model's required capital basis; distinct from an earnings margin.",
 ["HistoricalUnitMargin"]="Own historical shareholder earnings/activity margin; explicit unit-margin and income scenarios move this anchor consistently.",
 ["CurrentDebt"]="Reported interest-bearing debt due within one year; the unrefinanced share is repaid, not assumed to disappear.",
 ["GrowthPersistenceYears"]="High-growth hold H before fading. For memory H=0: fade starts in the first forecast year.",
 ["MarginPersistenceYears"]="Margin hold H_m. Zero begins margin convergence in the first forecast year.",
 ["GrowthFadeYears"]="Fade duration F, not a waiting period. Semiconductor growth interpolates in log(1+g); slowdown can shorten duration.",
 ["MarginFadeYears"]="Margin convergence duration after the margin hold, independent of growth fading.",
 ["TerminalGrowth"]="Configured ceiling; effective growth cannot exceed the positive initial growth signal or required return less 0.5 percentage points. Missing growth has no growth uplift.",
 ["PeerWeight"]="Fraction of eligible-peer profitability gap closed, subject to maximum upward margin recovery and compatible definitions.",
 ["MaximumMarginRecovery"]="Absolute percentage-point ceiling on upward terminal margin improvement; not a growth rate.",
 ["ForecastYears"]="Number of explicit annual forecast steps before the terminal value.",
 ["SectorRiskPremium"]="Configured risk premium in addition to risk-free return and global equity premium, not a reported financial fact.",
 ["CapitalCoverageVerified"]="Whether required current capital-spending observations are complete. An explicit capex scenario is an assumption and may complete this gate without changing reported data.",
 ["CapitalBasis"]="Description of the required capital-spending scope and the observed coverage.",
 ["TtmFcf"]="Operating cash minus capex for four complete consecutive quarters, or the selected annual report; never a single quarter multiplied by four.",
 ["BaseValue"]="Primary per-listed-share value, or unavailable when its required capital/funding facts are incomplete.",
 ["UnitValue"]="Secondary per-listed-share operating/unit value, which can remain available independently.",
 ["MidpointValue"]="Strict arithmetic midpoint only when both component values and current-report completeness are available. Zero participates; missing never becomes zero."
 };
}
