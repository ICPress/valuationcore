namespace Platform.Valuation;
public static class SensitivityCalculator
{
    public static List<ValuationSensitivity> Build(ValuationCalculation result,ModelDefinition model,List<ValuationInputs> peers)
    {
        var rows=new List<ValuationSensitivity>();if(result.Snapshot.MidpointValue is not double baseline)return rows;
        foreach(var a in result.Assumptions.Where(a=>a.Editable&&a.NumericValue.HasValue))
        {
            var value=a.NumericValue!.Value;
            var (label,shock)=a.AssumptionKey switch {
                "rf"=>("Risk-free return +1 pp",value+.01),"rp"=>("Risk premium +1 pp",value+.01),
                "revenueGrowth"=>("Forecast activity growth −1 pp",value-.01),
                "latestGrowth"=>("Latest reported growth −10 pp",Math.Max(-.95,value-.10)),
                "growthMomentum"=>("Growth momentum −10 pp",value-.10),
                "growthCapture"=>("Growth capture +0.10",Math.Min(1.5,value+.10)),
                "growthPersistenceYears"=>("High-growth persistence +1 year",Math.Min(15,value+1)),
                "growthFadeYears"=>("Growth fade +1 year",Math.Min(20,value+1)),
                "marginFadeYears"=>("Margin fade +1 year",Math.Min(20,value+1)),
                "forwardDilution"=>("Additional dilution +1 pp",value+.01),
                "interestExpense"=>("Reported interest expense +10%",value*1.1),
                "sbc"=>("Stock compensation +10%",value*1.1),
                "revenue"=>("Revenue +10%",value*1.1),
                "unitMargin"=>("Shareholder unit margin +1 pp",value+.01),
                "quality"=>("Cash earnings quality −5 pp",Math.Max(.25,value-.05)),
                _=>("",value)};
            if(label.Length==0||value==shock)continue;
            ValuationInputs x;
            try{x=ValuationEngine.Scenario(result.Inputs,new(){{a.AssumptionKey,shock}});}catch(ArgumentException){continue;}
            var s=result.Snapshot;
            var fair=new ValuationEngine().Calculate(new(){StockTickerId=s.StockTickerId},new(){ReportId=s.ReportId},x,model,peers,s.ShareBasisDate).Snapshot.MidpointValue;
            if(fair.HasValue)rows.Add(new(){ReportId=s.ReportId,MetricKey=a.AssumptionKey,Label=label,BaselineInput=value,ScenarioInput=shock,MidpointChange=fair.Value-baseline});
        }
        return rows;
    }
}
