namespace Platform.Valuation;

// A funding yield is a flow divided by exposure over the SAME dated period.
// Reported P&L interest is never replaced with an inferred forward expense.
public static class DebtRateResolver
{
 sealed record Observation(ReportFinancials Report,double Interest,double Exposure);
 public static void Resolve(ValuationInputs x,IReadOnlyList<ReportFinancials> history,FinancialReport selected,ModelDefinition m)
 {
  var ordered=history.Where(h=>h.Report.FiledDate<=selected.FiledDate&&h.Report.PeriodEndDate<=selected.PeriodEndDate)
   .OrderByDescending(h=>h.Report.PeriodEndDate).ThenByDescending(h=>h.Report.FiledDate).ThenByDescending(h=>h.Report.ReportId).ToList();
  var current=ordered.FirstOrDefault(h=>h.Report.ReportId==selected.ReportId)??ordered.FirstOrDefault();
  x.FundingCostCarry=0;x.FundingCostCarrySourceReportId=null;x.FundingCostCarryPeriodDays=null;
  var carrySource=ordered.FirstOrDefault(h=>h.Values.InterestExpense is >=0&&(selected.PeriodEndDate-h.Report.PeriodEndDate).TotalDays<=m.DebtRateMaximumAgeDays);
  if(!m.IsFinancial&&x.Debt>0&&carrySource is not null){var days=(carrySource.Report.PeriodEndDate-carrySource.Report.PeriodStartDate).TotalDays+1;if(days>=60&&days<=400){var carry=Math.Max(0,carrySource.Values.InterestExpense!.Value*365.25/days-(x.AssumedDebtRate??m.AssumedDebtRate)*x.Debt.Value);if(carry>0){x.FundingCostCarry=carry;x.FundingCostCarrySourceReportId=carrySource.Report.ReportId;x.FundingCostCarryPeriodDays=days;}}}
  x.ReportedDebtRate=null;x.DebtCostRate=x.AssumedDebtRate??m.AssumedDebtRate;
  x.DebtRateMethod="Configured fallback: no comparable dated funding exposure";
  var quoted=ordered.FirstOrDefault(h=>h.Values.ReportedBorrowingRate is >=0&&(selected.PeriodEndDate-h.Report.PeriodEndDate).TotalDays<=m.DebtRateMaximumAgeDays&&(h.Report.ReportId==selected.ReportId||h.Values.Debt.HasValue&&x.Debt.HasValue&&Stable(h.Values.Debt.Value,x.Debt.Value)));
  if(quoted is not null){Set(quoted.Values.ReportedBorrowingRate!.Value,"Issuer-reported weighted borrowing rate",quoted.Report,1,null,null);x.DebtRatePeriodStart=quoted.Report.PeriodEndDate;return;}
  if(x.Debt is <=0){x.DebtRateMethod="No positive debt balance; fallback applies only to a new-debt scenario";return;}
  if(m.IsFinancial){x.DebtRateMethod="Configured fallback: financial funding expense and borrowing-only debt are not a matched scope";return;}
  double? Opening(ReportFinancials h)=>h.OpeningDebt??ordered.FirstOrDefault(p=>Math.Abs((p.Report.PeriodEndDate-h.Report.PeriodStartDate.AddDays(-1)).TotalDays)<=7&&p.Values.Debt.HasValue)?.Values.Debt;
  bool Stable(double begin,double end)=>Math.Abs(end-begin)/Math.Max(1,Math.Max(begin,end))<=Math.Clamp(m.DebtRateMaximumBalanceChange,0,1);
  // A large latest balance movement invalidates an average-balance approximation;
  // do not silently reuse the pre-transaction debt regime.
  if(current?.Values.Debt is >=0&&Opening(current) is double open&&!Stable(open,current.Values.Debt.Value)){
   x.DebtRateMethod="Configured fallback: material latest debt change prevents a reliable average-exposure proxy";return;
  }
  Observation? Candidate(ReportFinancials h)
  {
   var days=(h.Report.PeriodEndDate-h.Report.PeriodStartDate).TotalDays+1;
   if(days<60||days>400||!h.Values.InterestExpense.HasValue||h.Values.InterestExpense<0||h.Values.Debt is not >=0)return null;
   var begin=Opening(h);if(begin is not >=0||!Stable(begin.Value,h.Values.Debt.Value))return null;
   var avg=(begin.Value+h.Values.Debt.Value)/2;var exposure=avg*days/365.25;
   if(exposure<=0)return null;
   return new(h,h.Values.InterestExpense.Value,exposure);
  }
  var quarters=ordered.Where(h=>h.Report.PeriodType!="annual"&&(h.Report.PeriodEndDate-h.Report.PeriodStartDate).TotalDays<=130)
   .GroupBy(h=>(h.Report.PeriodStartDate,h.Report.PeriodEndDate)).Select(g=>g.First()).ToList();
  var used=new List<Observation>();DateTime? nextStart=null;
  foreach(var h in quarters)
  {
   if((selected.PeriodEndDate-h.Report.PeriodEndDate).TotalDays>m.DebtRateMaximumAgeDays&&used.Count==0)break;
   if(nextStart.HasValue&&Math.Abs((nextStart.Value-h.Report.PeriodEndDate.AddDays(1)).TotalDays)>7)break;
   var candidate=Candidate(h);if(candidate is null)break;
   if(used.Count==0&&x.Debt.HasValue&&!Stable(h.Values.Debt!.Value,x.Debt.Value))break;
   used.Add(candidate);nextStart=h.Report.PeriodStartDate;if(used.Count==3)break;
  }
  if(used.Count==0){var annual=ordered.FirstOrDefault(h=>h.Report.PeriodType=="annual"&&(selected.PeriodEndDate-h.Report.PeriodEndDate).TotalDays<=m.DebtRateMaximumAgeDays);if(annual is not null&&Candidate(annual) is {} a&&(!x.Debt.HasValue||Stable(annual.Values.Debt!.Value,x.Debt.Value)))used.Add(a);}
  if(used.Count==0)return;
  var expense=used.Sum(a=>a.Interest);var exposureSum=used.Sum(a=>a.Exposure);
  if(expense/exposureSum>m.DebtRateMaximumEstimatedYield){x.DebtRateMethod="Configured fallback: financing expense exceeds the reliable average-exposure proxy domain; gross borrowing scope or transaction costs require verification";return;}
  if(x.Assets>0&&x.Debt/x.Assets<m.DebtRateMinimumDebtAssetShare&&expense/exposureSum>m.DebtCostReferenceRate+.02){x.DebtRateMethod="Configured fallback: high financing expense on an immaterial residual debt balance does not establish a company-wide borrowing yield";return;}
  Set(expense/exposureSum,"Matched interest / dated average-debt exposure (ACT/365.25)",used[0].Report.Report,used.Count,expense,exposureSum);
  x.DebtRatePeriodStart=used[^1].Report.Report.PeriodStartDate;
  void Set(double rate,string method,FinancialReport source,int count,double? interest,double? exposure){
   if(!double.IsFinite(rate)||rate<0)return;
   x.FundingCostCarry=0;x.FundingCostCarrySourceReportId=null;x.FundingCostCarryPeriodDays=null;
   x.ReportedDebtRate=rate;x.DebtCostRate=rate;x.DebtRateMethod=method;x.DebtRateSourceReportId=source.ReportId;x.DebtRatePeriodStart=source.PeriodStartDate;x.DebtRatePeriodEnd=source.PeriodEndDate;x.DebtRatePeriodCount=count;x.DebtRateInterest=interest;x.DebtRateExposure=exposure;
  }
 }
}
