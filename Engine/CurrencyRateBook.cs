namespace Platform.Valuation;
public sealed class CurrencyRateBook
{
 readonly Dictionary<string,List<CurrencyRate>> rates;
 readonly HashSet<string> allowed;
 readonly int maximumGap;
 readonly Dictionary<(string,DateTime,DateTime,bool),CurrencyConversion?> cache=[];
 public CurrencyRateBook(IEnumerable<CurrencyRate> source,IEnumerable<string> enabled,int maxGapDays=7)
 {
  allowed=enabled.ToHashSet(StringComparer.OrdinalIgnoreCase);maximumGap=Math.Clamp(maxGapDays,1,31);
  rates=source.Where(r=>r.UsdPerUnit>0&&double.IsFinite(r.UsdPerUnit)).GroupBy(r=>r.CurrencyCode,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.OrderBy(r=>r.RateDate).ToList(),StringComparer.OrdinalIgnoreCase);
 }
 public static string Currency(string unit)=>unit.Split('/')[0].ToUpperInvariant();
 static string Suffix(string unit)=>string.Join('/',unit.Split('/').Skip(1)).ToLowerInvariant().Replace("shares","share");
 public bool Compatible(string source,string target)=>Currency(target)=="USD"&&Currency(source)!="USD"&&Currency(source).Length==3&&Suffix(source)==Suffix(target);
 public CurrencyConversion? Resolve(string unit,DateTime start,DateTime end,bool average)
 {
  var currency=Currency(unit);var key=(currency,start.Date,end.Date,average);
  if(cache.TryGetValue(key,out var saved))return saved;
  CurrencyConversion? result=null;
  if(allowed.Contains(currency)&&rates.TryGetValue(currency,out var entries)){
   var chosen=average?entries.Where(r=>r.RateDate>=start.Date&&r.RateDate<=end.Date).ToArray():entries.Where(r=>r.RateDate<=end.Date).TakeLast(1).ToArray();
   if(chosen.Length>0&&(end.Date-chosen[^1].RateDate).TotalDays<=maximumGap&&(!average||(chosen[0].RateDate-start.Date).TotalDays<=maximumGap)&&(!average||chosen.Zip(chosen.Skip(1),(a,b)=>(b.RateDate-a.RateDate).TotalDays).All(g=>g<=maximumGap)))
    result=new(){SourceUnit=unit,UsdPerUnit=chosen.Average(r=>r.UsdPerUnit),FirstRateDate=chosen[0].RateDate,LastRateDate=chosen[^1].RateDate,Method=average?"ECB period-average USD cross rate":"ECB period-end USD cross rate"};
  }
  cache[key]=result;return result;
 }
}
