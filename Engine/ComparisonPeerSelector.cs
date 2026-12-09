namespace Platform.Valuation;

public static class ComparisonPeerSelector
{
    // Growth and dilution can be defaulted in incomplete reports; they do not prove financial coverage.
    static HashSet<string> Available(ValuationCalculation value)=>value.Ratios
        .Where(r=>r.MetricKey is not ("growth" or "dilution")&&r.Value.HasValue&&double.IsFinite(r.Value.Value))
        .Select(r=>r.MetricKey).ToHashSet(StringComparer.Ordinal);
    public static List<ValuationCalculation> Select(ValuationCalculation focus,IEnumerable<ValuationCalculation> orderedCandidates)
    {
        var available=Available(focus);if(available.Count==0)return [];
        var minimum=Math.Min(available.Count,Math.Max(3,(int)Math.Ceiling(available.Count*.5)));
        return orderedCandidates.DistinctBy(p=>p.Snapshot.StockTickerId)
            .Where(p=>p.Snapshot.StockTickerId!=focus.Snapshot.StockTickerId
                &&p.Snapshot.ModelVersion==focus.Snapshot.ModelVersion
                &&(focus.Inputs.PeerClass.Length==0||p.Inputs.PeerClass==focus.Inputs.PeerClass)
                &&p.Snapshot.FiledDate<=focus.Snapshot.FiledDate
                &&p.Snapshot.PeriodEndDate<=focus.Snapshot.PeriodEndDate
                &&(focus.Snapshot.PeriodEndDate-p.Snapshot.PeriodEndDate).TotalDays<=460
                &&Available(p).Count(available.Contains)>=minimum).Take(3).ToList();
    }
}
