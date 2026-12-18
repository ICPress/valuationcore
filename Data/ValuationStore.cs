using MySql.Data.MySqlClient;
namespace Platform.Valuation;
public sealed class ValuationStore(MySqlConnection c)
{
    static TTarget Copy<TSource,TTarget>(TSource source) where TTarget:TSource,new(){var target=new TTarget();foreach(var p in typeof(TSource).GetProperties())p.SetValue(target,p.GetValue(source));return target;}
    public async Task<ValuationCalculation?> Load(long reportId)
    {
        var snapshot=(await SqlStore.Query<ValuationSnapshot>(c,"SELECT * FROM ticker_peer_valuation WHERE report_id=@id",null,("@id",reportId))).FirstOrDefault();
        if(snapshot is null)return null;
        return new(){Definition=(await SqlStore.Query<ReportModel>(c,"SELECT * FROM valuation_report_model WHERE report_id=@id",null,("@id",reportId))).FirstOrDefault(),CapitalProjections=await SqlStore.Query<CapitalProjection>(c,"SELECT * FROM ticker_valuation_capital_projection WHERE report_id=@id ORDER BY year",null,("@id",reportId)),Snapshot=snapshot,Inputs=(await SqlStore.Query<ValuationInputs>(c,"SELECT * FROM ticker_valuation_input WHERE report_id=@id",null,("@id",reportId))).Single(),Ratios=await SqlStore.Query<ValuationRatio>(c,"SELECT * FROM ticker_valuation_ratio WHERE report_id=@id",null,("@id",reportId)),Assumptions=await SqlStore.Query<ValuationAssumption>(c,"SELECT * FROM ticker_valuation_assumption WHERE report_id=@id",null,("@id",reportId)),Issues=await SqlStore.Query<ValuationIssue>(c,"SELECT * FROM ticker_valuation_issue WHERE report_id=@id",null,("@id",reportId)),CurrencyConversions=await SqlStore.Query<CurrencyConversion>(c,"SELECT * FROM ticker_valuation_currency_conversion WHERE report_id=@id ORDER BY source_report_id,field_key",null,("@id",reportId)),Projections=await SqlStore.Query<ValuationProjection>(c,"SELECT * FROM ticker_valuation_projection WHERE report_id=@id ORDER BY year",null,("@id",reportId)),Sensitivities=await SqlStore.Query<ValuationSensitivity>(c,"SELECT * FROM ticker_valuation_sensitivity WHERE report_id=@id ORDER BY metric_key",null,("@id",reportId)),Contributions=await SqlStore.Query<ValuationContribution>(c,"SELECT * FROM ticker_valuation_contribution WHERE report_id=@id ORDER BY position",null,("@id",reportId)),Peers=await SqlStore.Query<ValuationPeer>(c,"SELECT * FROM ticker_valuation_peer WHERE report_id=@id",null,("@id",reportId))};
    }
    public async Task Save(ValuationCalculation result,MySqlTransaction tx)
    {
        if(result.Definition is not null){var frozen=Copy<ModelDefinition,ReportModel>(result.Definition);frozen.ReportId=result.Snapshot.ReportId;await SqlStore.Save(c,"valuation_report_model",frozen,tx);}
        await SqlStore.Execute(c,"DELETE FROM ticker_valuation_capital_projection WHERE report_id=@id",tx,("@id",result.Snapshot.ReportId));
        foreach(var row in result.CapitalProjections)await SqlStore.Save(c,"ticker_valuation_capital_projection",row,tx);
        foreach(var table in new[]{"ticker_valuation_peer_input","ticker_valuation_peer_result","ticker_valuation_peer_ratio"})await SqlStore.Execute(c,$"DELETE FROM {table} WHERE subject_report_id=@id",tx,("@id",result.Snapshot.ReportId));
        foreach(var peer in result.PeerCalculations)
        {
            var pi=Copy<ValuationInputs,PeerInput>(peer.Inputs);pi.SubjectReportId=result.Snapshot.ReportId;pi.PeerStockTickerId=peer.Snapshot.StockTickerId;await SqlStore.Save(c,"ticker_valuation_peer_input",pi,tx);
            var ps=Copy<ValuationSnapshot,PeerSnapshot>(peer.Snapshot);ps.SubjectReportId=result.Snapshot.ReportId;await SqlStore.Save(c,"ticker_valuation_peer_result",ps,tx);
            foreach(var ratio in peer.Ratios){var row=Copy<ValuationRatio,PeerRatio>(ratio);row.SubjectReportId=result.Snapshot.ReportId;row.PeerStockTickerId=peer.Snapshot.StockTickerId;await SqlStore.Save(c,"ticker_valuation_peer_ratio",row,tx);}
        }
        await SqlStore.Save(c,"ticker_peer_valuation",result.Snapshot,tx);await SqlStore.Save(c,"ticker_valuation_input",result.Inputs,tx);
        foreach(var table in new[]{"ticker_valuation_ratio","ticker_valuation_assumption","ticker_valuation_issue","ticker_valuation_contribution","ticker_valuation_sensitivity","ticker_valuation_projection","ticker_valuation_currency_conversion","ticker_valuation_peer"})await SqlStore.Execute(c,$"DELETE FROM {table} WHERE report_id=@id",tx,("@id",result.Snapshot.ReportId));
        foreach(var v in result.Ratios)await SqlStore.Save(c,"ticker_valuation_ratio",v,tx);
        foreach(var v in result.Assumptions)await SqlStore.Save(c,"ticker_valuation_assumption",v,tx);
        foreach(var v in result.Issues.GroupBy(i=>i.IssueKey).Select(g=>g.First()))await SqlStore.Save(c,"ticker_valuation_issue",v,tx);
        foreach(var v in result.CurrencyConversions)await SqlStore.Save(c,"ticker_valuation_currency_conversion",v,tx);
        foreach(var v in result.Projections)await SqlStore.Save(c,"ticker_valuation_projection",v,tx);
        foreach(var v in result.Sensitivities)await SqlStore.Save(c,"ticker_valuation_sensitivity",v,tx);
        foreach(var v in result.Contributions)await SqlStore.Save(c,"ticker_valuation_contribution",v,tx);
        foreach(var v in result.Peers)await SqlStore.Save(c,"ticker_valuation_peer",v,tx);
    }
    public async Task<bool> HasReproducibleModels(long tickerId)
    {
        var rows=await SqlStore.Query<FinancialRepository.PeerIdRow>(c,@"SELECT v.report_id id FROM ticker_peer_valuation v JOIN valuation_report_model m USING(report_id) JOIN ticker_valuation_input i USING(report_id) WHERE v.stock_ticker_id=@id AND v.model_version=@version AND v.base_value IS NOT NULL AND v.unit_value IS NOT NULL AND i.shares>0 AND i.current_report_complete=1 LIMIT 1",null,("@id",tickerId),("@version",new ValuationSnapshot().ModelVersion));
        return rows.Count>0;
    }
    public async Task<ValuationDashboard?> Dashboard(long tickerId,long? selected=null)
    {
        var periods=await SqlStore.Query<ValuationSnapshot>(c,"SELECT * FROM ticker_peer_valuation WHERE stock_ticker_id=@id AND model_version=@version ORDER BY period_end_date DESC,filed_date DESC,report_id DESC",null,("@id",tickerId),("@version",new ValuationSnapshot().ModelVersion));
        if(periods.Count==0)return null;
        var focus=await Load(selected??periods[0].ReportId);if(focus is null||focus.Snapshot.StockTickerId!=tickerId||focus.Snapshot.ModelVersion!=new ValuationSnapshot().ModelVersion)return null;
        focus.Inputs.FxConversions=focus.CurrencyConversions;
        var model=focus.Definition??(await SqlStore.Query<ModelDefinition>(c,"SELECT * FROM valuation_model WHERE model_id=@id",null,("@id",focus.Snapshot.ModelId))).Single();
        var peerSnapshots=await SqlStore.Query<PeerSnapshot>(c,"SELECT * FROM ticker_valuation_peer_result WHERE subject_report_id=@id ORDER BY ticker_symbol",null,("@id",focus.Snapshot.ReportId));
        var peerInputs=await SqlStore.Query<PeerInput>(c,"SELECT * FROM ticker_valuation_peer_input WHERE subject_report_id=@id",null,("@id",focus.Snapshot.ReportId));
        var peerRatios=await SqlStore.Query<PeerRatio>(c,"SELECT * FROM ticker_valuation_peer_ratio WHERE subject_report_id=@id",null,("@id",focus.Snapshot.ReportId));
        var storedPeers=peerSnapshots.Select(p=>new ValuationCalculation{Snapshot=p,Inputs=peerInputs.Single(i=>i.PeerStockTickerId==p.StockTickerId),Ratios=peerRatios.Where(r=>r.PeerStockTickerId==p.StockTickerId).Cast<ValuationRatio>().ToList()}).ToList();
        var repository=new FinancialRepository(c);
        var selectedIdentities=await repository.ComparisonCandidates(tickerId);
        var modelIds=selectedIdentities.Select(p=>p.StockTickerId).ToHashSet();
        var peers=storedPeers.Where(p=>modelIds.Contains(p.Snapshot.StockTickerId)).ToList();
        // Dashboard identities and numerical inputs use the same selected main mapping.
        // Persisted calculations are rebuilt by the worker when the peer fingerprint changes.
        var comparison=new List<ValuationCalculation>();
        var subjectIdentity=await repository.Ticker(tickerId);if(subjectIdentity is not null)focus.Snapshot.IsArchived=subjectIdentity.IsArchived;
        foreach(var identity in selectedIdentities)
        {
            // Prefer the snapshot normalized under this subject's model. A compatible
            // issuer snapshot supplies metrics while a newly mapped peer awaits rebuilding.
            ValuationCalculation? cached=storedPeers.FirstOrDefault(p=>p.Snapshot.StockTickerId==identity.StockTickerId && p.Snapshot.ModelVersion==focus.Snapshot.ModelVersion && p.Snapshot.FiledDate<=focus.Snapshot.FiledDate && p.Snapshot.PeriodEndDate<=focus.Snapshot.PeriodEndDate && (focus.Snapshot.PeriodEndDate-p.Snapshot.PeriodEndDate).TotalDays<=460);
            var candidates=await SqlStore.Query<ValuationSnapshot>(c,"SELECT * FROM ticker_peer_valuation WHERE stock_ticker_id=@id AND model_version=@version AND filed_date<=@filed AND period_end_date<=@ended ORDER BY period_end_date DESC,filed_date DESC,report_id DESC LIMIT 1",null,("@id",identity.StockTickerId),("@version",focus.Snapshot.ModelVersion),("@filed",focus.Snapshot.FiledDate),("@ended",focus.Snapshot.PeriodEndDate));
            if(cached is null && candidates.Count>0 && (focus.Snapshot.PeriodEndDate-candidates[0].PeriodEndDate).TotalDays<=460)cached=await Load(candidates[0].ReportId);
            cached??=new ValuationCalculation{Snapshot=new(){StockTickerId=identity.StockTickerId,TickerSymbol=identity.TickerSymbol,EntityName=identity.EntityName,CountryCode=identity.CountryCode,ExchangeCode=identity.ExchangeCode,IsArchived=identity.IsArchived,GroupId=identity.GroupId,GroupName=identity.GroupName,OverallStatus="Pending"}};
            // Resolve current archive state for navigation even if the cached calculation predates retirement.
            cached.Snapshot.IsArchived=identity.IsArchived;comparison.Add(cached);
        }
        var bands=await SqlStore.Query<MetricBand>(c,"SELECT * FROM valuation_metric_band WHERE group_id=0 OR group_id=@g ORDER BY group_id",null,("@g",focus.Snapshot.GroupId));
        var metrics=await SqlStore.Query<HealthMetricDefinition>(c,"SELECT * FROM valuation_health_metric_definition WHERE group_id=0 OR group_id=@g ORDER BY group_id",null,("@g",focus.Snapshot.GroupId));
        return new(){DataNotice=selected.HasValue?"Historical filing selection; this is not a current-period estimate.":(DateTime.UtcNow.Date-focus.Snapshot.PeriodEndDate.Date).TotalDays>130?"The latest stored reporting period ended more than 130 days ago. A newer filing may be missing; these are dated historical estimates, not current fundamentals.":"Latest stored filing; check period-end and filing dates before using this research.",Focus=focus,Model=model,Periods=periods,Peers=peers,ComparisonPeers=ComparisonPeerSelector.Select(focus,comparison),Bands=bands.GroupBy(b=>b.MetricKey).Select(g=>g.Last()).ToList(),MetricDefinitions=metrics.GroupBy(d=>d.MetricKey).Select(g=>g.Last()).OrderBy(d=>d.Priority).ToList(),PeerDescription=await repository.PeerDescription(tickerId)};
    }
    public async Task Decorate(ValuationCalculation result,ModelDefinition m,List<ValuationInputs> peers)
    {
        var typed=m.BaseModelCode=="royalty_cash"||m.UnitModelCode is "franchise_earnings" or "transaction_owner" or "bank_distributable" or "utility_distributable";
        var eligiblePeers=peers.ToList();
        if(m.RequireCommonEquity&&m.BaseModelCode=="bank_residual")eligiblePeers=eligiblePeers.Where(p=>p.BookBasis==result.Inputs.BookBasis&&(p.Nav??p.CommonEquity)>0&&p.NetIncome.HasValue).ToList();
        var defs=await SqlStore.Query<AssumptionDefinition>(c,"SELECT * FROM valuation_assumption_definition");
        foreach(var d in defs)
        {
            var name=char.ToUpperInvariant(d.AssumptionKey[0])+d.AssumptionKey[1..];var p=typeof(ValuationInputs).GetProperty(name);var value=p?.GetValue(result.Inputs) as double?;
            if(d.AssumptionKey=="equity"&&m.RequireCommonEquity)value=result.Inputs.Nav??result.Inputs.CommonEquity;
            var used=d.AssumptionKey switch{
                "fundingCostCarry"=>m.FundingTreatment=="levered_cash"&&result.Inputs.FundingCostCarry>0,
                "debtCostRate"=>!m.IsFinancial&&result.Inputs.Debt>0&&(m.FundingTreatment=="levered_cash"||m.BaseModelCode=="utility_ratebase"||m.DebtCostPremiumWeight>0),
                "growthCapexFadeYears"=>m.FundingTreatment=="levered_cash"||m.BaseModelCode is "bnpl_earnings" or "bank_residual" or "finance_owner" or "bdc_nav" or "mortgage_nav" or "utility_ratebase"&&result.Inputs.Capex>result.Inputs.DepreciationAmortization,
                "maintenanceCapexFloor"=>m.FundingTreatment=="levered_cash",
                "debtRepaymentFraction"=>m.FundingTreatment=="levered_cash"&&result.Inputs.Debt>0,
                "cfo"=>m.FundingTreatment=="levered_cash",
                "capex"=>m.BaseModelCode!="contract_security",
                "unitActivityGrowth" or "unitMarginRecoveryCap"=>m.UnitModelCode=="bnpl_unit",
                "debtPaydownYears" or "targetNetDebtEbitda" or "debtRefinanceFraction"=>m.FundingTreatment=="levered_cash"&&result.Inputs.Debt>0,
                "assumedDebtRate"=>m.BaseModelCode=="utility_ratebase"&&result.Inputs.Debt>0,
                "profitabilityRecoveryRatio" or "maximumMarginRecovery"=>eligiblePeers.Count>=m.MinimumPeers&&m.BaseModelCode is not ("resource_nav" or "utility_ratebase"),
                "cashConversionCap"=>m.CashConversionCap>0,
                "rAndDNormalizationYears"=>m.UnitModelCode=="franchise_earnings"&&result.Inputs.AcquiredIprd.HasValue,
                "replacementAmortizationRatio"=>m.UnitModelCode=="franchise_earnings"&&result.Inputs.IntangibleAmortization.HasValue,
                "acquiredIprd" or "intangibleAmortization"=>m.UnitModelCode=="franchise_earnings",
                "resourceRunoffRate"=>m.BaseModelCode=="royalty_cash",
                "transactionMargin" or "transactionOverheadExSbc"=>m.UnitModelCode=="transaction_owner",
                "rateBase" or "allowedRoe" or "regulatedEquityRatio"=>m.BaseModelCode=="utility_ratebase",
                "resourceNav"=>m.BaseModelCode=="resource_nav",
                "quality"=>m.BaseModelCode is not ("utility_ratebase" or "resource_nav")&&!m.IsFinancial&&result.Inputs.Cfo.HasValue&&result.Inputs.NetIncome>0,"revenue"=>m.BaseModelCode is "bnpl_earnings" or "cash_dcf" or "airline_cash" or "royalty_cash" or "property_cash"||result.Inputs.UnitKey=="revenue_dollar",
                "fcf"=>m.BaseModelCode is "cash_dcf" or "airline_cash" or "royalty_cash"&&result.Inputs.Sbc.HasValue,"equity"=>m.BaseModelCode is "asset_book" or "bank_residual" or "finance_owner" or "bdc_nav" or "mortgage_nav" or "utility_ratebase",
                "latestGrowth"=>SemiconductorGrowthPolicy.Applies(m),
                "marginPersistenceYears" or "marginFadeYears"=>SemiconductorGrowthPolicy.Applies(m),
                "growthMomentum" or "growthCapture" or "growthPersistenceYears" or "growthFadeYears" or "growthAccelerationResponse" or "growthDecelerationResponse" or "growthDurationSensitivity"=>SemiconductorGrowthPolicy.Applies(m)&&result.Inputs.RevenueGrowth.HasValue,
                "revenueGrowth"=>!result.Inputs.LatestGrowth.HasValue&&m.BaseModelCode!="asset_book"&&m.GrowthMethod!="none"&&result.Inputs.RevenueGrowth.HasValue,
                "bookGrowth" or "bookVolatility"=>m.BaseModelCode=="asset_book","unitVolume"=>m.UnitModelCode is not ("book_growth" or "bank_distributable" or "utility_distributable"),"unitIncome"=>!typed&&m.UnitModelCode!="book_growth","netIncome"=>m.UnitModelCode!="book_growth","interestExpense"=>false,"debt" or "cash" or "ebitda"=>!m.IsFinancial||m.BaseModelCode=="asset_book","sbc"=>m.BaseModelCode is "asset_book" or "property_cash" or "resource_nav"||m.UnitModelCode is "transaction_owner" or "bnpl_unit"||m.BaseModelCode is "cash_dcf" or "airline_cash" or "royalty_cash"&&result.Inputs.Fcf.HasValue&&!m.IsFinancial,_=>true};
            if(value.HasValue&&used)result.Assumptions.Add(new(){ReportId=result.Snapshot.ReportId,AssumptionKey=d.AssumptionKey,Label=d.AssumptionKey=="revenueGrowth"?(SemiconductorGrowthPolicy.Applies(m)?(result.Inputs.QuartersUsed==0?"Annual growth signal":"Weighted growth signal"):m.GrowthCeilingEnabled?"Forecast activity growth (bounded)":"Reported growth signal (no upper ceiling)"):d.AssumptionKey=="equity"&&m.RequireCommonEquity?"Selected common capital":d.Label,Unit=d.Unit,NumericValue=value,Description=d.AssumptionKey=="equity"&&m.RequireCommonEquity?$"B: selected {result.Inputs.BookBasis.Replace("_"," ")} capital claim, excluding preferred capital. This is the book denominator used by the formula.":d.AssumptionKey=="revenueGrowth"&&SemiconductorGrowthPolicy.Applies(m)?result.Inputs.GrowthSource:d.AssumptionKey=="revenueGrowth"?$"g_0: observed activity growth {result.Inputs.ObservedActivityGrowth:P2}; lower guard {m.GrowthFloor:P2}; upper ceiling {(m.GrowthCeilingEnabled?m.GrowthCap.ToString("P2"):"disabled")}. {result.Inputs.GrowthSource}":d.Description,Editable=d.Editable});
        }
        foreach(var term in new[]{("interestExpense","Annual interest expense",result.Inputs.InterestExpense,"I_H: normalized historical P&L interest. The forward rate and its funding-risk premium use matched-period borrowing exposure or an explicit configured assumption; historical annual interest divided by current debt is not a borrowing yield."),("debt","Interest-bearing debt",result.Inputs.Debt,"D: reported debt, used with cash and operating EBITDA in the leverage premium. Book equity is already net of liabilities."),("cash","Cash and equivalents",result.Inputs.Cash,"C: cash reduces net leverage in the funding-risk premium."),("ebitda","Operating EBITDA",result.Inputs.Ebitda,"Operating EBITDA is the denominator of net leverage; only positive values support that ratio.")})
            if(term.Item1!="interestExpense"&&(!m.IsFinancial||m.BaseModelCode=="asset_book")&&term.Item3.HasValue&&!result.Assumptions.Any(a=>a.AssumptionKey==term.Item1))result.Assumptions.Add(new(){ReportId=result.Snapshot.ReportId,AssumptionKey=term.Item1,Label=term.Item2,NumericValue=term.Item3,Unit="USD",Description=term.Item4,Editable=true});
        if(!typed&&m.UnitModelCode!="book_growth"&&result.Inputs.UnitVolume>0&&result.Inputs.UnitIncome.HasValue)
            result.Assumptions.Add(new(){ReportId=result.Snapshot.ReportId,AssumptionKey="unitMargin",Label="Shareholder earnings / activity dollar",NumericValue=result.Inputs.UnitIncome/result.Inputs.UnitVolume,Unit="percent",Description="e: common earnings after funding, tax and GAAP SBC divided by coherent activity volume. Changing this changes the operating/unit model earnings margin.",Editable=true});
        if(result.Inputs.Debt>0)result.Assumptions.Add(new(){ReportId=result.Snapshot.ReportId,AssumptionKey="debtRateObservation",Label="Financing-rate basis",TextValue=$"{result.Inputs.DebtRateMethod}; source report {result.Inputs.DebtRateSourceReportId}, {result.Inputs.DebtRatePeriodStart:yyyy-MM-dd} to {result.Inputs.DebtRatePeriodEnd:yyyy-MM-dd}; {result.Inputs.DebtRatePeriodCount} period(s).",Description="k_d: forward borrowing rate is separate from historical P&L interest. Matched exposure uses the same dated start/end debt and interest flow; an explicit configured fallback is an assumption, not a reported rate.",Editable=false});
        if(result.Inputs.ShareSourceReportId.HasValue)result.Assumptions.Add(new(){ReportId=result.Snapshot.ReportId,AssumptionKey="shareObservation",Label="Reported share denominator",TextValue=$"{result.Inputs.ShareSource}; source report {result.Inputs.ShareSourceReportId}, observed/bounded {result.Inputs.ShareObservationDate:yyyy-MM-dd}",Description="Dated source of the split-normalized listed-share denominator. Weighted-average diluted and dated cover-page shares are not relabelled as each other.",Editable=false});
        foreach(var assumption in result.Assumptions)
        {
            if(assumption.AssumptionKey=="cashConversionCap")
            {assumption.Label="Earnings-supported cash ceiling";assumption.Description="Maximum sustainable shareholder cash / normalized positive common earnings. Applies to this configured airline or managed-care model; negative cash after investment and funding is never lifted to this ceiling.";}
            if(assumption.AssumptionKey=="profitabilityRecoveryRatio")
                assumption.Description=m.BaseModelCode=="bnpl_earnings"?"Disclosed BNPL turnaround: fraction of the peer profitability gap closed over the configured fade. Uses common earnings after funding, credit losses, tax and SBC. This is a forecast from losses, not a reported profit.":"Default zero upward recovery. An explicit scenario requires positive current profitability and supporting own history and peers; upward change is bounded by both 50 basis points and 10% of current margin. Cash conversion cannot exceed its current normalized level.";
            if(assumption.AssumptionKey=="maximumMarginRecovery"&&m.BaseModelCode!="bnpl_earnings")
                assumption.Description="Scenario ceiling in decimal margin points, further limited to 0.005 (50 basis points), 10% of current margin and observed own-history support. Default recovery fraction is zero.";
        }
        // A sequential counterfactual bridge uses the engine for every adjustment.
        result.Contributions=ValueBridge.Build(result,m,peers);
        result.Sensitivities=SensitivityCalculator.Build(result,m,peers);
    }
}
