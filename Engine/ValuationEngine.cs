using System.Reflection;
namespace Platform.Valuation;

public sealed class ValuationEngine
{
    static double Clamp(double x,double lo,double hi)=>Math.Clamp(x,lo,hi);
    static double? Ratio(double? a,double? b)=>a.HasValue&&b>0?a/b:null;
    static double Median(IEnumerable<double> xs){var a=xs.Order().ToArray();return a.Length==0?0:a.Length%2==1?a[a.Length/2]:(a[a.Length/2-1]+a[a.Length/2])/2;}
    public ValuationCalculation Calculate(TickerIdentity t,FinancialReport r,ValuationInputs x,ModelDefinition m,IReadOnlyList<ValuationInputs> peers,DateTime basis)
    {
        var result=new ValuationCalculation{Inputs=x,CurrencyConversions=x.FxConversions,Definition=m};
        result.Issues.AddRange(x.ResolutionIssues);
        // All explicitly selected peers remain eligible; numeric/basis checks apply below.
        var s=result.Snapshot=new ValuationSnapshot{ReportId=r.ReportId,AccessionNumber=r.AccessionNumber,StockTickerId=t.StockTickerId,TickerSymbol=t.TickerSymbol,EntityName=t.EntityName,CountryCode=t.CountryCode,ExchangeCode=t.ExchangeCode,GroupId=t.GroupId,GroupName=t.GroupName,ModelId=m.ModelId,PeriodType=r.PeriodType,FiscalYear=r.FiscalYear,FiscalQuarter=r.FiscalQuarter,PeriodStartDate=r.PeriodStartDate,PeriodEndDate=r.PeriodEndDate,FiledDate=r.FiledDate,CalculatedAt=DateTime.UtcNow,ShareBasisDate=basis,IsArchived=t.IsArchived,ModelDescription=m.Description,BaseDescription=m.BaseDescription,UnitDescription=m.UnitDescription,BaseFormula=m.BaseFormula,UnitFormula=m.UnitFormula,AnnualAnchorReportId=x.AnnualAnchorReportId,AnnualAnchorEnd=x.AnnualAnchorEnd,UnitReportId=x.UnitReportId,UnitPeriodEnd=x.UnitPeriodEnd,QuartersUsed=x.QuartersUsed,GrowthChangeCount=x.GrowthChangeCount,MarketPrice=x.MarketPrice,MarketPriceDate=x.MarketDate};
        void Issue(string k,string d)=>result.Issues.Add(new(){ReportId=r.ReportId,IssueKey=k,Description=d});
        if(peers.Count<m.MinimumPeers)Issue("limited_peer_coverage","Fewer than the configured minimum comparable peers are available. Peer profitability does not establish a recovery path; own-company reported history remains the basis.");
        var leverage=Ratio(x.Debt.HasValue&&x.Cash.HasValue?Math.Max(0,x.Debt.Value-x.Cash.Value):null,x.Ebitda);
        double? kd=x.Debt>0?CapitalFundingPolicy.Rate(x,m):null;
        var incompleteFunding=!m.IsFinancial&&x.Debt>0&&(!x.Cash.HasValue||x.Ebitda is not >0);
        var risk=m.IsFinancial?0:Math.Min(m.MaximumLeveragePremium,Math.Max(0,(leverage??0)-2)*m.LeveragePremiumPerTurn)+Math.Max(0,(kd??m.DebtCostReferenceRate)-m.DebtCostReferenceRate)*m.DebtCostPremiumWeight;
        if(incompleteFunding){risk+=m.MissingFundingPremium;Issue("incomplete_funding_basis","Cash or positive operating EBITDA is missing; the configured uncertainty premium is applied instead of treating leverage risk as zero.");}
        if(!m.IsFinancial&&x.Debt>0&&x.CurrentDebt is null)risk+=m.MissingFundingPremium;
        var ke=x.Rf+x.Rp+m.SectorRiskPremium+risk;
        var hasGrowth=x.RevenueGrowth.HasValue&&m.GrowthMethod!="none"&&m.BaseModelCode!="asset_book";
        var responsive=SemiconductorGrowthPolicy.Applies(m)?new SemiconductorGrowthPolicy(x,m,ke):null;
        var g=responsive?.InitialGrowth??(hasGrowth?GrowthPolicy.Apply(x.RevenueGrowth!.Value,m):0);
        var gt=hasGrowth?Math.Min(Math.Min(m.TerminalGrowth,Math.Max(0,g)),ke-.005):0;
        s.RequiredReturn=ke;s.InitialGrowth=hasGrowth?g:null;s.GrowthSlowdown=x.GrowthSlowdown;s.ForwardDilution=x.ForwardDilution;s.QualityFactor=x.Quality;
        if(!hasGrowth&&m.BaseModelCode!="asset_book")
        {
            string Flat(string formula)=>formula.Replace("(1+g_\\infty)","").Replace("(k-g_\\infty)","k").Replace("(ROE_t-g_t)","ROE_t").Replace("(ROE_\\infty-g_\\infty)","ROE_\\infty");
            s.BaseFormula=Flat(s.BaseFormula)+(m.IsFinancial?",\\quad B_t=B_0":",\\quad R_t=R_0");
            s.UnitFormula=Flat(s.UnitFormula)+",\\quad U_t=U_0";
        }
        var qualityAvailable=x.Cfo.HasValue&&x.NetIncome>0&&!m.IsFinancial;
        if(!qualityAvailable){s.BaseFormula=s.BaseFormula.Replace("Q","");s.UnitFormula=s.UnitFormula.Replace("Q","");}
        FinancialHealthCalculator.Populate(result,t);
        if(!x.ListedShareBasisVerified){Issue("unverified_listed_share_basis","USD operating comparisons are available, but listed/ADR share conversion must be verified in valuation_security_basis before per-listed-share fair values and market ratios can be calculated.");s.BaseStatus="Unavailable: verified listed-share denominator missing";s.UnitStatus=s.BaseStatus;s.OverallStatus="Data incomplete";return result;}
        if(x.Shares is not >0 || ke<=.005 || !double.IsFinite(ke)){Issue("missing_basis","A positive, verified USD listed-share basis and required return are required.");s.BaseStatus="Unavailable: verified listed-share denominator missing";s.UnitStatus=s.BaseStatus;s.OverallStatus="Data incomplete";return result;}
        var shares=x.Shares.Value;
        if(x.Debt>0&&x.CurrentDebt is null)Issue("missing_debt_maturities","Current debt maturities are unavailable; the configured excess-debt repayment policy remains explicit, without inventing a maturity schedule.");
        if(x.Debt>0&&CapitalFundingPolicy.Interest(x) is null)Issue("assumed_debt_cost","Reported debt cost is unavailable; the configured fallback rate is explicit in the capital model and export.");
        if((!m.IsFinancial||m.BaseModelCode=="asset_book")&&leverage>4)Issue("high_leverage","Debt exceeds four times operating EBITDA; funding and refinancing risk enter the required return.");
        if(x.Sbc is null)Issue("missing_sbc","Stock compensation is unavailable separately; common GAAP earnings already expense it. Cash and asset models requiring an explicit SBC reserve cannot infer a zero charge.");
        var fade=Math.Max(1,m.GrowthFadeYears/(1+m.SlowdownSensitivity*Math.Max(0,x.GrowthSlowdown)));
        double Growth(int year)=>responsive?.Growth(year)??(hasGrowth?gt+(g-gt)*Math.Max(0,1-year/fade):0);
        double Discount(int year)=>Math.Pow((1+ke)*(1+Math.Max(0,x.ForwardDilution)),year);
        // Both common net income and cash flow already include interest. Do not subtract financing twice.
        var owner=m.IsFinancial?x.NetIncome:SectorValuationPolicy.OwnerCash(x,m);
        var source=m.IsFinancial?"Common earnings after reported funding, tax and SBC":"Free cash flow less reported SBC; GAAP common earnings when the explicit cash/SBC basis is unavailable";
        double Dcf(double initial,double? initialMargin,double terminalMargin,double volume,bool quality)
        {
            var pv=0d;var v=volume;double terminal=0;
            for(int y=1;y<=m.ForecastYears;y++)
            {
                v*=(1+Growth(y))*(m.BaseModelCode=="royalty_cash"?1-(x.ResourceRunoffRate??m.ResourceRunoffRate):1);
                var w=responsive?.MarginWeight(y)??Math.Min(1,y/fade);
                if(initialMargin.HasValue&&terminalMargin>initialMargin.Value)w=Math.Min(w,Math.Min(1,y/Math.Max(5,m.MarginFadeYears)));
                var income=initialMargin.HasValue?v*(initialMargin.Value*(1-w)+terminalMargin*w):initial*Math.Pow(1+g,y);
                if(quality&&qualityAvailable)income*=Clamp(x.Quality,.25,1);
                pv+=income/Discount(y);terminal=income;
            }
            var finalGrowth=m.BaseModelCode=="royalty_cash"?(1+gt)*(1-(x.ResourceRunoffRate??m.ResourceRunoffRate))-1:gt;
            pv+=terminal*(1+finalGrowth)/((1+ke)*(1+Math.Max(0,x.ForwardDilution))-1-finalGrowth)/Discount(m.ForecastYears);
            return Math.Max(0,pv/shares);
        }
        var explicitCash=!m.IsFinancial&&x.Fcf.HasValue&&x.Sbc.HasValue;
        var marginPeers=peers.Where(p=>p.Revenue>0&&(!explicitCash||p.Fcf.HasValue&&p.Sbc.HasValue)).Select(p=>new{p,Income=explicitCash?SectorValuationPolicy.OwnerCash(p,m):p.NetIncome}).Where(p=>p.Income.HasValue).Select(p=>p.Income!.Value/p.p.Revenue!.Value).ToArray();
        var ownMargin=Ratio(owner,x.Revenue);
        var ownTerminal=ownMargin??0;
        if(m.BaseModelCode=="airline_cash"&&x.NetIncome.HasValue&&x.Revenue>0)
        {
            var ceiling=Math.Max(0,x.NetIncome.Value)/x.Revenue.Value*(x.CashConversionCap??m.CashConversionCap);
            // The input is already annual-anchored and multi-quarter normalized; do not reintroduce a stale trough as the terminal cash basis.
            ownTerminal=ownMargin??0;
        }
        if(m.BaseModelCode=="airline_cash")
        {
            // Sustainable future cash is constrained by common earnings capacity, not a peer's raw FCF spike.
            marginPeers=peers.Where(p=>p.Revenue>0&&p.NetIncome.HasValue).Select(p=>Math.Max(0,p.NetIncome!.Value)/p.Revenue!.Value*(x.CashConversionCap??m.CashConversionCap)).ToArray();
        }
        var terminalMargin=SectorValuationPolicy.Target(ownTerminal,marginPeers,m,x);
        var financialBook=x.Nav??(m.RequireCommonEquity?x.CommonEquity:x.Equity);
        double? financialIncome=x.NetIncome;
        if(m.BaseModelCode is "bdc_nav" or "mortgage_nav")
        {
            financialIncome=m.BaseModelCode=="mortgage_nav"?x.UnitIncome:x.Nii??x.NetIncome;
            if(financialIncome is null && x.NetInterestIncome.HasValue)
            {
                // Net interest is after funding but before operating costs, compensation and tax.
                var cost=x.NonFundingOperatingCost??Math.Abs(x.NetInterestIncome.Value)*m.AssumedOperatingCostRatio;
                financialIncome=(x.NetInterestIncome-cost-(x.Sbc??0))*(1-x.TaxRate);
                Issue("net_interest_proxy","Net interest less operating cost, SBC and tax is used; any unreported operating cost uses the configured assumption.");
            }
        }
        switch(m.BaseModelCode)
        {
            case "bnpl_earnings":
                s.BaseValue=BnplValuationPolicy.Value(x,m,peers,ke,false);
                source="Common earnings after reported funding, credit costs, tax and GAAP SBC; incremental capex above D&A; bounded partial convergence toward eligible peer earnings margins";
                s.BaseFormula=@"V_B=\frac1S\left[\sum_{t=1}^N\frac{R_t(m_t-c)}{((1+k)(1+d))^t}+\frac{R_N(m_N-c)(1+g_{R,\infty})}{(k-g_{R,\infty})((1+k)(1+d))^N}\right],\quad c=\frac{\max(0,CapEx-DA)}{R_0}";
                break;
            case "asset_book":
                if(financialBook.HasValue&&x.Sbc.HasValue)
                {
                    var liquidity=m.FundingTreatment=="financial_nav"?CapitalFundingPolicy.FinancialReinvestment(x,0)+Math.Max(0,-(x.NetIncome??0)-(x.Sbc??0))*m.BookRealisationYears:CapitalFundingPolicy.NetAssetLiquidityReserve(x,m);
                    if(!liquidity.HasValue){Issue("missing_capital_basis","Capex and operating-cash/funding coverage are required for the asset model.");break;}
                    s.BaseFormula=s.BaseFormula.Replace("-SBC", "-R_L-SBC")+@",\quad R_L=\text{capital/funding reserve}";
                    var claim=financialBook.Value*(1-Clamp(m.AssetHaircut+m.BookVolatilityWeight*x.BookVolatility,0,.95))-(x.Sbc??0)*m.FutureSbcReserveYears-liquidity.Value;
                    // Equity is already net of debt; subtracting debt again would double count liabilities.
                    s.BaseValue=Math.Max(0,claim*Math.Pow(1+Clamp(x.BookGrowth,-m.BookGrowthCap,m.BookGrowthCap),m.BookRealisationYears)/(Math.Pow(1+ke,m.BookRealisationYears)*Math.Pow(1+x.ForwardDilution,m.BookRealisationYears)*shares));
                }
                source="Reconciled common NAV, net of liabilities, volatility haircut and future SBC reserve";break;
            case "bank_residual":case "finance_owner":case "bdc_nav":case "mortgage_nav":
                if(financialBook>0&&financialIncome.HasValue&&x.Capex.HasValue&&x.DepreciationAmortization.HasValue)
                {
                    s.BaseValue=SectorValuationPolicy.BankValue(x,m,peers,financialBook.Value,financialIncome.Value,ke,gt,Growth,Discount,false);
                }
                if(!x.Capex.HasValue||!x.DepreciationAmortization.HasValue)Issue("missing_financial_reinvestment","Capex and depreciation are required to reconcile shareholder earnings to distributions after growth investment.");
                source="Common book with after-funding earnings, retained growth and explicit incremental capex";break;
            case "utility_ratebase":
                if(x.RateBase>0&&x.AllowedRoe.HasValue&&x.RegulatedEquityRatio is >0 and <=1&&x.Sbc.HasValue&&x.Capex.HasValue&&x.DepreciationAmortization.HasValue)
                {
                    var book=x.RateBase.Value*x.RegulatedEquityRatio.Value;
                    var allowedFunding=(x.RateBase.Value-book)*(x.AssumedDebtRate??m.AssumedDebtRate);
                    var actualFunding=CapitalFundingPolicy.Rate(x,m)*Math.Max(0,x.Debt??0)+Math.Max(0,x.FundingCostCarry??0);
                    var income=book*x.AllowedRoe.Value-Math.Max(0,actualFunding-allowedFunding)*(1-x.TaxRate); // Do not deduct funding recovered in the allowed return twice.
                    var regulated=Scenario(x,[]);regulated.HistoricalRoe=x.AllowedRoe;
                    s.BaseValue=SectorValuationPolicy.BankValue(regulated,m,[],book,income,ke,gt,Growth,Discount,false);
                }
                else Issue("missing_regulated_basis","Reported rate base, allowed common ROE, regulated equity ratio and SBC are required for the regulated model.");
                source="Regulated equity rate base and allowed after-funding return, less retained growth capital";break;
            case "resource_nav":
                if(x.ResourceNav.HasValue&&x.Sbc.HasValue&&CapitalFundingPolicy.NetAssetLiquidityReserve(x,m).HasValue)s.BaseValue=Math.Max(0,(x.ResourceNav.Value*(1-m.AssetHaircut)-x.Sbc.Value*m.FutureSbcReserveYears-CapitalFundingPolicy.NetAssetLiquidityReserve(x,m)!.Value)/(shares*Math.Pow(1+ke,m.BookRealisationYears)));
                else Issue("missing_resource_nav","A reported project/common resource NAV and SBC reserve are required; missing development economics are not inferred from a single quarter.");
                source="Reported common resource NAV after the configured development haircut and SBC reserve";break;
            case "property_cash":
            default:
                s.BaseValue=CapitalFundingPolicy.BaseValue(x,m,peers,result,ke,gt,Growth,y=>responsive?.MarginWeight(y)??Math.Min(1,y/fade),Discount);
                if(s.BaseValue is null)Issue("missing_capital_basis","A complete capex basis, operating cash, SBC and debt/cash claim are required. FCF or accounting earnings alone do not establish this base model.");
                source="Operating cash before reported interest, less explicit capex, SBC, projected debt interest and debt repayments; interest is charged once";
                s.BaseFormula=@"V_B=\frac1S\left[\sum_{t=1}^N\frac{C_t^{preI}-CapEx_t-SBC_t-(I_t+F_t)(1-\tau)-P_t}{((1+k)(1+d))^t}+\frac{C_{N+1}^{owner}}{(k-g_\infty)((1+k)(1+d))^N}\right]";
                break;
        }
        s.BaseSource=source;
        if(!x.CurrentReportComplete&&m.FundingTreatment=="levered_cash")
        {
            s.BaseValue=null;
            Issue("stale_cash_anchor_suppressed","Cash valuation withheld: the selected filing lacks current cash-flow/capex/SBC coverage. Historical anchors remain disclosed for inspection.");
        }
        if(m.BaseModelCode=="bnpl_earnings")Issue("bnpl_recovery_scenario","This model explicitly assumes bounded partial recovery from common GAAP losses toward eligible BNPL peers over its disclosed forecast horizon. It is not a forecast of already-reported profitability; compare downside and lower-recovery scenarios.");
        if(m.CashConversionCap>0&&m.BaseModelCode!="airline_cash")Issue("earnings_supported_cash","Projected shareholder cash is capped by normalized common earnings capacity. Operating cash movements, including insurance/claims timing, are not assumed to be freely distributable recurring profit.");
        if(x.Rp<.04)Issue("low_equity_risk_premium","The equity risk premium is below 4%. Review required-return sensitivity; this is a model assumption, not an observed company-specific cost of equity.");
        if(x.Debt>0)Issue("funding_schedule_limit","The forecast uses current debt and configured refinancing assumptions. A complete multi-year contractual maturity and lease schedule is not available in the supplied normalized inputs; review refinancing stress before using the estimate.");
        var volume=x.UnitVolume;
        var unitIncome=m.BaseModelCode=="royalty_cash"?x.CommonEarnings:m.UnitModelCode=="franchise_earnings"?SectorValuationPolicy.FranchiseEarnings(x,x.TaxRate,m,x.RAndDNormalizationYears,x.ReplacementAmortizationRatio):x.UnitIncome??(m.IsFinancial?financialIncome:null); // matched-period after-interest, tax and GAAP SBC
        var matching=peers.Where(p=>p.UnitKey==x.UnitKey&&p.UnitVolume>0).Select(p=>new{p,Income=m.UnitModelCode=="franchise_earnings"?SectorValuationPolicy.FranchiseEarnings(p,p.TaxRate,m):p.UnitIncome}).Where(p=>p.Income.HasValue).Select(p=>p.Income!.Value/p.p.UnitVolume!.Value).ToArray();
        if(m.UnitModelCode=="transaction_owner")
        {
            // Transaction margin already includes transaction credit/funding costs. Overhead is explicitly before SBC.
            unitIncome=x.TransactionMargin.HasValue&&x.TransactionOverheadExSbc.HasValue&&x.UnitSbc.HasValue?(x.TransactionMargin-x.TransactionOverheadExSbc-x.UnitSbc)*(1-x.TaxRate):null;
            matching=peers.Where(p=>p.UnitKey==x.UnitKey&&p.UnitVolume>0&&p.TransactionMargin.HasValue&&p.TransactionOverheadExSbc.HasValue&&p.UnitSbc.HasValue).Select(p=>(p.TransactionMargin!.Value-p.TransactionOverheadExSbc!.Value-p.UnitSbc!.Value)*(1-p.TaxRate)/p.UnitVolume!.Value).ToArray();
            if(unitIncome is null)Issue("missing_transaction_basis","Matched transaction margin, non-transaction overhead before SBC, SBC and activity volume are required.");
        }
        if(m.UnitModelCode=="bnpl_unit")
        {
            s.UnitValue=BnplValuationPolicy.Value(x,m,peers,ke,true);s.UnitBasis="GAAP common earnings per matched GMV dollar";
            s.UnitFormula=@"V_U=\frac1S\left[\sum_{t=1}^N\frac{U_te_t}{((1+k)(1+d))^t}+\frac{U_Ne_N(1+g_{U,\infty})}{(k-g_{U,\infty})((1+k)(1+d))^N}\right],\quad e_0=NI_U/U_0";
            if(!x.UnitActivityGrowth.HasValue)s.UnitFormula+=@",\quad U_t=U_0,\quad g_{U,\infty}=0";
            if(s.UnitValue is null)Issue("missing_bnpl_unit_basis","Matched GMV and GAAP common earnings are required; a quarterly transaction margin is never divided by an annual GMV.");
        }
        if(m.UnitModelCode is "bank_distributable" or "utility_distributable")
        {
            var book=x.Nav??x.CommonEquity;
            if(book>0&&x.NetIncome.HasValue)s.UnitValue=SectorValuationPolicy.BankValue(x,m,peers,book.Value,x.NetIncome.Value,ke,gt,Growth,Discount,true);
            else Issue("missing_common_capital","A verified common or tangible-common book claim and common earnings are required; total/preferred equity is not substituted.");
            s.UnitBasis=x.BookBasis.Length>0?x.BookBasis+"_capital":"common_capital";
        }
        else if(m.UnitModelCode!="bnpl_unit"&&volume>0&&unitIncome.HasValue)
        {
            var own=unitIncome.Value/volume.Value;
            var terminalOwn=own; // Historical margins constrain recovery; they are not an automatic higher starting target.
            var target=SectorValuationPolicy.Target(terminalOwn,matching,m,x);
            s.UnitValue=Dcf(unitIncome.Value,own,target,volume.Value,!m.IsFinancial);
            s.UnitBasis=x.UnitKey;
        }
        if(m.UnitModelCode=="book_growth")
        {
            var book=x.Nav??x.Equity;
            if(book.HasValue&&x.Sbc.HasValue)
            {
                var bg=Clamp(x.BookGrowth,-m.BookGrowthCap,m.BookGrowthCap);
                var haircut=Clamp(m.AssetHaircut+m.BookVolatilityWeight*x.BookVolatility,0,.95);
                var claim=Math.Max(0,book.Value*(1-haircut)-x.Sbc.Value*m.FutureSbcReserveYears);
                s.UnitValue=claim*Math.Pow(1+bg,m.ForecastYears)/(shares*Discount(m.ForecastYears));s.UnitBasis="book_dollar_growth";
            }
            else s.UnitValue=null;
        }
        if(m.BaseModelCode=="contract_security"){s.BaseValue=null;s.UnitValue=null;Issue("contract_terms_required","Contractual coupon, redemption or conversion terms must be recorded before valuing this listed claim; issuer common equity cannot be assigned to a preferred or purchase-contract security.");}
        if(responsive is not null)
        {
            var index=1d;
            for(int y=1;y<=m.ForecastYears;y++){index*=1+Growth(y);result.Projections.Add(new(){ReportId=r.ReportId,Year=y,Growth=Growth(y),RevenueIndex=index,MarginWeight=responsive.MarginWeight(y)});}
        }
        if(s.BaseValue.HasValue&&!double.IsFinite(s.BaseValue.Value)||s.UnitValue.HasValue&&!double.IsFinite(s.UnitValue.Value))
        {s.BaseValue=null;s.UnitValue=null;result.Projections.Clear();Issue("nonfinite_forecast","The forecast exceeds the numeric domain; review source units and scenario assumptions.");}
        s.BaseStatus=s.BaseValue.HasValue?"Calculated":"Unavailable: required fundamental observations missing";
        s.UnitStatus=s.UnitValue.HasValue?"Calculated":"Unavailable: coherent unit volume or shareholder earnings missing";
        s.MidpointValue=s.BaseValue.HasValue&&s.UnitValue.HasValue?(s.BaseValue+s.UnitValue)/2:null;
        s.OverallStatus=s.MidpointValue.HasValue?"Calculated":"Data incomplete";
        if(s.BaseValue==0&&s.UnitValue==0&&s.MidpointValue.HasValue){s.OverallStatus="Calculated: non-positive modeled equity";Issue("non_positive_equity_value","The available cash and earnings models produce no positive equity value under the selected assumptions. Zero is a calculated equity floor, not missing data or a statement that the traded security has no option value.");}
        if(!x.CurrentReportComplete){s.MidpointValue=null;s.OverallStatus="Data incomplete";Issue("incomplete_report","Current-report financial data is incomplete. Available component models are retained separately; no midpoint estimate is produced.");}
        if(result.CapitalProjections.Count>0 && s.BaseValue>0)
        {
            var explicitPv=result.CapitalProjections.Sum(p=>p.ShareholderCash/p.DiscountFactor);
            var terminalShare=1-explicitPv/(s.BaseValue.Value*shares);
            if(terminalShare>.75)Issue("terminal_value_concentration",$"Terminal cash contributes approximately {terminalShare:P0} of the base value. Review return, growth and sustainable-margin sensitivities; this is not independent confirmation from two models.");
        }
        if(x.NoncontrollingInterest>0&&x.Assets>0&&x.NoncontrollingInterest/x.Assets>.01)Issue("minority_cash_claim","Consolidated cash flows may include material noncontrolling interests. Common earnings retain their reported claim, but cash distributions and acquisition obligations require review before treating consolidated cash as wholly distributable.");
        if(x.ForwardDilution>.15)Issue("high_dilution_assumption","Additional recurring annual dilution exceeds 15%. Review issuance identity and proceeds before using this scenario.");
        return result;
    }
    public static ValuationInputs Scenario(ValuationInputs original,Dictionary<string,double> changes)
    {
        var x=new ValuationInputs();foreach(var p in typeof(ValuationInputs).GetProperties())p.SetValue(x,p.GetValue(original));
        var allowed=new Dictionary<string,(string,double,double)>{["fundingCostCarry"]=("FundingCostCarry",0,1e15),["debtCostRate"]=("DebtCostRate",0,1),["growthCapexFadeYears"]=("GrowthCapexFadeYears",1,30),["maintenanceCapexFloor"]=("MaintenanceCapexFloor",0,1),["debtRepaymentFraction"]=("DebtRepaymentFraction",0,1),["unitActivityGrowth"]=("UnitActivityGrowth",-.95,10),["unitMarginRecoveryCap"]=("UnitMarginRecoveryCap",0,.2),["rf"]=("Rf",.001,.3),["rp"]=("Rp",0,.3),["revenueGrowth"]=("RevenueGrowth",-.95,100),["latestGrowth"]=("LatestGrowth",-.95,100),["growthMomentum"]=("GrowthMomentum",-100,100),["growthCapture"]=("GrowthCapture",.05,1.5),["growthPersistenceYears"]=("GrowthPersistenceYears",0,15),["growthFadeYears"]=("GrowthFadeYears",1,20),["marginPersistenceYears"]=("MarginPersistenceYears",0,15),["marginFadeYears"]=("MarginFadeYears",1,20),["growthAccelerationResponse"]=("GrowthAccelerationResponse",0,2),["growthDecelerationResponse"]=("GrowthDecelerationResponse",0,3),["growthDurationSensitivity"]=("GrowthDurationSensitivity",0,20),["forwardDilution"]=("ForwardDilution",0,1),["profitabilityRecoveryRatio"]=("ProfitabilityRecoveryRatio",0,1),["maximumMarginRecovery"]=("MaximumMarginRecovery",0,1),["cashConversionCap"]=("CashConversionCap",0,3),["rAndDNormalizationYears"]=("RAndDNormalizationYears",1,20),["replacementAmortizationRatio"]=("ReplacementAmortizationRatio",0,1),["resourceRunoffRate"]=("ResourceRunoffRate",0,.9),["rateBase"]=("RateBase",0,1e15),["allowedRoe"]=("AllowedRoe",0,1),["regulatedEquityRatio"]=("RegulatedEquityRatio",.01,1),["resourceNav"]=("ResourceNav",0,1e15),["transactionMargin"]=("TransactionMargin",-1e15,1e15),["transactionOverheadExSbc"]=("TransactionOverheadExSbc",0,1e15),["intangibleAmortization"]=("IntangibleAmortization",0,1e15),["acquiredIprd"]=("AcquiredIprd",0,1e15),["cfo"]=("Cfo",-1e15,1e15),["capex"]=("Capex",0,1e15),["debtPaydownYears"]=("DebtPaydownYears",1,30),["targetNetDebtEbitda"]=("TargetNetDebtEbitda",0,10),["debtRefinanceFraction"]=("DebtRefinanceFraction",0,1),["assumedDebtRate"]=("AssumedDebtRate",0,.5),["quality"]=("Quality",.25,1),["bookGrowth"]=("BookGrowth",-.8,1),["bookVolatility"]=("BookVolatility",0,10),["revenue"]=("Revenue",0,1e15),["netIncome"]=("NetIncome",-1e15,1e15),["fcf"]=("Fcf",-1e15,1e15),["sbc"]=("Sbc",0,1e15),["equity"]=("Equity",-1e15,1e15),["unitVolume"]=("UnitVolume",0,1e16),["unitIncome"]=("UnitIncome",-1e15,1e15),["interestExpense"]=("InterestExpense",0,1e15),["debt"]=("Debt",0,1e15),["cash"]=("Cash",0,1e15),["ebitda"]=("Ebitda",-1e15,1e15)};
        var financialChanges=changes.Where(kv=>kv.Key!="unitMargin").ToDictionary(kv=>kv.Key,kv=>kv.Value);
        foreach(var (key,v) in financialChanges){if(!allowed.TryGetValue(key,out var rule)||!double.IsFinite(v)||v<rule.Item2||v>rule.Item3)throw new ArgumentException("Invalid scenario input: "+key);typeof(ValuationInputs).GetProperty(rule.Item1)!.SetValue(x,v);}
        if(changes.ContainsKey("latestGrowth")&&original.LatestGrowth.HasValue&&original.LatestGrowthWeight.HasValue)
        {
            var delta=x.LatestGrowth!.Value-original.LatestGrowth.Value;
            if(!changes.ContainsKey("revenueGrowth"))x.RevenueGrowth=original.RevenueGrowth+original.LatestGrowthWeight.Value*delta;
            if(!changes.ContainsKey("growthMomentum"))x.GrowthMomentum=original.GrowthMomentum+delta;
        }
        if(changes.ContainsKey("revenue")&&x.UnitKey=="revenue_dollar")x.UnitVolume=x.Revenue;
        if((changes.ContainsKey("unitVolume")||changes.ContainsKey("revenue")&&x.UnitKey=="revenue_dollar")&&original.UnitVolume>0&&!changes.ContainsKey("unitIncome"))x.UnitIncome=original.UnitIncome*x.UnitVolume/original.UnitVolume;
        if(changes.TryGetValue("unitMargin",out var margin)){if(!double.IsFinite(margin)||margin< -2||margin>2)throw new ArgumentException("Invalid unit margin");x.UnitIncome=margin*x.UnitVolume;}
        if(changes.ContainsKey("netIncome")){if(original.CommonEarnings.HasValue)x.CommonEarnings=x.NetIncome;if(!changes.ContainsKey("unitIncome")&&!changes.ContainsKey("unitMargin"))x.UnitIncome=x.NetIncome;}
        if(changes.ContainsKey("sbc")&&original.Sbc.HasValue)
        {
            var delta=x.Sbc!.Value-original.Sbc.Value;
            if(!changes.ContainsKey("netIncome"))x.NetIncome-=delta*(1-original.TaxRate);
            x.CommonEarnings-=delta*(1-original.TaxRate);
            if(!changes.ContainsKey("unitIncome")&&!changes.ContainsKey("unitMargin")&&!changes.ContainsKey("netIncome"))x.UnitIncome-=delta*(1-original.TaxRate);
            x.UnitSbc=original.Sbc>0?original.UnitSbc*x.Sbc/original.Sbc:original.UnitSbc+delta;

        }
        if(changes.ContainsKey("unitVolume")&&original.UnitVolume>0&&original.TransactionMargin.HasValue&&!changes.ContainsKey("transactionMargin"))x.TransactionMargin=original.TransactionMargin*x.UnitVolume/original.UnitVolume;
        if(changes.ContainsKey("equity")&&original.Nav.HasValue)x.Nav=x.Equity;
        if(changes.ContainsKey("assumedDebtRate")&&!changes.ContainsKey("debtCostRate")&&!original.ReportedDebtRate.HasValue)x.DebtCostRate=x.AssumedDebtRate;
        // Legacy API alias: an explicit future annual financing expense, not a
        // restatement of the historical P&L or the CFO add-back.
        if(changes.ContainsKey("interestExpense")){
            if(x.Debt is not >0)throw new ArgumentException("A positive scenario debt balance is required for an annual funding-expense override");
            x.DebtCostRate=changes["interestExpense"]/x.Debt;x.InterestExpense=original.InterestExpense;
        }
        if(changes.Keys.Any(k=>new[]{"fundingCostCarry","debtCostRate","interestExpense","debt","assumedDebtRate"}.Contains(k)))
        {
            double Rate(ValuationInputs v)=>Math.Max(0,v.DebtCostRate??v.ReportedDebtRate??v.AssumedDebtRate??.06);
            var delta=(Rate(x)*Math.Max(0,x.Debt??0)+Math.Max(0,x.FundingCostCarry??0)-Rate(original)*Math.Max(0,original.Debt??0)-Math.Max(0,original.FundingCostCarry??0))*(1-original.TaxRate);
            if(!changes.ContainsKey("netIncome"))x.NetIncome-=delta;
            if(!changes.ContainsKey("unitIncome")&&!changes.ContainsKey("unitMargin")&&!changes.ContainsKey("netIncome"))x.UnitIncome-=delta;
            // Historical CFO/FCF and their expensed interest stay frozen. The cash
            // projection separately charges the scenario rate on projected debt once.
        }
        if(changes.ContainsKey("capex"))x.CapitalCoverageVerified=true; // Explicit scenario assumption, never a new reported fact.
        if(changes.ContainsKey("fcf")&&!changes.ContainsKey("cfo")&&x.Capex.HasValue)x.Cfo=x.Fcf+x.Capex+(x.FinancingInterestPaid??0);
        else if((changes.ContainsKey("cfo")||changes.ContainsKey("capex"))&&!changes.ContainsKey("fcf"))x.Fcf=x.Cfo-x.Capex-(x.FinancingInterestPaid??0);
        if(x.Revenue>0&&original.Revenue>0)
        {
            double? CashMargin(ValuationInputs v)=>v.Fcf.HasValue&&v.Sbc.HasValue?(v.Fcf-v.Sbc)/v.Revenue:null;
            if(changes.Keys.Any(k=>new[]{"netIncome","sbc","fundingCostCarry","debtCostRate","interestExpense","debt","assumedDebtRate","revenue"}.Contains(k)))
            {
                var delta=x.NetIncome/x.Revenue-original.NetIncome/original.Revenue;
                x.HistoricalMargin=original.HistoricalMargin+delta;
                var book=original.Nav??original.CommonEquity??original.Equity;if(book>0)x.HistoricalRoe=original.HistoricalRoe+(x.NetIncome-original.NetIncome)/book;
                x.HistoricalFranchiseMargin=original.HistoricalFranchiseMargin+delta;
            }
            if(changes.Keys.Any(k=>new[]{"unitIncome","unitMargin","netIncome","sbc","fundingCostCarry","debtCostRate","interestExpense","debt","assumedDebtRate","revenue","unitVolume"}.Contains(k)))
                x.HistoricalUnitMargin=(original.HistoricalUnitMargin??original.HistoricalMargin)+(x.UnitIncome/x.UnitVolume-original.UnitIncome/original.UnitVolume);
            if(changes.Keys.Any(k=>new[]{"fcf","cfo","capex","sbc","interestExpense","debt","revenue"}.Contains(k)))
            {
                x.HistoricalOwnerCashMargin=original.HistoricalOwnerCashMargin+CashMargin(x)-CashMargin(original);
                x.HistoricalCfoMargin=original.HistoricalCfoMargin+x.Cfo/x.Revenue-original.Cfo/original.Revenue;
                x.HistoricalCapexMargin=original.HistoricalCapexMargin+x.Capex/x.Revenue-original.Capex/original.Revenue;
            }
        }
        return x;
    }
}
