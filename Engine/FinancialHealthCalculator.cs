namespace Platform.Valuation;
public static class FinancialHealthCalculator
{
    static readonly HashSet<string> NonBankRatios=["net_debt_ebitda","cost_of_debt","fcf_operating_income","cash_quality","ev_revenue","debt_assets"];
    static double? Ratio(double? a,double? b)=>a.HasValue&&b>0?a/b:null;
    public static void Populate(ValuationCalculation result,TickerIdentity t)
    {
        var x=result.Inputs;var s=result.Snapshot;var r=new FinancialReport{ReportId=s.ReportId};
        var leverage=Ratio(x.Debt.HasValue&&x.Cash.HasValue?Math.Max(0,x.Debt.Value-x.Cash.Value):null,x.Ebitda);
        s.MarketCap=x.ListedShareBasisVerified&&x.Shares>0&&(x.EndShares??x.Shares)>0?x.MarketPrice*(x.EndShares??x.Shares):null;
        s.EnterpriseValue=s.MarketCap+x.Debt-x.Cash;
        void R(string key,double? value,string desc,string unit="ratio")
        {
            if((t.GroupId is 1 or 2 or 3 or 111 or 122)&&NonBankRatios.Contains(key))return;
            result.Ratios.Add(new(){ReportId=r.ReportId,MetricKey=key,Value=value.HasValue&&double.IsFinite(value.Value)?value:null,Description=desc,Unit=unit,UnavailableReason=value is null?"Required comparable observations are unavailable or denominator is non-positive":null});
        }
        R("pe",Ratio(s.MarketCap,x.NetIncome),"OHLC market capitalisation / common net income");R("price_nav",Ratio(s.MarketCap,x.Nav??x.Equity),"OHLC market capitalisation / common NAV");R("ev_revenue",Ratio(s.EnterpriseValue,x.Revenue),"OHLC enterprise value / annual revenue");R("net_debt_ebitda",leverage,"Net interest-bearing debt / annual operating EBITDA");R("sbc_revenue",Ratio(x.Sbc,x.Revenue),"Annual stock compensation / annual revenue","percent");R("fcf_operating_income",Ratio(x.Fcf,x.OperatingIncome),"Annual free cash flow / annual operating income","percent");R("operating_margin",Ratio(x.OperatingIncome,x.Revenue),"Annual operating income / annual revenue","percent");R("net_margin",Ratio(x.NetIncome,x.Revenue),"Annual common net income / annual revenue","percent");R("cost_of_debt",x.Debt>0?x.ReportedDebtRate:null,"Matched-period borrowing yield; "+x.DebtRateMethod+". Unknown exposure stays unavailable rather than showing an assumed financing rate","percent");R("roe",Ratio(x.NetIncome,x.Equity),"Annual common net income / common equity","percent");R("dilution",x.ForwardDilution,"Additional recurring non-SBC dilution assumption. Completed issuance is in the current share denominator; weighted-average EPS changes are not annualized","percent");R("growth",x.ObservedActivityGrowth,"Observed activity growth before forecast caps. "+x.GrowthSource,"percent");R("cash_quality",Ratio(x.Cfo,x.NetIncome),"Operating cash flow / common earnings");
        R("gross_margin",Ratio(x.GrossProfit,x.Revenue),"Gross profit / annual revenue","percent");
        R("research_revenue",Ratio(x.ResearchAndDevelopment,x.Revenue),"Reported research and development expense / annual revenue","percent");
        R("inventory_days",x.InventoryDaysReported??Ratio(x.AverageInventory,x.CostOfRevenue)*365,"Average reported inventory / annual cost of revenue × 365","days");
        R("debt_assets",Ratio(x.Debt,x.Assets),"Interest-bearing debt / reported assets","percent");
        R("equity_assets",Ratio(x.Equity,x.Assets),"Common book equity / reported assets","percent");
        R("cash_assets",Ratio(x.Cash,x.Assets),"Reported cash / total assets","percent");
        R("asset_turnover",Ratio(x.Revenue,x.Assets),"Annual revenue / reported assets");

        R("capex_revenue",Ratio(x.Capex,x.Revenue),"Reported annual capital expenditure / annual revenue; broad aircraft/productive investment where required.","percent");
        R("owner_cash_margin",Ratio(x.Cfo-x.Capex-x.Sbc-(x.FinancingInterestPaid??0),x.Revenue),"Operating cash less capex, separate financing interest and SBC / annual revenue.","percent");
        R("interest_coverage",Ratio(x.OperatingIncome,CapitalFundingPolicy.Interest(x)),"Reported operating income / reported funding expense. Not a forecasted debt rate.");
        R("current_debt_share",Ratio(x.CurrentDebt,x.Debt),"Reported debt due within one year / total interest-bearing debt.","percent");
        R("net_debt_owner_cash",Ratio(x.Debt-x.Cash,x.Cfo-x.Capex-x.Sbc),"Net interest-bearing debt / positive after-capex, after-SBC operating cash. Negative cash is unavailable for this multiple.");
        R("transaction_margin_revenue",Ratio(x.HealthTransactionMargin,x.HealthRevenue),"Same-filing transaction margin dollars / reported revenue, after processing, credit and transaction funding costs, before non-transaction overhead.","percent");
        R("transaction_margin_gmv",Ratio(x.HealthTransactionMargin,x.HealthGmv),"Matched-period transaction margin dollars / reported GMV; before central overhead, not net profit. Source report "+x.HealthTransactionReportId+", period ended "+x.HealthTransactionPeriodEnd?.ToString("yyyy-MM-dd")+".","percent");
        R("transaction_take_rate",Ratio(x.HealthRevenue,x.HealthGmv),"Same-filing revenue / reported GMV. Peer definitions and periods must match.","percent");
        R("rpo_revenue",Ratio(x.RemainingPerformanceObligations,x.Revenue),"Reported remaining performance obligations / annual revenue; contracted backlog coverage, not a revenue growth forecast.");
        R("net_retention",x.NetRevenueRetention,"Reported net/dollar-based revenue retention; issuer-defined expansion and churn measure.","percent");
        R("combined_ratio",x.CombinedRatio,"Reported insurer combined ratio; lower is preferable, but reserve and catastrophe definitions affect comparison.","percent");
        R("credit_loss_loans",Ratio(x.CreditLossProvision,x.LoanAssets),"Reported annual credit-loss provision / reported lending assets; not a nonperforming-loan ratio.","percent");
        R("aisc",x.AllInSustainingCost,"Reported all-in sustaining cost per production ounce, USD; do not compare different production-unit definitions.","USD/oz");

        if(t.GroupId is 1 or 2 or 3 or 6 or 111 or 122){
            R("rotce",x.Rotce,"Reported return on average tangible common equity; reported annualized rate, not net income / ending book value.","percent");
            R("net_interest_margin",x.NetInterestMargin,"Reported net interest margin on earning assets.","percent");
            R("cet1",x.Cet1Ratio,"Reported common equity tier 1 capital ratio.","percent");
            R("bank_efficiency",x.EfficiencyRatio,"Reported banking operating efficiency ratio.","percent");
            R("tier1",x.Tier1Ratio,"Reported tier 1 capital ratio.","percent");
            R("loan_deposit",x.LoanDepositRatio,"Reported loan-to-deposit ratio.","percent");
            R("net_charge_off",x.NetChargeOffRatio,"Reported net charge-off ratio.","percent");
            R("return_assets",x.ReturnOnAssets,"Reported annualized return on average assets.","percent");
        }
        if(t.GroupId==49){
            R("passenger_load",x.PassengerLoadFactor,"Reported passenger load factor: occupied passenger capacity / available capacity.","percent");
            R("rasm",x.RevenuePerAsm,"Reported total revenue / available seat mile. USD basis only.","USD/ASM");
            R("casm",x.CostPerAsm,"Reported cost / available seat mile. USD basis only.","USD/ASM");
            R("asm_spread",x.RevenuePerAsm-x.CostPerAsm,"Same-period reported total RASM less CASM; no passenger-revenue-only substitution.","USD/ASM");
            R("passenger_yield",x.PassengerYield,"Reported revenue / revenue passenger mile, USD basis.","USD/RPM");
        }
        if(t.GroupId is 18 or 59){
            R("revpar",x.HotelRevpar,"Reported revenue per available room for the selected period.","USD/room");
            R("adr",x.HotelAdr,"Reported average daily room rate for the selected period.","USD/room");
            var occupancy=x.HotelOccupancy??Ratio(x.HotelRevpar,x.HotelAdr);
            R("hotel_occupancy",occupancy is >=0 and <=1?occupancy:null,"Reported hotel occupancy, or same-period RevPAR / ADR when both are available.","percent");
        }
        result.Ratios=result.Ratios.GroupBy(r=>r.MetricKey).Select(g=>g.First()).ToList();
        if(t.GroupId is 35 or 36){
            R("reported_revenue_growth",x.ObservedRevenueGrowth,"Average of available reported revenue-growth rates with an annual anchor when present. Includes commodity-price effects; not a production-growth forecast.","percent");
            R("production_daily",x.OilProductionDaily,"Reported daily oil-equivalent production; kboe/day converted to boe/day only.","boe/day");
            R("oil_cost_boe",x.OilCostPerBoe,"Reported lease operating expense per barrel of oil equivalent, USD basis.","USD/boe");
            R("reserve_value_share",x.ListedShareBasisVerified?Ratio(x.StandardizedReserveValue,x.Shares):null,"Reported standardized discounted reserve cash flows / split-normalised diluted shares. Context measure; not the company's fair value.","USD");
            R("fcf_margin",Ratio(x.Fcf,x.Revenue),"Annual free cash flow / annual revenue.","percent");

        }
    }
}
