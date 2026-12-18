using System.Reflection;
namespace Platform.Valuation;

public sealed class FinancialNormalizer
{
    static readonly HashSet<string> Stocks=["DebtDueYear1","DebtDueYear2","DebtDueYear3","DebtDueYear4","DebtDueYear5","RestrictedCash","ReportedBorrowingRate","InventoryDaysReported","Inventory","AverageInventory","CurrentDebt","RemainingPerformanceObligations","NetRevenueRetention","CombinedRatio","AllInSustainingCost","Debt","Cash","Assets","Liabilities","Equity","CommonEquity","CommonBookPerShare","TangibleBookPerShare","TangibleCommonEquity","PreferredEquity","RateBase","AllowedRoe","RegulatedEquityRatio","ResourceNav","TotalEquity","NoncontrollingInterest","Nav","NavPerShare","BasicShares","DilutedShares","EndShares","Shares","EarningAssets","LoanAssets","Arr","ActiveCustomers"];
    public static readonly HashSet<string> SectorSnapshotFields=["Rotce","NetInterestMargin","Cet1Ratio","EfficiencyRatio","Tier1Ratio","LoanDepositRatio","NetChargeOffRatio","ReturnOnAssets","PassengerLoadFactor","RevenuePerAsm","CostPerAsm","PassengerYield","AvailableSeatMiles","RevenuePassengerMiles","HotelRevpar","HotelAdr","HotelOccupancy","OilProductionDaily","OilCostPerBoe","StandardizedReserveValue"];
    static double? Get(FinancialValues v,string key)=>(double?)typeof(FinancialValues).GetProperty(key)!.GetValue(v);
    static void Set(FinancialValues v,string key,double? value)=>typeof(FinancialValues).GetProperty(key)!.SetValue(v,value);
    static double? Mean(IEnumerable<double?> values){var a=values.Where(v=>v.HasValue).Select(v=>v!.Value).ToArray();return a.Length>0?a.Average():null;}
    public ReportFinancials Normalize(FinancialReport r,List<FinancialObservation> all,List<MetricAlias> aliases,List<CorporateAction> splits,ReportBasis? correction,CurrencyRateBook? fx=null)
    {
        var result=new ReportFinancials{Report=r,Currency="USD"};var v=result.Values;
        foreach(var group in aliases.GroupBy(a=>a.FieldKey))
        {
            if(typeof(FinancialValues).GetProperty(group.Key) is null)continue;
            var factKeys=group.Where(a=>a.SourceKind=="fact").Select(a=>a.AliasKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var matchingFacts=all.Where(o=>o.ReportId==r.ReportId&&o.SourceKind=="fact"&&factKeys.Contains(o.Key)&&o.End==r.PeriodEndDate).ToList();
            var conflictingCurrency=matchingFacts.Any(o=>o.Unit!="USD"&&!o.Unit.Contains("shares",StringComparison.OrdinalIgnoreCase)&&o.Unit.Length==3)&&!matchingFacts.Any(o=>o.Unit=="USD");
            
            foreach(var alias in group.OrderBy(a=>a.Priority))
            {
                
                var candidates=all.Where(o=>o.ReportId==r.ReportId&&o.SourceKind==alias.SourceKind&&o.Key.Equals(alias.AliasKey,StringComparison.OrdinalIgnoreCase)&&(o.Unit.Equals(alias.UnitCode,StringComparison.OrdinalIgnoreCase)||fx?.Compatible(o.Unit,alias.UnitCode)==true)&&!(conflictingCurrency&&alias.SourceKind=="metric"&&o.Unit.Equals("USD",StringComparison.OrdinalIgnoreCase))&&!o.Status.Contains("Unavailable",StringComparison.OrdinalIgnoreCase));
                if(alias.SourceKind=="fact")candidates=candidates.Where(o=>o.End==r.PeriodEndDate&&(alias.ContextKind=="rate"?o.Start is null||Math.Abs((o.Start.Value-r.PeriodStartDate).TotalDays)<=7:alias.ContextKind=="instant"?o.Start is null:o.Start.HasValue));
                foreach(var o in candidates.OrderBy(o=>o.Unit.Equals(alias.UnitCode,StringComparison.OrdinalIgnoreCase)?0:1).ThenBy(o=>Math.Abs(((o.Start??r.PeriodStartDate)-r.PeriodStartDate).TotalDays)))
                {
                    var value=o.Value*alias.Multiplier;
                    if(alias.ContextKind=="flow"&&alias.SourceKind=="fact"&&r.FiscalQuarter>1&&o.Start.HasValue&&(r.PeriodEndDate-o.Start.Value).TotalDays>130&&r.PeriodType!="annual")
                    {
                        var prior=all.Where(p=>p.SourceKind=="fact"&&p.Key==o.Key&&p.Unit==o.Unit&&p.Start==o.Start&&p.End<o.End&&p.End>o.End.Value.AddDays(-120)).OrderByDescending(p=>p.End).FirstOrDefault();
                        if(prior is null)continue;value-=prior.Value*alias.Multiplier;
                    }
                    else if(alias.ContextKind=="flow"&&alias.SourceKind=="fact"&&r.PeriodType!="annual"&&o.Start.HasValue&&(r.PeriodEndDate-o.Start.Value).TotalDays>130)continue;
                    if(!o.Unit.Equals(alias.UnitCode,StringComparison.OrdinalIgnoreCase))
                    {
                        var average=alias.ContextKind is "flow" or "rate"||SectorSnapshotFields.Contains(group.Key)&&alias.UnitCode.StartsWith("USD/");
                        var conversion=fx?.Resolve(o.Unit,r.PeriodStartDate,r.PeriodEndDate,average);
                        if(conversion is null){result.Issues.Add(new(){ReportId=r.ReportId,IssueKey="currency_"+group.Key,Description=$"{group.Key}: no sufficiently complete dated ECB USD conversion for {o.Unit} in the report period."});continue;}
                        value*=conversion.UsdPerUnit;result.Conversions.Add(new(){ReportId=r.ReportId,SourceReportId=r.ReportId,FieldKey=group.Key,SourceUnit=o.Unit,UsdPerUnit=conversion.UsdPerUnit,FirstRateDate=conversion.FirstRateDate,LastRateDate=conversion.LastRateDate,Method=conversion.Method});
                    }
                    Set(v,group.Key,value);
                    if(group.Key=="Sbc"&&alias.SourceKind=="fact"&&alias.AliasKey=="AllocatedShareBasedCompensationExpense")
                        result.Issues.Add(new(){ReportId=r.ReportId,IssueKey="allocated_compensation_reserve",Description="SBC uses reported allocated share-based compensation expense because primary SBC observations are missing. Such expense may include cash-settled awards. Charging its full amount is a conservative owner-cash reserve and may overlap cash compensation already paid in CFO; review the settlement mix before relying on this estimate."});
                    if(group.Key=="Cash"&&alias.SourceKind=="fact"&&alias.AliasKey=="Cash")
                        result.Issues.Add(new(){ReportId=r.ReportId,IssueKey="cash_only_fallback",Description="Cash uses the explicitly reported Cash fact because cash-and-equivalents is unavailable. Unreported equivalents and investments are excluded; this is a conservative cash-only balance, not a reported total liquidity measure."});
                    break;
                }
                if(Get(v,group.Key).HasValue)break;
            }
        }
        // Opening and closing balances must use the same reported debt recipe.
        if(v.Debt.HasValue)
        {
            var recipes=new[]{new[]{"DebtCurrentAndNoncurrent"},new[]{"LongTermDebtCurrentAndNoncurrent"},new[]{"LongTermDebtAndFinanceLeaseObligationsIncludingCurrentMaturities"},new[]{"LongTermDebtAndCapitalLeaseObligationsIncludingCurrentMaturities"},new[]{"BorrowingsAggregate"},new[]{"LongTermDebt"},new[]{"LongTermDebtCurrent","LongTermDebtNoncurrent"},new[]{"LongTermDebtAndFinanceLeaseObligationsCurrent","LongTermDebtAndFinanceLeaseObligationsNoncurrent"}};
            double? Balance(string[] keys,DateTime date)
            {
                var total=0d;
                foreach(var key in keys){var observation=all.Where(o=>o.ReportId==r.ReportId&&o.SourceKind=="fact"&&o.Key.Equals(key,StringComparison.OrdinalIgnoreCase)&&o.Start is null&&o.End.HasValue&&Math.Abs((o.End.Value-date).TotalDays)<=7).OrderBy(o=>Math.Abs((o.End!.Value-date).TotalDays)).FirstOrDefault();if(observation is null||observation.Value<0)return null;
                    var value=observation.Value;if(observation.Unit!="USD"){var conversion=fx?.Resolve(observation.Unit,observation.End!.Value,observation.End.Value,false);if(conversion is null)return null;value*=conversion.UsdPerUnit;}total+=value;
                }
                return total;
            }
            foreach(var recipe in recipes){var end=Balance(recipe,r.PeriodEndDate);var begin=Balance(recipe,r.PeriodStartDate.AddDays(-1));if(end.HasValue&&begin.HasValue&&Math.Abs(end.Value-v.Debt.Value)<=Math.Max(1,Math.Abs(v.Debt.Value)*.02)){result.OpeningDebt=begin;result.OpeningDebtDate=r.PeriodStartDate.AddDays(-1);break;}}
        }
        var monetaryKeys=aliases.Where(a=>a.UnitCode.StartsWith("USD")).Select(a=>(a.SourceKind.ToUpperInvariant(),a.AliasKey.ToUpperInvariant())).ToHashSet();
        result.Currency=string.Join(",",all.Where(o=>o.ReportId==r.ReportId&&monetaryKeys.Contains((o.SourceKind.ToUpperInvariant(),o.Key.ToUpperInvariant()))&&CurrencyRateBook.Currency(o.Unit).Length==3&&CurrencyRateBook.Currency(o.Unit)!="USD").Select(o=>CurrencyRateBook.Currency(o.Unit)).Distinct().Order());
        if(result.Currency.Length==0)result.Currency="USD";
        var impairment=all.Where(o=>o.ReportId==r.ReportId&&o.SourceKind=="fact"&&o.Unit=="USD"&&o.End==r.PeriodEndDate&&o.Start.HasValue&&Math.Abs((o.Start.Value-r.PeriodStartDate).TotalDays)<=7&&
            new[]{"GoodwillImpairmentLoss","GoodwillImpairment","GoodwillImpairmentCharge","GoodwillAndIntangibleAssetImpairment"}.Contains(o.Key,StringComparer.OrdinalIgnoreCase)).Select(o=>Math.Max(0,o.Value)).DefaultIfEmpty(0).Max();
        if(impairment>0&&v.Revenue>0&&impairment/v.Revenue>.01)
            result.Issues.Add(new(){ReportId=r.ReportId,IssueKey="exceptional_goodwill_impairment",Description=$"Separately reported goodwill impairment {impairment:G6} USD exceeds 1% of period revenue. GAAP earnings are retained; this period is excluded from historical sustainable margin targets."});
        var combinedCharge=all.Where(o=>o.ReportId==r.ReportId&&o.SourceKind=="fact"&&o.Unit=="USD"&&o.End==r.PeriodEndDate&&o.Start.HasValue&&Math.Abs((o.Start.Value-r.PeriodStartDate).TotalDays)<=7&&o.Key.Equals("RestructuringSettlementAndImpairmentProvisions",StringComparison.OrdinalIgnoreCase)).Select(o=>Math.Max(0,o.Value)).DefaultIfEmpty(0).Max();
        if(combinedCharge>0&&v.Revenue>0&&combinedCharge/v.Revenue>.05)
            result.Issues.Add(new(){ReportId=r.ReportId,IssueKey="material_mixed_charge_period",Description=$"Reported restructuring/settlement/impairment charges {combinedCharge:G6} USD exceed 5% of revenue. Their components cannot be separated from these data, so no earnings or cash add-back is made. This period is excluded from historical sustainable margin targets."});
        v.Fcf??=v.Cfo-Math.Abs(v.Capex??double.NaN);
        if(v.Fcf.HasValue&&!double.IsFinite(v.Fcf.Value))v.Fcf=null;
        if(v.Capex.HasValue)v.Capex=Math.Abs(v.Capex.Value);
        if(v.InterestExpense<0){v.InterestExpense=null;result.Issues.Add(new(){ReportId=r.ReportId,IssueKey="negative_interest_expense",Description="A negative/net interest-credit observation does not establish a positive gross borrowing cost; the rate resolver requires a comparable expense or explicit borrowing rate."});}
        if(v.Sbc.HasValue)v.Sbc=Math.Max(0,v.Sbc.Value);
        if(v.CommonEarnings.HasValue)v.NetIncome=v.CommonEarnings;
        // Current issuer-wide ownership takes precedence over period-average EPS shares.
        v.Shares=v.EndShares>0?v.EndShares:v.DilutedShares>0?v.DilutedShares:v.BasicShares;
        result.ShareObservationDate=r.PeriodEndDate;result.ShareSourceReportId=r.ReportId;
        result.ShareSource=v.EndShares>0?"Reported period-end combined common shares":v.DilutedShares>0?"Reported diluted weighted-average shares (period-end count unavailable)":"Reported basic weighted-average shares (period-end count unavailable)";
        if(v.EndShares>0&&v.DilutedShares>0&&Math.Abs(v.EndShares.Value/v.DilutedShares.Value-1)>.1)
            result.Issues.Add(new(){ReportId=r.ReportId,IssueKey="share_denominator_reconciliation",Description="Period-end common shares differ materially from diluted EPS shares. Issuer-wide cash and earnings use the period-end ownership denominator; share-class rights still require explicit security-basis review."});
        if(v.Shares is not >0)
        {
            // A dated cover-page count is an explicit fallback, never an old annual denominator.
            var dated=all.Where(o=>o.ReportId==r.ReportId&&o.Unit.Equals("shares",StringComparison.OrdinalIgnoreCase)&&o.Value>0&&
                (o.SourceKind=="metric"&&o.Key=="common_shares_outstanding_latest_practicable_date"||o.SourceKind=="fact"&&o.Key.Equals("EntityCommonStockSharesOutstanding",StringComparison.OrdinalIgnoreCase)&&o.End>=r.PeriodEndDate&&o.End<=r.FiledDate))
                .OrderByDescending(o=>o.End).FirstOrDefault();
            if(dated is not null){v.Shares=dated.Value;result.ShareObservationDate=dated.End??r.FiledDate;result.ShareSource="Latest-practicable common shares/units; "+(dated.End.HasValue?"dated filing observation":"filing-date bound; exact observation date not supplied");result.Issues.Add(new(){ReportId=r.ReportId,IssueKey="dated_share_basis",Description=result.ShareSource});}
        }
        var factor=splits.Where(e=>e.EffectiveDate>r.PeriodEndDate).Aggregate(correction?.ShareMultiplier??1d,(a,e)=>a*e.SplitRatio!.Value);
        v.BasicShares*=factor;v.DilutedShares*=factor;v.EndShares*=factor;
        var shareFactor=splits.Where(e=>e.EffectiveDate>(result.ShareObservationDate??r.PeriodEndDate)).Aggregate(correction?.ShareMultiplier??1d,(a,e)=>a*e.SplitRatio!.Value);
        v.Shares*=shareFactor;v.NavPerShare/=factor;v.CommonBookPerShare/=factor;v.TangibleBookPerShare/=factor;
        var reconciled=v.Assets-v.Liabilities-(v.NoncontrollingInterest??0);
        if(reconciled.HasValue&&v.Assets>0&&(!v.Equity.HasValue||Math.Abs(v.Equity.Value-reconciled.Value)>.05*Math.Max(1,Math.Abs(v.Assets.Value))))
        {
            v.Equity=reconciled;result.Issues.Add(new(){ReportId=r.ReportId,IssueKey="reconciled_equity",Description="Common equity uses reported assets less liabilities and noncontrolling interests; the parent-equity field did not reconcile."});
        }
        v.Equity??=v.TotalEquity-v.NoncontrollingInterest;
        v.CommonEquity??=v.CommonBookPerShare*v.EndShares;v.TangibleCommonEquity??=v.TangibleBookPerShare*v.EndShares;
        v.CommonEquity??=v.PreferredEquity.HasValue?v.Equity-v.PreferredEquity:null;
        // Never label total equity as common when the common/preferred split is unknown.
        if(v.CommonEquity.HasValue)v.Equity=v.CommonEquity;
        v.Nav??=v.NavPerShare*v.Shares;
        if(v.Shares is <=0)v.Shares=null;
        return result;
    }
    public ValuationInputs Build(List<ReportFinancials> history,FinancialReport selected,ModelDefinition model)
    {
        var eligible=history.Where(h=>h.Report.PeriodEndDate<=selected.PeriodEndDate&&h.Report.FiledDate<=selected.FiledDate)
            .GroupBy(h=>(h.Report.PeriodStartDate,h.Report.PeriodEndDate,h.Report.PeriodType)).Select(g=>
            {
                var ordered=g.OrderByDescending(h=>h.Report.FiledDate).ThenByDescending(h=>h.Report.ReportId).ToArray();var latest=ordered[0];
                var resolved=new ReportFinancials{Report=latest.Report,Values=latest.Values.Copy(),OpeningDebt=latest.OpeningDebt,OpeningDebtDate=latest.OpeningDebtDate,Currency=latest.Currency,Issues=latest.Issues.ToList(),Conversions=latest.Conversions.ToList(),ShareSourceReportId=latest.ShareSourceReportId,ShareObservationDate=latest.ShareObservationDate,ShareSource=latest.ShareSource};
                // Complementary same-period releases can restore a missing denominator. Never fill through an amendment.
                if(!latest.Report.FormType.EndsWith("/A",StringComparison.OrdinalIgnoreCase)&&resolved.Values.Shares is not >0)
                {
                    var prior=ordered.Skip(1).FirstOrDefault(h=>h.Values.Shares>0&&h.Currency==latest.Currency);
                    if(prior is not null){resolved.Values.Shares=prior.Values.Shares;resolved.Values.DilutedShares=prior.Values.DilutedShares;resolved.Values.BasicShares=prior.Values.BasicShares;resolved.Values.EndShares=prior.Values.EndShares;resolved.ShareSourceReportId=prior.Report.ReportId;resolved.ShareObservationDate=prior.ShareObservationDate??prior.Report.PeriodEndDate;resolved.ShareSource="Same-period filing "+prior.Report.ReportId+": "+prior.ShareSource;resolved.Issues.Add(new(){ReportId=latest.Report.ReportId,IssueKey="same_period_share_basis",Description=resolved.ShareSource});}
                }
                return resolved;
            }).OrderByDescending(h=>h.Report.PeriodEndDate).ToList();
        var responsive=SemiconductorGrowthPolicy.Applies(model);
        var weights=new[]{model.RecentWeightLatest,model.RecentWeightPrevious,model.RecentWeightOldest};
        double? RecentMean(IEnumerable<double?> values){var pairs=values.Take(3).Select((v,i)=>(v,w:Math.Max(0,weights[i]))).Where(p=>p.v.HasValue).ToArray();var total=pairs.Sum(p=>p.w);return total>0?pairs.Sum(p=>p.v!.Value*p.w)/total:null;}
        var current=eligible.FirstOrDefault(h=>h.Report.ReportId==selected.ReportId)??history.First(h=>h.Report.ReportId==selected.ReportId);
        var quarterSeries=eligible.Where(h=>h.Report.PeriodType!="annual").ToList();
        foreach(var a in eligible.Where(h=>h.Report.PeriodType=="annual"))
        {
            if(quarterSeries.Any(h=>h.Report.PeriodEndDate==a.Report.PeriodEndDate))continue;
            var firstThree=quarterSeries.Where(h=>h.Report.PeriodStartDate>=a.Report.PeriodStartDate&&h.Report.PeriodEndDate<a.Report.PeriodEndDate).OrderBy(h=>h.Report.PeriodEndDate).ToArray();
            if(firstThree.Length!=3||Math.Abs((firstThree[0].Report.PeriodStartDate-a.Report.PeriodStartDate).TotalDays)>7||Math.Abs((a.Report.PeriodEndDate-firstThree[^1].Report.PeriodEndDate).TotalDays-91)>20)continue;
            var values=a.Values.Copy();
            foreach(var p in typeof(FinancialValues).GetProperties().Where(p=>!Stocks.Contains(p.Name)&&!SectorSnapshotFields.Contains(p.Name)&&p.Name!="ReportedGrowth"&&p.Name!="ReportedGmvGrowth"))
            {var av=(double?)p.GetValue(a.Values);var preceding=firstThree.Select(h=>(double?)p.GetValue(h.Values)).ToArray();p.SetValue(values,av.HasValue&&preceding.All(v=>v.HasValue)?av-preceding.Sum(v=>v!.Value):null);}
            values.ReportedGrowth=null;values.Shares=a.Values.EndShares;values.DilutedShares=null;values.BasicShares=null;
            quarterSeries.Add(new(){Report=new(){ReportId=a.Report.ReportId,StockTickerId=a.Report.StockTickerId,PeriodType="derived_quarter",FormType=a.Report.FormType,PeriodStartDate=firstThree[^1].Report.PeriodEndDate.AddDays(1),PeriodEndDate=a.Report.PeriodEndDate,FiledDate=a.Report.FiledDate,FiscalYear=a.Report.FiscalYear,FiscalQuarter=4},Values=values,Currency=a.Currency});
        }
        var q=new List<ReportFinancials>();
        foreach(var h in quarterSeries.OrderByDescending(h=>h.Report.PeriodEndDate))
        {
            if(q.Count>0){var gap=(q[^1].Report.PeriodEndDate-h.Report.PeriodEndDate).TotalDays;if(gap<65||gap>120)break;}
            q.Add(h);if(q.Count==4)break;
        }
        var annual=eligible.FirstOrDefault(h=>h.Report.PeriodType=="annual"&&(selected.PeriodEndDate-h.Report.PeriodEndDate).TotalDays<=460);
        var x=new ValuationInputs{CurrentReportComplete=current.Values.Shares>0&&(current.Values.NetIncome.HasValue||current.Values.Fcf.HasValue||model.BaseModelCode=="asset_book"&&current.Values.Equity.HasValue),ReportId=selected.ReportId,QuartersUsed=Math.Min(3,q.Count),AnnualAnchorReportId=annual?.Report.ReportId,AnnualAnchorEnd=annual?.Report.PeriodEndDate,TaxRate=model.AssumedTaxRate};
        foreach(var p in typeof(FinancialValues).GetProperties())
        {
            double? val;
            if(Stocks.Contains(p.Name)||SectorSnapshotFields.Contains(p.Name)||p.Name=="ReportedGrowth"||p.Name=="ReportedGmvGrowth")val=(double?)p.GetValue(current.Values);
            else
            {
                var quarterly=q.Take(3).Select(h=>(double?)p.GetValue(h.Values)).ToArray();
                var recent=responsive&&selected.PeriodType=="annual"?null:quarterly.Count(v=>v.HasValue)>=2?RecentMean(quarterly)*4:null;
                var av=annual is null?null:(double?)p.GetValue(annual.Values);
                val=recent.HasValue&&av.HasValue?recent*(1-model.AnnualWeight)+av*model.AnnualWeight:recent??av;
            }
            p.SetValue(x,val);
        }
        // A missing stock observation is different from a reported zero. Use the latest
        // known debt balance within one year, as-of the selected filing, with provenance.
        var debtSource=eligible.FirstOrDefault(h=>h.Values.Debt.HasValue&&(selected.PeriodEndDate-h.Report.PeriodEndDate).TotalDays<=370);
        if(debtSource is not null){x.Debt??=debtSource.Values.Debt;x.DebtSourceReportId=debtSource.Report.ReportId;x.DebtObservationDate=debtSource.Report.PeriodEndDate;}
        var transactionSource=eligible.FirstOrDefault(h=>h.Values.TransactionMargin.HasValue&&h.Values.Gmv>0&&(selected.PeriodEndDate-h.Report.PeriodEndDate).TotalDays<=370);
        x.HealthTransactionMargin=transactionSource?.Values.TransactionMargin;x.HealthGmv=transactionSource?.Values.Gmv;x.HealthRevenue=transactionSource?.Values.Revenue;
        x.HealthTransactionReportId=transactionSource?.Report.ReportId;x.HealthTransactionPeriodEnd=transactionSource?.Report.PeriodEndDate;
        x.UnitMarginRecoveryCap=model.UnitMarginRecoveryCap;
        x.GrowthCapexFadeYears=model.GrowthCapexFadeYears;x.MaintenanceCapexFloor=model.MaintenanceCapexFloor;x.DebtRepaymentFraction=model.DebtRepaymentFraction;
        x.DebtPaydownYears=model.DebtPaydownYears;x.TargetNetDebtEbitda=model.TargetNetDebtEbitda;x.DebtRefinanceFraction=model.DebtRefinanceFraction;x.AssumedDebtRate=model.AssumedDebtRate;
        double? Capital(ReportFinancials h)=>model.RequireBroadCapex?h.Values.TotalCapex:h.Values.TotalCapex??h.Values.Capex;
        var capQ=q.Take(3).Select(Capital).ToArray();var capRecent=capQ.Count(v=>v.HasValue)>=2?RecentMean(capQ)*4:null;var capAnnual=annual is null?null:Capital(annual);
        x.Capex=capRecent.HasValue&&capAnnual.HasValue?capRecent*(1-model.AnnualWeight)+capAnnual*model.AnnualWeight:capRecent??capAnnual;
        x.CapitalCoverageVerified=!model.RequireBroadCapex||x.Capex.HasValue;
        if(model.RequireBroadCapex&&!current.Values.TotalCapex.HasValue&&capAnnual.HasValue)
            current.Issues.Add(new(){ReportId=selected.ReportId,IssueKey="annual_broad_capex_anchor",Description=$"The current quarter lacks aircraft-inclusive capital spending. The forecast uses reported broad investment from annual report {annual!.Report.ReportId}, ended {annual.Report.PeriodEndDate:yyyy-MM-dd}, plus comparable available quarters. Narrow PP&E is not substituted; current-quarter and TTM free cash flow remain unavailable where coverage is incomplete."});
        if(!current.Values.Sbc.HasValue&&x.Sbc.HasValue)
            current.Issues.Add(new(){ReportId=selected.ReportId,IssueKey="normalized_sbc_anchor",Description=$"The current quarter does not separately report SBC. The forecast retains the disclosed normalized SBC anchor (annual report {annual?.Report.ReportId}); it does not treat the missing quarter as zero."});
        x.CapitalBasis=model.RequireBroadCapex?"Broad capital investment including productive aircraft/assets; normalized forecast coverage "+x.CapitalCoverageVerified:"Reported total/tangible capital expenditure";
        if(x.Cfo.HasValue&&x.Capex.HasValue)x.Fcf=x.Cfo-x.Capex-(x.FinancingInterestPaid??0);
        x.LatestQuarterCapex=selected.PeriodType=="annual"?null:Capital(current);x.LatestQuarterFcf=selected.PeriodType=="annual"?null:current.Values.Cfo-Capital(current)-(current.Values.FinancingInterestPaid??0);
        if(selected.PeriodType=="annual"){x.TtmCfo=current.Values.Cfo;x.TtmCapex=Capital(current);}
        else if(q.Count>=4&&q.Take(4).All(h=>h.Values.Cfo.HasValue&&Capital(h).HasValue)){x.TtmCfo=q.Take(4).Sum(h=>h.Values.Cfo!.Value);x.TtmCapex=q.Take(4).Sum(h=>Capital(h)!.Value);}
        x.TtmFcf=x.TtmCfo-x.TtmCapex;
        x.ReportingCurrency=current.Currency;x.ShareSourceReportId=current.ShareSourceReportId??current.Report.ReportId;x.ShareObservationDate=current.ShareObservationDate??current.Report.PeriodEndDate;x.ShareSource=current.ShareSource;
        x.PeerClass=model.PeerClass;
        if(current.ShareSourceReportId!=selected.ReportId&&current.Values.Shares>0)x.CurrentReportComplete=current.Values.NetIncome.HasValue||current.Values.Fcf.HasValue;
        if(model.RequireCommonEquity){x.Nav=x.TangibleCommonEquity??x.CommonEquity;x.BookBasis=x.TangibleCommonEquity.HasValue?"tangible_common":x.CommonEquity.HasValue?"common":"unresolved";}
        x.ProfitabilityRecoveryRatio=model.BaseModelCode=="bnpl_earnings"?model.PeerWeight:0;x.MaximumMarginRecovery=model.BaseModelCode=="bnpl_earnings"?model.MaximumMarginRecovery:Math.Min(.005,model.MaximumMarginRecovery);
        if(model.CashConversionCap>0)x.CashConversionCap=model.CashConversionCap;
        if(model.UnitModelCode=="franchise_earnings"){x.RAndDNormalizationYears=model.RAndDNormalizationYears;x.ReplacementAmortizationRatio=model.ReplacementAmortizationRatio;}
        if(model.BaseModelCode=="royalty_cash")x.ResourceRunoffRate=model.ResourceRunoffRate;
        x.FxConversions=eligible.SelectMany(h=>h.Conversions).Select(v=>new CurrencyConversion{ReportId=selected.ReportId,SourceReportId=v.SourceReportId,FieldKey=v.FieldKey,SourceUnit=v.SourceUnit,UsdPerUnit=v.UsdPerUnit,FirstRateDate=v.FirstRateDate,LastRateDate=v.LastRateDate,Method=v.Method}).ToList();
        // A single quarter is never multiplied by four. Without an annual or 2+ quarters flows remain missing.
        double? GrowthBasis(FinancialValues v)=>model.GrowthMethod=="production_or_none"?v.OilProductionDaily:model.PreferredUnit switch {"earning_assets"=>v.EarningAssets??v.LoanAssets??v.Assets,"book_dollar"=>model.RequireCommonEquity?(x.BookBasis=="tangible_common"?v.TangibleCommonEquity:v.CommonEquity):v.Nav??v.Equity,"production_ounces"=>v.ProductionOunces,"gmv"=>v.Gmv,"payment_volume"=>v.PaymentVolume,"arr"=>v.Arr,_=>v.Revenue};
        var changes=new List<double>();
        for(int i=0;i<q.Count-1;i++)if(GrowthBasis(q[i].Values)>0&&GrowthBasis(q[i+1].Values)>0)changes.Add(responsive?GrowthBasis(q[i].Values)!.Value/GrowthBasis(q[i+1].Values)!.Value-1:(model.GrowthCeilingEnabled?Math.Clamp(GrowthBasis(q[i].Values)!.Value/GrowthBasis(q[i+1].Values)!.Value-1,-.8,1):Math.Max(-.8,GrowthBasis(q[i].Values)!.Value/GrowthBasis(q[i+1].Values)!.Value-1)));
        x.GrowthChangeCount=changes.Count;
        var revenueBasis=model.PreferredUnit=="revenue_dollar"&&model.GrowthMethod!="production_or_none";
        var revenueRates=q.Take(3).Where(h=>h.Values.ReportedGrowth.HasValue&&double.IsFinite(h.Values.ReportedGrowth.Value)&&h.Values.ReportedGrowth>=-1).Select(h=>h.Values.ReportedGrowth!.Value).ToArray();
        double? recentRevenue=revenueRates.Length>=2?RecentMean(q.Take(3).Select(h=>h.Values.ReportedGrowth)):null;
        var annualRevenue=annual?.Values.ReportedGrowth;
        if(responsive&&selected.PeriodType=="annual")recentRevenue=null;
        x.ObservedRevenueGrowth=recentRevenue.HasValue&&annualRevenue.HasValue?recentRevenue.Value*(1-model.AnnualWeight)+annualRevenue.Value*model.AnnualWeight:recentRevenue??annualRevenue;
        var reported=revenueBasis?q.Take(3).Where(h=>h.Values.ReportedGrowth.HasValue&&double.IsFinite(h.Values.ReportedGrowth.Value)&&h.Values.ReportedGrowth>=-1).Select(h=>h.Values.ReportedGrowth!.Value).ToArray():[];
        var matched=new List<double>();
        foreach(var recent in q.Take(3))
        {
            var prior=eligible.FirstOrDefault(h=>h.Report.PeriodType!="annual"&&Math.Abs((recent.Report.PeriodEndDate-h.Report.PeriodEndDate).TotalDays-365)<=20);
            if(prior is not null&&GrowthBasis(prior.Values)>0&&GrowthBasis(recent.Values).HasValue)matched.Add(GrowthBasis(recent.Values)!.Value/GrowthBasis(prior.Values)!.Value-1);
        }
        var recentGrowth=reported.Length>=2?RecentMean(q.Take(3).Select(h=>h.Values.ReportedGrowth)):matched.Count>=2?matched.Average():(model.GrowthMethod is "reported_then_trend" or "production_or_none" or "semiconductor_responsive")&&changes.Count>=2?Math.Pow(Math.Max(.01,1+changes.Average()),4)-1:(double?)null;
        var annuals=eligible.Where(h=>h.Report.PeriodType=="annual"&&GrowthBasis(h.Values)>0).Take(2).ToArray();
        var annualGrowth=annuals.Length==2&&Math.Abs((annuals[0].Report.PeriodEndDate-annuals[1].Report.PeriodEndDate).TotalDays-365)<=40?GrowthBasis(annuals[0].Values)/GrowthBasis(annuals[1].Values)-1:revenueBasis?annual?.Values.ReportedGrowth:null;
        if(responsive&&selected.PeriodType=="annual")recentGrowth=null;
        var observed=recentGrowth.HasValue&&annualGrowth.HasValue?recentGrowth.Value*(1-model.AnnualWeight)+annualGrowth.Value*model.AnnualWeight:recentGrowth??annualGrowth;
        x.ObservedActivityGrowth=model.BaseModelCode=="asset_book"||model.GrowthMethod=="none"?null:observed;
        x.RevenueGrowth=x.ObservedActivityGrowth.HasValue?(responsive?x.ObservedActivityGrowth.Value:GrowthPolicy.Apply(x.ObservedActivityGrowth.Value,model)):null;
        x.GrowthSlowdown=x.RevenueGrowth.HasValue?(reported.Length>=2?Math.Max(0,reported.Skip(1).Average()-reported[0]):changes.Count>=2?Math.Max(0,changes.Skip(1).Average()-changes[0]):0):0;
        x.GrowthSource=x.ObservedActivityGrowth.HasValue?$"{reported.Length} reported growth rates; {matched.Count} matched-year comparisons; {changes.Count} consecutive quarter changes; annual anchor {annual?.Report.ReportId.ToString()??"absent"}. Observed growth is separate from the configured growth floor and optional upper ceiling.":"Activity growth unavailable or inapplicable; no activity-growth or terminal-growth uplift is applied.";
        if(responsive)
        {
            var weightedSlots=q.Take(3).Select((h,i)=>(h,w:Math.Max(0,weights[i]))).Where(p=>p.h.Values.ReportedGrowth.HasValue).ToArray();
            if(selected.PeriodType!="annual"&&reported.Length>=2&&current.Values.ReportedGrowth.HasValue&&weightedSlots.Sum(p=>p.w)>0)
            {
                x.LatestGrowth=current.Values.ReportedGrowth;
                x.GrowthMomentum=x.LatestGrowth-reported.Skip(1).Average();
                x.LatestGrowthWeight=(annualGrowth.HasValue?1-model.AnnualWeight:1)*weightedSlots.Where(p=>p.h.Report.ReportId==selected.ReportId).Sum(p=>p.w)/weightedSlots.Sum(p=>p.w);
            }
            x.GrowthCapture=model.ResponsiveGrowthCapture;
            x.GrowthPersistenceYears=model.GrowthPersistenceYears;
            if(selected.PeriodType=="annual")x.QuartersUsed=0;
            x.GrowthFadeYears=model.GrowthFadeYears;x.MarginPersistenceYears=model.MarginPersistenceYears;x.MarginFadeYears=model.MarginFadeYears;
            if(x.GrowthMomentum.HasValue){x.GrowthAccelerationResponse=model.GrowthAccelerationResponse;x.GrowthDecelerationResponse=model.GrowthDecelerationResponse;x.GrowthDurationSensitivity=model.SlowdownSensitivity;}
            x.GrowthSource=selected.PeriodType=="annual"?"Selected annual growth and annual flows; no quarterly momentum is inferred. The configured growth hold is used for the annual selection. No upper growth cap.":$"Recent-weighted growth from {reported.Length} reported rates; annual anchor {annual?.Report.ReportId.ToString()??"absent"}. Latest weights {weights[0]:G3}/{weights[1]:G3}/{weights[2]:G3}; annual weight {model.AnnualWeight:P0}. No upper growth cap; capture, momentum, persistence and fade determine the forecast.";
        }
        var shareChanges=new List<double>();
        for(int i=0;i<q.Count-1;i++)if(q[i].Values.EndShares>0&&q[i+1].Values.EndShares>0)
            shareChanges.Add(q[i].Values.EndShares!.Value/q[i+1].Values.EndShares!.Value-1);
        var allShares=eligible.Where(h=>(selected.PeriodEndDate-h.Report.PeriodEndDate).TotalDays<=460&&h.Values.Shares>0).Select(h=>h.Values.Shares!.Value).ToArray();
        if(allShares.Length>=2&&allShares.Max()/allShares.Min()>20)x.Shares=null;
        // Counts alone cannot identify recurring non-SBC issuance. Completed offerings,
        // acquisitions and weighted-average timing effects belong in current ownership.
        // SBC is already charged in owner cash / GAAP earnings. Additional recurring
        // issuance requires an explicit scenario assumption, rather than SBC/book equity.
        x.ForwardDilution=0;
        if(shareChanges.Any(c=>c>.05))current.Issues.Add(new(){ReportId=selected.ReportId,IssueKey="discrete_equity_event",Description="Material period-end share-count change detected. Completed issuance is included in current shares and is not extrapolated as perpetual dilution. Future non-SBC issuance defaults to zero absent identified recurring issuance; review this assumption."});
        if(current.Values.EndShares is not >0)current.Issues.Add(new(){ReportId=selected.ReportId,IssueKey="average_share_fallback",Description="Period-end ownership is missing; the disclosed average-share fallback may differ from current combined ownership. No recurring dilution is inferred from EPS averages."});
        var books=eligible.Where(h=>h.Values.Equity>0).Take(4).ToArray();
        var bc=new List<double>();for(int i=0;i<books.Length-1;i++)bc.Add(books[i].Values.Equity!.Value/books[i+1].Values.Equity!.Value-1);
        x.BookGrowth=bc.Count>=2?bc.Average()*4:0;x.BookVolatility=bc.Count>=2?Math.Sqrt(bc.Average(v=>Math.Pow(v-bc.Average(),2))):0;
        x.Quality=x.NetIncome>0&&x.Cfo.HasValue?Math.Clamp(x.Cfo.Value/x.NetIncome.Value,.25,1):1;
        if(x.PretaxIncome>0&&x.TaxExpense.HasValue)x.TaxRate=Math.Clamp(x.TaxExpense.Value/x.PretaxIncome.Value,0,.45);
        var margins=eligible.Where(h=>h.Values.Revenue>0&&h.Values.NetIncome.HasValue).Select(h=>h.Values.NetIncome!.Value/h.Values.Revenue!.Value).Order().ToArray();
        if(margins.Length>0)x.HistoricalMargin=margins.Length%2==0?(margins[margins.Length/2-1]+margins[margins.Length/2])/2:margins[margins.Length/2];
        var cashMargins=eligible.Where(h=>h.Report.PeriodType!="annual"&&h.Values.Revenue>0&&h.Values.Fcf.HasValue&&h.Values.Sbc.HasValue).Take(8).Select(h=>h.Values.Fcf!.Value/h.Values.Revenue!.Value).Order().ToArray();
        if(cashMargins.Length<2)cashMargins=eligible.Where(h=>h.Report.PeriodType=="annual"&&h.Values.Revenue>0&&h.Values.Fcf.HasValue&&h.Values.Sbc.HasValue).Take(3).Select(h=>h.Values.Fcf!.Value/h.Values.Revenue!.Value).Order().ToArray();
        if(cashMargins.Length>0)x.HistoricalCashMargin=cashMargins.Length%2==0?(cashMargins[cashMargins.Length/2-1]+cashMargins[cashMargins.Length/2])/2:cashMargins[cashMargins.Length/2];
        var ownerMargins=eligible.Where(h=>h.Values.Revenue>0&&h.Values.Fcf.HasValue&&h.Values.Sbc.HasValue).Take(8).Select(h=>(h.Values.Fcf!.Value-h.Values.Sbc!.Value)/h.Values.Revenue!.Value).Order().ToArray();
        if(ownerMargins.Length>0)x.HistoricalOwnerCashMargin=ownerMargins.Length%2==0?(ownerMargins[ownerMargins.Length/2-1]+ownerMargins[ownerMargins.Length/2])/2:ownerMargins[ownerMargins.Length/2];
        var franchiseMargins=eligible.Where(h=>h.Values.Revenue>0&&h.Values.NetIncome.HasValue).Take(8).Select(h=>SectorValuationPolicy.FranchiseEarnings(h.Values,x.TaxRate,model)/h.Values.Revenue!.Value).Where(v=>v.HasValue).Select(v=>v!.Value).Order().ToArray();
        if(franchiseMargins.Length>0)x.HistoricalFranchiseMargin=franchiseMargins.Length%2==0?(franchiseMargins[franchiseMargins.Length/2-1]+franchiseMargins[franchiseMargins.Length/2])/2:franchiseMargins[franchiseMargins.Length/2];
        double? Book(FinancialValues v)=>model.RequireCommonEquity?(x.BookBasis=="tangible_common"?v.TangibleCommonEquity:v.CommonEquity):v.Equity;
        var cfoMargins=eligible.Where(h=>h.Values.Cfo.HasValue&&h.Values.Revenue>0).Take(8).Select(h=>h.Values.Cfo!.Value/h.Values.Revenue!.Value).ToArray();
        var capMargins=eligible.Where(h=>Capital(h).HasValue&&h.Values.Revenue>0).Take(8).Select(h=>Capital(h)!.Value/h.Values.Revenue!.Value).ToArray();
        if(cfoMargins.Length>0)x.HistoricalCfoMargin=SectorValuationPolicy.Median(cfoMargins);if(capMargins.Length>0)x.HistoricalCapexMargin=SectorValuationPolicy.Median(capMargins);
        x.HistoricalUnitMargin=x.HistoricalMargin;
        var roes=eligible.Where(h=>h.Report.PeriodType=="annual"&&Book(h.Values)>0&&h.Values.NetIncome.HasValue).Select(h=>h.Values.NetIncome!.Value/Book(h.Values)!.Value).Order().ToArray();if(roes.Length>0)x.HistoricalRoe=roes.Length%2==0?(roes[roes.Length/2-1]+roes[roes.Length/2])/2:roes[roes.Length/2];
        x.UnitKey=model.PreferredUnit;x.UnitVolume=model.PreferredUnit switch{"production_ounces"=>x.ProductionOunces,"gmv"=>x.Gmv,"payment_volume"=>x.PaymentVolume,"earning_assets"=>x.EarningAssets??x.LoanAssets??x.Assets,"arr"=>x.Arr,"book_dollar"=>x.Nav??x.Equity,_=>x.Revenue};
        if(x.UnitVolume is not >0&&model.AllowRevenueFallback){x.UnitKey="revenue_dollar";x.UnitVolume=x.Revenue;}
        x.UnitIncome=x.NetIncome;x.UnitRevenue=x.Revenue;x.UnitFcf=x.Fcf;x.UnitSbc=x.Sbc;x.UnitReportId=selected.ReportId;x.UnitPeriodEnd=selected.PeriodEndDate;
        if(model.PreferredUnit is "gmv" or "payment_volume")
        {
            double? Unit(FinancialValues v)=>model.PreferredUnit=="gmv"?v.Gmv:v.PaymentVolume;
            var coherent=q.Take(3).Where(h=>Unit(h.Values)>0&&h.Values.NetIncome.HasValue).ToArray();
            var unitAnnual=eligible.FirstOrDefault(h=>h.Report.PeriodType=="annual"&&(selected.PeriodEndDate-h.Report.PeriodEndDate).TotalDays<=460&&Unit(h.Values)>0&&h.Values.NetIncome.HasValue);
            var qVolume=coherent.Length>=2?coherent.Average(h=>Unit(h.Values)!.Value)*4:(double?)null;
            var qIncome=coherent.Length>=2?coherent.Average(h=>h.Values.NetIncome!.Value)*4:(double?)null;
            var aVolume=unitAnnual is not null?Unit(unitAnnual.Values):null;var aIncome=unitAnnual?.Values.NetIncome;
            double? Blend(double? qv,double? av)=>qv.HasValue&&av.HasValue?qv*(1-model.AnnualWeight)+av*model.AnnualWeight:qv??av;
            x.UnitSbc=Blend(coherent.Length>=2&&coherent.All(h=>h.Values.Sbc.HasValue)?coherent.Average(h=>h.Values.Sbc!.Value)*4:null,unitAnnual?.Values.Sbc);
            x.UnitVolume=Blend(qVolume,aVolume);x.UnitIncome=Blend(qIncome,aIncome);x.UnitReportId=coherent.Length>=2?coherent[0].Report.ReportId:unitAnnual?.Report.ReportId;x.UnitPeriodEnd=coherent.Length>=2?coherent[0].Report.PeriodEndDate:unitAnnual?.Report.PeriodEndDate;
            if(x.UnitVolume is not >0&&model.AllowRevenueFallback){x.UnitKey="revenue_dollar";x.UnitVolume=x.Revenue;x.UnitIncome=x.NetIncome;}
        }
        if(model.AllowRevenueFallback&&x.UnitKey=="revenue_dollar"&&model.PreferredUnit!="revenue_dollar"&&model.GrowthMethod!="none"&&model.BaseModelCode!="asset_book"&&x.ObservedRevenueGrowth.HasValue)
        {
            // The denominator has explicitly fallen back to revenue. Its forecast must
            // use revenue growth too, not the missing preferred ARR/GMV growth signal.
            x.ObservedActivityGrowth=x.ObservedRevenueGrowth;x.RevenueGrowth=GrowthPolicy.Apply(x.ObservedRevenueGrowth.Value,model);
            x.GrowthSlowdown=revenueRates.Length>=2?Math.Max(0,revenueRates.Skip(1).Average()-revenueRates[0]):0;
            x.GrowthSource="Revenue-dollar fallback: reported revenue growth from multiple quarters and/or a reported annual anchor; no missing ARR/GMV growth is invented.";
        }
        if(model.UnitModelCode=="bnpl_unit")
        {
            var unitMargins=eligible.Where(h=>h.Values.Gmv>0&&h.Values.NetIncome.HasValue).Take(8).Select(h=>h.Values.NetIncome!.Value/h.Values.Gmv!.Value).ToArray();
            x.HistoricalUnitMargin=unitMargins.Length>0?SectorValuationPolicy.Median(unitMargins):null;
            x.UnitActivityGrowth=x.ObservedActivityGrowth??x.ReportedGmvGrowth;
            // Revenue drives the earnings/revenue base. Unit growth remains a separately
            // observed GMV signal; revenue growth is never relabelled as GMV growth.
            x.ObservedActivityGrowth=x.ObservedRevenueGrowth;
            x.RevenueGrowth=x.ObservedRevenueGrowth.HasValue?GrowthPolicy.Apply(x.ObservedRevenueGrowth.Value,model):null;
            x.GrowthSource="Reported normalized revenue growth drives the base. The unit leg uses independently observed GMV growth, or flat GMV when unavailable.";
        }
        if(model.UnitModelCode=="transaction_owner")
        {
            var coherent=q.Take(3).Where(h=>h.Values.Gmv>0&&h.Values.TransactionMargin.HasValue&&h.Values.TransactionOverheadExSbc.HasValue&&h.Values.Sbc.HasValue).ToArray();
            var anchor=eligible.FirstOrDefault(h=>h.Report.PeriodType=="annual"&&(selected.PeriodEndDate-h.Report.PeriodEndDate).TotalDays<=460&&h.Values.Gmv>0&&h.Values.TransactionMargin.HasValue&&h.Values.TransactionOverheadExSbc.HasValue&&h.Values.Sbc.HasValue);
            foreach(var key in new[]{"TransactionMargin","TransactionOverheadExSbc"})
            {
                var recent=coherent.Length>=2?coherent.Average(h=>Get(h.Values,key)!.Value)*4:(double?)null;var av=anchor is null?null:Get(anchor.Values,key);
                Set(x,key,recent.HasValue&&av.HasValue?recent*(1-model.AnnualWeight)+av*model.AnnualWeight:recent??av);
            }
            // SBC and GMV in this leg must cover exactly the same observations as transaction margin/overhead.
            var recentVolume=coherent.Length>=2?coherent.Average(h=>h.Values.Gmv!.Value)*4:(double?)null;
            var annualVolume=anchor?.Values.Gmv;
            x.UnitVolume=recentVolume.HasValue&&annualVolume.HasValue?recentVolume*(1-model.AnnualWeight)+annualVolume*model.AnnualWeight:recentVolume??annualVolume;
            var recentSbc=coherent.Length>=2?coherent.Average(h=>h.Values.Sbc!.Value)*4:(double?)null;
            var annualSbc=anchor?.Values.Sbc;
            x.UnitSbc=recentSbc.HasValue&&annualSbc.HasValue?recentSbc*(1-model.AnnualWeight)+annualSbc*model.AnnualWeight:recentSbc??annualSbc;
            x.UnitKey="gmv";
        }
        if(model.BaseModelCode=="mortgage_nav"&&x.NetInterestIncome.HasValue&&(x.NonFundingOperatingCost.HasValue||x.Sbc.HasValue))
        {
            var cost=x.NonFundingOperatingCost??Math.Abs(x.NetInterestIncome.Value)*model.AssumedOperatingCostRatio;
            var sbc=x.NonFundingOperatingCost.HasValue?0:x.Sbc??0;
            x.UnitIncome=(x.NetInterestIncome.Value-cost-sbc)*(1-x.TaxRate);
        }
        if(model.BaseModelCode=="bdc_nav"&&x.Nii.HasValue)x.UnitIncome=x.Nii;
        x.CostOfRevenue??=x.Revenue-x.GrossProfit;
        var inventory=eligible.Where(h=>h.Values.Inventory.HasValue).GroupBy(h=>h.Report.PeriodEndDate).Select(g=>g.First().Values.Inventory).Take(3).ToArray();
        x.AverageInventory=inventory.Length>=2?Mean(inventory):Mean(new[]{current.Values.Inventory,annual?.Values.Inventory});
        if(model.FundingTreatment=="levered_cash" && !current.Values.Cfo.HasValue)
        {
            x.CurrentReportComplete=false;
            current.Issues.Add(new(){ReportId=selected.ReportId,IssueKey="current_cash_coverage",Description="The selected report is missing operating cash flow. Historical cash flows alone do not establish current cash coverage; no default midpoint is published until this observation is restored. Separately disclosed annual SBC and broad-capex anchors may support normalized costs, with provenance."});
        }
        // Keep GAAP earnings and health ratios intact. Exclude exceptional impairment
        // periods from historical earnings-margin targets; no cash add-back is made.
        var sustainable=eligible.Where(h=>h.Values.Revenue>0&&h.Values.NetIncome.HasValue&&!h.Issues.Any(i=>i.IssueKey is "exceptional_goodwill_impairment" or "material_mixed_charge_period"))
            .Select(h=>h.Values.NetIncome!.Value/h.Values.Revenue!.Value).ToArray();
        if(sustainable.Length>=2 && eligible.Any(h=>h.Issues.Any(i=>i.IssueKey is "exceptional_goodwill_impairment" or "material_mixed_charge_period")))
        {
            x.HistoricalMargin=SectorValuationPolicy.Median(sustainable);
            x.HistoricalUnitMargin=x.HistoricalMargin;
            current.Issues.Add(new(){ReportId=selected.ReportId,IssueKey="impairment_normalization",Description="Historical earnings-margin targets exclude periods with material separately reported goodwill impairment or mixed restructuring/impairment charges. GAAP current earnings, cash flows and SBC remain unchanged; no recurring amortization or cash cost is added back."});
        }
        if(model.FundingTreatment=="levered_cash"&&!x.Sbc.HasValue)
            current.Issues.Add(new(){ReportId=selected.ReportId,IssueKey="missing_normalized_sbc",Description="No separately reported SBC was found in the eligible quarters or annual anchor. SBC is not assumed to be zero: the cash model and two-model midpoint are unavailable; the GAAP earnings-based unit model may remain available."});
        x.ResolutionIssues=current.Issues.ToList();
        if(eligible.Any(h=>h.Issues.Any(i=>i.IssueKey=="allocated_compensation_reserve")))
            x.ResolutionIssues.Add(new(){ReportId=selected.ReportId,IssueKey="allocated_compensation_reserve",Description="The normalized SBC anchor includes reported allocated share-based compensation expense, which may contain cash-settled awards. The full expense is reserved in owner cash; it may conservatively overlap compensation already paid in CFO. The reported expense is retained rather than a zero or an invented settlement split."});
        if(x.DebtSourceReportId.HasValue&&x.DebtSourceReportId!=selected.ReportId)x.ResolutionIssues.Add(new(){ReportId=selected.ReportId,IssueKey="prior_reported_debt",Description=$"Debt uses report {x.DebtSourceReportId}, observed {x.DebtObservationDate:yyyy-MM-dd}; current filing has no replacement balance. Reported zero is retained, not treated as missing."});
        DebtRateResolver.Resolve(x,eligible,selected,model);
        if(!model.IsFinancial&&x.Debt>0&&CapitalFundingPolicy.Interest(x).HasValue)
            x.FundingCostCarry=Math.Max(Math.Max(0,x.FundingCostCarry??0),Math.Max(0,CapitalFundingPolicy.Interest(x)!.Value-CapitalFundingPolicy.Rate(x,model)*x.Debt.Value));
        x.FundingInterestReference=CapitalFundingPolicy.Interest(x)??model.AssumedDebtRate*Math.Max(0,x.Debt??0);
        x.IncomeSource="Common GAAP net income after interest, tax and SBC";
        x.FundingSource=x.InterestExpense.HasValue?"Reported interest is already charged in net income and cash flow; funding scenarios apply its after-tax difference":"Reported interest is unavailable; the separately displayed configured fallback debt rate is an assumption in the capital-funding forecast, not an observed financing cost.";
        x.FundingSource+=" Forward debt rate: "+x.DebtRateMethod+".";
        if(x.Debt>0&&x.ReportedDebtRate is null)x.ResolutionIssues.Add(new(){ReportId=selected.ReportId,IssueKey="unmatched_debt_rate",Description=x.DebtRateMethod+"; the explicit configured debt-rate assumption is used, not historical annual interest divided by current debt."});
        return x;
    }
}
