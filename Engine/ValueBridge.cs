namespace Platform.Valuation;
public static class ValueBridge
{
    public static List<ValuationContribution> Build(ValuationCalculation result,ModelDefinition model,IReadOnlyList<ValuationInputs> peers)
    {
        if(!result.Snapshot.MidpointValue.HasValue)return [];
        var x=result.Inputs.Sbc.HasValue?ValuationEngine.Scenario(result.Inputs,new(){{"sbc",0}}):ValuationEngine.Scenario(result.Inputs,[]);var m=new ModelDefinition();
        foreach(var p in typeof(ModelDefinition).GetProperties())p.SetValue(m,p.GetValue(model));
        x.RevenueGrowth=result.Inputs.RevenueGrowth.HasValue?0:null;x.GrowthSlowdown=0;x.Sbc=result.Inputs.Sbc.HasValue?0:null;x.Quality=1;x.ForwardDilution=0;
        if(SemiconductorGrowthPolicy.Applies(model)){x.GrowthMomentum=0;x.GrowthPersistenceYears=0;}
        x.BookGrowth=0;x.BookVolatility=0;m.AssetHaircut=0;m.PeerWeight=0;x.ProfitabilityRecoveryRatio=0;m.MissingFundingPremium=0;m.LeveragePremiumPerTurn=0;m.DebtCostPremiumWeight=0;
        var funding=model.BaseModelCode!="asset_book"&&(CapitalFundingPolicy.Interest(result.Inputs).HasValue||result.Inputs.Debt>0);
        if(funding)
        {
            var interest=CapitalFundingPolicy.Interest(result.Inputs)??result.Inputs.FundingInterestReference??(result.Inputs.AssumedDebtRate??model.AssumedDebtRate)*Math.Max(0,result.Inputs.Debt??0);
            var addback=interest*(1-result.Inputs.TaxRate);
            x.NetIncome+=addback;x.Fcf+=addback;x.UnitIncome+=addback;
            x.Cfo+=addback;if(x.Revenue>0)x.HistoricalCfoMargin+=addback/x.Revenue;
            x.InterestExpense=0;x.ReportedDebtRate=0;x.DebtCostRate=0;x.FundingCostCarry=0;
        }
        var capital=x.Capex.HasValue;
        if(capital){x.Capex=0;x.HistoricalCapexMargin=0;x.DebtPaydownYears=1e12;x.DebtRefinanceFraction=1;}
        var engine=new ValuationEngine();
        double Eval()=>engine.Calculate(new(){StockTickerId=result.Snapshot.StockTickerId},new(){ReportId=result.Snapshot.ReportId},x,m,peers,result.Snapshot.ShareBasisDate).Snapshot.MidpointValue??0;
        var previous=Eval();var rows=new List<ValuationContribution>{new(){ReportId=result.Snapshot.ReportId,Position=0,Label="Reported earnings / net assets",Value=previous}};
        void Step(string label,Action apply,string description=""){apply();var value=Eval();rows.Add(new(){ReportId=result.Snapshot.ReportId,Position=rows.Count,Label=label,Value=value-previous,Description=description});previous=value;}
        var actual=result.Inputs;
        if(model.BaseModelCode!="asset_book"){
            if(actual.RevenueGrowth.HasValue){Step("Forecast activity growth",()=>x.RevenueGrowth=actual.RevenueGrowth,actual.GrowthSource);if(SemiconductorGrowthPolicy.Applies(model)){
                Step("Growth acceleration / slowdown",()=>x.GrowthMomentum=actual.GrowthMomentum,"Latest reported growth relative to previous up to two rates changes the starting growth and, on slowdown, its duration.");
                Step("High-growth persistence",()=>x.GrowthPersistenceYears=actual.GrowthPersistenceYears,"Explicit high-growth hold before the growth fade; shortened continuously by measured slowdown.");
            }else Step("Historical growth slowdown",()=>x.GrowthSlowdown=actual.GrowthSlowdown);}
            Step("Comparable profitability",()=>{m.PeerWeight=model.PeerWeight;x.ProfitabilityRecoveryRatio=actual.ProfitabilityRecoveryRatio;});
            if(!model.IsFinancial&&actual.Cfo.HasValue&&actual.NetIncome>0)Step("Cash earnings quality",()=>x.Quality=actual.Quality);
        }
        if(capital)Step("Capital investment",()=>{x.Capex=actual.Capex;x.HistoricalCapexMargin=actual.HistoricalCapexMargin;},"Explicit annual capital expenditure, separate from earnings and funding; negative cash is retained.");
        if(capital&&actual.Debt>0)Step("Debt principal repayment",()=>{x.DebtPaydownYears=actual.DebtPaydownYears;x.DebtRefinanceFraction=actual.DebtRefinanceFraction;},"Repaying excess/maturing debt reduces common cash distributions and future outstanding debt.");
        if(actual.Sbc.HasValue)Step("Stock compensation",()=>x=ValuationEngine.Scenario(x,new(){{"sbc",actual.Sbc.Value}}));
        if(funding)Step("Debt funding cost (after tax)",()=>{x.NetIncome=actual.NetIncome;x.Fcf=actual.Fcf;x.UnitIncome=actual.UnitIncome;x.Cfo=actual.Cfo;x.HistoricalCfoMargin=actual.HistoricalCfoMargin;x.InterestExpense=actual.InterestExpense;x.ReportedDebtRate=actual.ReportedDebtRate;x.DebtCostRate=actual.DebtCostRate;x.FundingCostCarry=actual.FundingCostCarry;},"I(1−τ): restores the reported or explicitly assumed financing rate and projected interest on remaining debt. Historical CFO is reconciled to the same before-interest basis, so interest is charged once. Contributions are ordered counterfactuals, not independent additive sensitivities.");
        if((!model.IsFinancial||model.BaseModelCode=="asset_book")&&actual.Ebitda>0&&actual.Debt.HasValue&&actual.Cash.HasValue)Step("Net-debt leverage premium",()=>m.LeveragePremiumPerTurn=model.LeveragePremiumPerTurn);
        if((!model.IsFinancial||model.BaseModelCode=="asset_book")&&actual.Debt>0)Step("Cost-of-debt premium",()=>m.DebtCostPremiumWeight=model.DebtCostPremiumWeight,"Additional funding-risk premium above the configured debt-rate reference. Zero means no extra premium; reported interest can still reduce earnings.");
        if(!model.IsFinancial&&actual.Debt>0&&(!actual.Cash.HasValue||actual.Ebitda is not >0))Step("Incomplete funding uncertainty",()=>m.MissingFundingPremium=model.MissingFundingPremium,"Configured uncertainty premium when reported net-leverage inputs are incomplete.");
        if(model.BaseModelCode=="asset_book"){
            Step("Asset haircut",()=>m.AssetHaircut=model.AssetHaircut);
            Step("Book volatility reserve",()=>x.BookVolatility=actual.BookVolatility);
            Step("Reported book growth",()=>x.BookGrowth=actual.BookGrowth);
        }
        Step("Additional dilution",()=>x.ForwardDilution=actual.ForwardDilution);
        var residual=result.Snapshot.MidpointValue.Value-previous;
        if(Math.Abs(residual)>1e-8)rows.Add(new(){ReportId=result.Snapshot.ReportId,Position=rows.Count,Label="Remaining model interactions",Value=residual});
        return rows;
    }
}
