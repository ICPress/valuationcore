namespace Platform.Valuation;

// All coefficients are stored in valuation_model and copied into the typed scenario inputs.
public static class SectorValuationPolicy
{
    public static double Median(IEnumerable<double> values)
    {
        var a=values.Order().ToArray();return a.Length==0?0:a.Length%2==0?(a[a.Length/2-1]+a[a.Length/2])/2:a[a.Length/2];
    }
    public static double? FranchiseEarnings(FinancialValues v,double tax,ModelDefinition m,double? years=null,double? replacement=null)
    {
        if(!v.NetIncome.HasValue)return null;
        // GAAP earnings already expense SBC and interest. Capitalize only observed acquired R&D,
        // with an explicit replacement reserve; never add forecast pipeline revenue or remove recurring R&D.
        var horizon=Math.Max(1,years??m.RAndDNormalizationYears);
        var reserve=Math.Clamp(replacement??m.ReplacementAmortizationRatio,0,1);
        return v.NetIncome+(Math.Max(0,v.AcquiredIprd??0)*(1-1/horizon)+Math.Max(0,v.IntangibleAmortization??0)*(1-reserve))*(1-tax);
    }
    public static double Target(double current,IEnumerable<double> comparable,ModelDefinition m,ValuationInputs x)
        =>Target(current,comparable,m,x,x.HistoricalUnitMargin??x.HistoricalMargin);
    public static double Target(double current,IEnumerable<double> comparable,ModelDefinition m,ValuationInputs x,double? history)
    {
        if(!double.IsFinite(current))return current;
        // Current normalized economics are the anchor. Stronger history cannot
        // bypass the recovery budget; weaker demonstrated history is retained.
        var own=history.HasValue&&double.IsFinite(history.Value)?Math.Min(current,history.Value):current;
        var values=comparable.Where(double.IsFinite).ToArray();
        if(values.Length<m.MinimumPeers)return own;
        var benchmark=Median(values);
        if(benchmark<=own)
            return own+Math.Clamp(m.PeerWeight,0,1)*(benchmark-own);
        // Normalized inputs default this to zero. A user must explicitly request
        // recovery; even then history, a small absolute cap and a relative cap apply.
        var requested=Math.Clamp(x.ProfitabilityRecoveryRatio??0,0,1);
        if(requested==0||!history.HasValue||!double.IsFinite(history.Value)||history.Value<=current||current<=0)return own;
        var cap=Math.Min(.005,Math.Max(0,x.MaximumMarginRecovery??m.MaximumMarginRecovery));
        cap=Math.Min(cap,current*.10);
        var supported=Math.Min(benchmark-current,history.Value-current);
        return Math.Min(current+Math.Min(cap,requested*Math.Max(0,supported)),Math.Max(current,m.TerminalMarginCap));
    }

    public static double? OwnerCash(ValuationInputs x,ModelDefinition m)
    {
        var cash=x.Fcf.HasValue&&x.Sbc.HasValue?x.Fcf-x.Sbc:m.BaseModelCode=="royalty_cash"?x.CommonEarnings:x.NetIncome;
        if(m.BaseModelCode=="royalty_cash"&&x.Fcf.HasValue&&x.Sbc.HasValue)
        {
            // FCF is before distributions to preferred holders; common GAAP earnings already charge them.
            if(!x.PreferredDividends.HasValue)return null;
            cash-=x.PreferredDividends;
        }
        if(m.BaseModelCode=="airline_cash"&&cash.HasValue)
        {
            if(!x.NetIncome.HasValue)return null;
            cash=Math.Min(cash.Value,Math.Max(0,x.NetIncome.Value)*(x.CashConversionCap??m.CashConversionCap));
        }
        return cash;
    }
    public static double BankValue(ValuationInputs x,ModelDefinition m,IReadOnlyList<ValuationInputs> peers,double book,double income,double ke,double terminalGrowth,Func<int,double> growth,Func<int,double> discount,bool secondary)
    {
        var initial=income/book;
        // Match common/tangible common claims before comparing ROE; no preferred capital is assigned to common shares.
        var own=Math.Min(initial,x.HistoricalRoe??initial); // No automatic historical-ROE rebound.
        var matching=peers.Where(p=>p.BookBasis==x.BookBasis&&(p.Nav??p.CommonEquity)>0&&p.NetIncome.HasValue)
            .Select(p=>p.NetIncome!.Value/(p.Nav??p.CommonEquity)!.Value).ToArray();
        var target=own; // Common-book ROE is not comparable to an earnings/revenue margin.
        target=Math.Clamp(target,Math.Min(m.TerminalRoeFloor,initial),m.TerminalRoeCap);
        var n=Math.Max(1,m.ForecastYears);var fade=Math.Max(1,m.GrowthFadeYears);var pv=0d;var b=book;
        for(int y=1;y<=n;y++)
        {
            var roe=initial+(target-initial)*Math.Min(1,y/fade);
            var bg=Math.Clamp(growth(y),0,Math.Max(0,roe));
            // Both legs retain the actual common capital required by their growth path.
            var incremental=secondary?0:CapitalFundingPolicy.FinancialReinvestment(x,b*bg,y,m)??0;
            pv+=(b*roe-b*bg-incremental)/discount(y);b*=1+bg;
        }
        var gt=Math.Clamp(terminalGrowth,0,Math.Max(0,target));
        pv+=b*(target-gt)/((1+ke)*(1+Math.Max(0,x.ForwardDilution))-1-gt)/discount(n);
        return Math.Max(0,pv/x.Shares!.Value);
    }
}
