namespace Platform.Valuation;

public static class ComparisonPeerSelector
{
    public static List<ValuationCalculation> Select(ValuationCalculation focus,IEnumerable<ValuationCalculation> mappedCandidates)
        // Candidates come exclusively from the current stock_ticker_peer mapping.
        // Keep configured columns even when a peer has no compatible observation:
        // missing ratios display as unavailable, without substituting another issuer.
        =>mappedCandidates.Where(p=>p.Snapshot.StockTickerId!=focus.Snapshot.StockTickerId)
            .DistinctBy(p=>p.Snapshot.StockTickerId).Take(3).ToList();
}
