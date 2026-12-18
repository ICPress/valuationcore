namespace Platform.Valuation;

// Valuation-only defaults. These methods return calculation settings/source
// candidates; they never insert, update or repair ingestion-owned observations.
public static class ValuationReadPolicy
{
    static readonly HashSet<string> ManagedCareSymbols = new(StringComparer.OrdinalIgnoreCase)
        { "CVS", "CI", "CNC", "UNH", "HUM", "ELV", "MOH", "ALHC", "OSCR" };

    public static ModelDefinition Model(TickerIdentity ticker, ModelDefinition stored)
    {
        if(ticker.CountryCode!="US" || !ManagedCareSymbols.Contains(ticker.TickerSymbol)
            || stored.ModelId is not ("sector_34" or "healthcare_managed_care"))return stored;
        var model=new ModelDefinition();
        foreach(var p in typeof(ModelDefinition).GetProperties().Where(p=>p.CanWrite))p.SetValue(model,p.GetValue(stored));
        model.ModelId="healthcare_managed_care";
        model.Name="Managed care and integrated payer/PBM";
        model.CashConversionCap=1;
        model.MaximumMarginRecovery=Math.Min(.005,model.MaximumMarginRecovery);
        model.UnitMarginRecoveryCap=Math.Min(.005,model.UnitMarginRecoveryCap);
        model.Description="Managed care and integrated payer/PBM. Current normalized common earnings constrain distributable cash after debt principal repayment. Claims/float timing is not treated as recurring shareholder profit. No automatic upward margin recovery.";
        return model;
    }

    public static List<MetricAlias> Sources(IEnumerable<MetricAlias> configured)
    {
        var aliases=configured.ToList();
        void Fallback(string field,string kind,string key,string unit,string context,int priority,double multiplier=1)
        {
            if(!aliases.Any(a=>a.FieldKey==field&&a.SourceKind==kind&&a.AliasKey==key&&a.UnitCode==unit))
                aliases.Add(new(){FieldKey=field,SourceKind=kind,AliasKey=key,UnitCode=unit,ContextKind=context,Priority=priority,Multiplier=multiplier});
        }
        Fallback("Cash","fact","Cash","USD","instant",990);
        Fallback("Sbc","fact","AllocatedShareBasedCompensationExpense","USD","flow",990);
        Fallback("ReportedGmvGrowth","metric","gmv_growth_rate","%","rate",990,.01);
        Fallback("Gmv","fact","GrossMerchandiseVolume","USD","flow",990);
        return aliases;
    }
}
