using MySql.Data.MySqlClient;
using System.Reflection;
namespace Platform.Valuation;

public sealed class FinancialRepository(MySqlConnection connection)
{
    public Dictionary<long,List<ValuationIssue>> InputIssues {get;}=[];
    CurrencyRateBook? currencyBook;
    async Task<CurrencyRateBook> Currencies()
    {
        if(currencyBook is not null)return currencyBook;
        var cfg=await Configuration();var enabled=await SqlStore.Query<CurrencyConfiguration>(connection,"SELECT * FROM valuation_currency_config WHERE enabled=1");
        var rates=await SqlStore.Query<CurrencyRate>(connection,"SELECT * FROM valuation_currency_rate ORDER BY currency_code,rate_date");
        return currencyBook=new(rates,cfg.FxEnabled?enabled.Select(c=>c.CurrencyCode):[],cfg.FxMaximumGapDays);
    }
    public async Task<RuntimeConfiguration> Configuration()=> (await SqlStore.Query<RuntimeConfiguration>(connection,"SELECT * FROM valuation_runtime_config WHERE id=1")).Single();
    public async Task<List<TickerIdentity>> Tickers()=>await SqlStore.Query<TickerIdentity>(connection,@"SELECT t.stock_ticker_id,t.ticker_symbol,t.exchange_code,t.country_code,t.entity_name,t.has_sec_filings,t.created_at,g.group_id,g.name group_name, (SELECT MIN(period_end_date) FROM financial_report r WHERE r.stock_ticker_id=t.stock_ticker_id) oldest_report_start FROM stock_ticker t LEFT JOIN stock_ticker_group_relation gr USING(stock_ticker_id) LEFT JOIN stock_ticker_group g USING(group_id)");
    public async Task<TickerIdentity?> Ticker(long id)
    {
        var active=(await SqlStore.Query<TickerIdentity>(connection,@"SELECT t.stock_ticker_id,t.ticker_symbol,t.exchange_code,t.country_code,t.entity_name,t.has_sec_filings,t.created_at,g.group_id,g.name group_name FROM stock_ticker t LEFT JOIN stock_ticker_group_relation gr USING(stock_ticker_id) LEFT JOIN stock_ticker_group g USING(group_id) WHERE t.stock_ticker_id=@id",null,("@id",id))).FirstOrDefault();
        return active??(await SqlStore.Query<TickerIdentity>(connection,"SELECT * FROM stock_ticker_archived WHERE stock_ticker_id=@id",null,("@id",id))).FirstOrDefault();
    }
    public async Task<List<FinancialReport>> Reports(long id)=>await SqlStore.Query<FinancialReport>(connection,"SELECT * FROM financial_report WHERE stock_ticker_id=@id ORDER BY period_end_date,filed_date,report_id",null,("@id",id));
    public async Task<List<long>> PeerIds(long id)
    {
        var explicitPeers=await SqlStore.Query<PeerIdRow>(connection,"SELECT DISTINCT stock_ticker_id id FROM valuation_peer_group_member WHERE peer_group_id IN (SELECT peer_group_id FROM valuation_peer_group_member WHERE stock_ticker_id=@id)",null,("@id",id));
        if(explicitPeers.Count>0)return explicitPeers.Select(p=>p.Id).Append(id).Distinct().Order().ToList();
        // Each declared primary+peers is one non-directional cohort; reverse browsing retains co-peers.
        var rows=await SqlStore.Query<PeerIdRow>(connection,@"SELECT DISTINCT p2.stock_ticker_id_peer_id id FROM stock_ticker_peer p1 JOIN stock_ticker_peer p2 ON p2.stock_ticker_id=p1.stock_ticker_id WHERE p1.stock_ticker_id=@id OR p1.stock_ticker_id_peer_id=@id
          UNION SELECT DISTINCT p.stock_ticker_id id FROM stock_ticker_peer p WHERE p.stock_ticker_id=@id OR p.stock_ticker_id_peer_id=@id",null,("@id",id));
        return rows.Select(v=>v.Id).Append(id).Distinct().Order().ToList();
    }
    public async Task<List<TickerIdentity>> ComparablePeers(long subjectId,int limit=3)
        =>(await MappedComparisonPeers(subjectId)).Take(Math.Clamp(limit,0,3)).ToList();
    async Task<List<TickerIdentity>> MappedComparisonPeers(long subjectId)
    {
        // The declared primary and all of its mapped peers form a non-directional cohort.
        var mapped=await SqlStore.Query<PeerIdRow>(connection,@"SELECT DISTINCT p2.stock_ticker_id_peer_id id FROM stock_ticker_peer p1 JOIN stock_ticker_peer p2 ON p2.stock_ticker_id=p1.stock_ticker_id WHERE p1.stock_ticker_id=@id OR p1.stock_ticker_id_peer_id=@id
            UNION SELECT stock_ticker_id id FROM stock_ticker_peer WHERE stock_ticker_id=@id OR stock_ticker_id_peer_id=@id",null,("@id",subjectId));
        var subject=await Ticker(subjectId);var candidates=new List<TickerIdentity>();
        foreach(var id in mapped.Select(p=>p.Id).Where(id=>id!=subjectId).Distinct())
        {
            var identity=await Ticker(id);if(identity is not null)candidates.Add(identity);
        }
        var edges=await SqlStore.Query<PeerEdge>(connection,"SELECT * FROM stock_ticker_peer WHERE stock_ticker_id=@id OR stock_ticker_id_peer_id=@id",null,("@id",subjectId));
        bool Direct(long id)=>edges.Any(e=>e.StockTickerId==id||e.StockTickerIdPeerId==id);
        return candidates.OrderByDescending(t=>subject?.GroupId is not null&&t.GroupId==subject.GroupId)
            .ThenByDescending(t=>Direct(t.StockTickerId)).ThenBy(t=>t.IsArchived)
            .ThenBy(t=>t.TickerSymbol,StringComparer.Ordinal).ThenBy(t=>t.StockTickerId).ToList();
    }
    public async Task<List<TickerIdentity>> ComparisonCandidates(long subjectId)
    {
        var subject=await Ticker(subjectId);var mapped=await MappedComparisonPeers(subjectId);
        var result=mapped.ToList();var seen=result.Select(t=>t.StockTickerId).Append(subjectId).ToHashSet();
        // Backfill only through one additional declared relationship in the same sector.
        // Never invent an unrelated sector peer, and never expand the valuation model cohort.
        if(subject?.GroupId is not null)
            foreach(var peer in mapped.Where(t=>t.GroupId==subject.GroupId))
                foreach(var candidate in await MappedComparisonPeers(peer.StockTickerId))
                    if(candidate.GroupId==subject.GroupId&&!candidate.IsArchived&&seen.Add(candidate.StockTickerId))result.Add(candidate);
        return result.Take(24).ToList();
    }
    public sealed class PeerIdRow{public long Id{get;set;}}
    public async Task<ModelDefinition> Model(TickerIdentity ticker,List<long> peers)
    {
        var ids=string.Join(',',peers);
        var assignments=await SqlStore.Query<ModelAssignment>(connection,$"SELECT * FROM valuation_model_assignment WHERE stock_ticker_id=@id OR group_id=@g OR peer_group_id IN (SELECT peer_group_id FROM valuation_peer_group_member WHERE stock_ticker_id=@id UNION SELECT stock_ticker_id FROM stock_ticker_peer WHERE stock_ticker_id=@id OR stock_ticker_id_peer_id=@id) ORDER BY (stock_ticker_id IS NOT NULL) DESC,(peer_group_id IS NOT NULL) DESC,assignment_id",null,("@id",ticker.StockTickerId),("@g",ticker.GroupId));
        var symbolOverride=(await SqlStore.Query<SymbolModelAssignment>(connection,"SELECT * FROM valuation_symbol_model_assignment WHERE country_code=@country AND ticker_symbol=@symbol",null,("@country",ticker.CountryCode),("@symbol",ticker.TickerSymbol))).FirstOrDefault();
        var key=assignments.FirstOrDefault()?.StockTickerId is not null?assignments[0].ModelId:symbolOverride?.ModelId??assignments.FirstOrDefault()?.ModelId??"default_owner";
        return (await SqlStore.Query<ModelDefinition>(connection,"SELECT * FROM valuation_model WHERE model_id=@id",null,("@id",key))).Single();
    }
    public async Task<List<ReportFinancials>> History(long tickerId,DateTime filedThrough,DateTime basis)
    {
        var reports=(await Reports(tickerId)).Where(r=>r.FiledDate<=filedThrough).ToList();
        if(reports.Count==0)return [];
        var ids=string.Join(',',reports.Select(r=>r.ReportId));
        var observations=await SqlStore.Query<FinancialObservation>(connection,$@"SELECT v.report_id,'metric' source_kind,m.metric_key `key`,v.unit_code unit,v.metric_value value,NULL start,NULL end,v.metric_status status FROM financial_metric_value v JOIN financial_metric m USING(metric_id) WHERE v.report_id IN ({ids})
         UNION ALL SELECT report_id,'fact',concept_name,unit_code,reported_value,context_start_date,context_end_date,'Reported' FROM financial_fact WHERE report_id IN ({ids})");
        var aliases=await SqlStore.Query<MetricAlias>(connection,"SELECT * FROM valuation_metric_alias ORDER BY priority");
        var splits=await SqlStore.Query<CorporateAction>(connection,"SELECT * FROM stock_ticker_event WHERE stock_ticker_id=@id AND status='Applied' AND split_ratio>0 AND effective_date<=@basis",null,("@id",tickerId),("@basis",basis.Date));
        // A pure rename preserves the security; a merger does not grant the acquirer's split history.
        var identity=await Ticker(tickerId);
        if(identity?.IsRename==true&&!identity.IsMerger&&!string.IsNullOrEmpty(identity.Redirect))
        {
            var symbol=identity.Redirect;var seen=new HashSet<string>();var from=identity.EffectiveDate??DateTime.MinValue;
            while(seen.Add(symbol))
            {
                var more=await SqlStore.Query<CorporateAction>(connection,"SELECT e.* FROM stock_ticker_event e WHERE e.old_symbol=@symbol AND e.status='Applied' AND e.effective_date>=@from AND e.effective_date<=@basis",null,("@symbol",symbol),("@from",from),("@basis",basis.Date));
                splits.AddRange(more.Where(e=>e.EventType=="Split"));
                if(more.Any(e=>e.EventType=="Merger"))break;
                var rename=more.Where(e=>e.EventType=="Rename").OrderBy(e=>e.EffectiveDate).FirstOrDefault();if(rename?.NewSymbol is null)break;symbol=rename.NewSymbol;from=rename.EffectiveDate;
            }
        }
        splits=splits.DistinctBy(e=>e.EventKey).ToList();
        var overrides=await SqlStore.Query<ReportBasis>(connection,$"SELECT * FROM valuation_report_basis WHERE report_id IN ({ids})");
        var normalizer=new FinancialNormalizer();var fx=await Currencies();
        return reports.Select(r=>normalizer.Normalize(r,observations,aliases,splits,overrides.FirstOrDefault(o=>o.ReportId==r.ReportId),fx)).ToList();
    }
    public async Task<ValuationInputs> Inputs(TickerIdentity ticker,FinancialReport report,ModelDefinition model,RuntimeConfiguration config,DateTime basis)
    {
        var history=await History(ticker.StockTickerId,report.FiledDate,basis);
        var x=new FinancialNormalizer().Build(history,report,model);
        InputIssues[report.ReportId]=history.Where(h=>h.Report.ReportId==report.ReportId||h.Report.ReportId==x.AnnualAnchorReportId).SelectMany(h=>h.Issues).ToList();
        x.Rf=config.Treasury20y;x.Rp=config.RiskPremium;
        // A peer retains its own business classification even when normalized on the subject's comparison basis.
        x.PeerClass=(await Model(ticker,await PeerIds(ticker.StockTickerId))).PeerClass;
        var prices=await SqlStore.Query<OhlcRow>(connection,"SELECT * FROM stock_daily_ohlc WHERE stock_ticker_id=@id AND trading_date<=@d ORDER BY trading_date DESC LIMIT 1",null,("@id",ticker.StockTickerId),("@d",basis.Date));
        x.MarketPrice=prices.Count>0?(double)prices[0].ClosePrice:null;x.MarketDate=prices.FirstOrDefault()?.TradingDate;
        var securities=(await SqlStore.Query<SecurityBasis>(connection,"SELECT * FROM valuation_security_basis WHERE stock_ticker_id=@id",null,("@id",ticker.StockTickerId))).FirstOrDefault();
        var validSecurity=securities is not null&&securities.SecuritiesPerCommonShare>0&&double.IsFinite(securities.SecuritiesPerCommonShare)&&securities.CommonClaimWeight>0&&double.IsFinite(securities.CommonClaimWeight);
        x.ListedShareBasisVerified=securities is null?ticker.CountryCode=="US"&&x.ReportingCurrency=="USD":validSecurity;
        if(validSecurity)
        {
            if(securities!.OhlcCurrency!="USD"&&x.MarketPrice.HasValue&&x.MarketDate.HasValue){
                var conversion=(await Currencies()).Resolve(securities.OhlcCurrency,x.MarketDate.Value,x.MarketDate.Value,false);
                if(conversion is null){x.MarketPrice=null;InputIssues[report.ReportId].Add(new(){ReportId=report.ReportId,IssueKey="currency_market_price",Description="No dated USD conversion for the configured OHLC quote currency."});}
                else{x.MarketPrice*=conversion.UsdPerUnit;x.FxConversions.Add(new(){ReportId=report.ReportId,SourceReportId=report.ReportId,FieldKey="MarketPrice",SourceUnit=securities.OhlcCurrency,UsdPerUnit=conversion.UsdPerUnit,FirstRateDate=conversion.FirstRateDate,LastRateDate=conversion.LastRateDate,Method="ECB OHLC-date USD cross rate"});}
            }
            x.Shares/=securities.SecuritiesPerCommonShare;x.EndShares/=securities.SecuritiesPerCommonShare;
            foreach(var p in typeof(FinancialValues).GetProperties().Where(p=>(!FinancialNormalizer.SectorSnapshotFields.Contains(p.Name)||p.Name=="StandardizedReserveValue")&&!new[]{"Shares","EndShares","BasicShares","DilutedShares","ReportedGrowth","ActiveCustomers","InventoryDaysReported"}.Contains(p.Name)))
                if(p.GetValue(x) is double v)p.SetValue(x,v*securities.CommonClaimWeight);
        }
        return x;
    }
}
