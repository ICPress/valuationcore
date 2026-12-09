namespace Platform.Valuation;
public sealed class CurrencyConfiguration
{
 public string CurrencyCode {get;set;}="";
 public string Name {get;set;}="";
 public bool Enabled {get;set;}=true;
 public bool IsCurrent {get;set;}
 public double? UnitsPerEur {get;set;}
 public double? UsdPerUnit {get;set;}
 public DateTime? RateDate {get;set;}
 public string SourceUrl {get;set;}="";
 public DateTime UpdatedAt {get;set;}
}
public sealed class CurrencyRate
{
 public string CurrencyCode {get;set;}="";
 public DateTime RateDate {get;set;}
 public double UnitsPerEur {get;set;}
 public double UsdPerUnit {get;set;}
 public string SourceUrl {get;set;}="";
 public DateTime UpdatedAt {get;set;}
}
public sealed class CurrencyConversion
{
 public long ReportId {get;set;}
 public long SourceReportId {get;set;}
 public string FieldKey {get;set;}="";
 public string SourceUnit {get;set;}="";
 public double UsdPerUnit {get;set;}
 public DateTime FirstRateDate {get;set;}
 public DateTime LastRateDate {get;set;}
 public string Method {get;set;}="";
}
