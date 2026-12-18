namespace Platform.Valuation;

// A levered-equity cash forecast: interest and investment are reconciled explicitly once.
public static class CapitalFundingPolicy
{
 public static double? Interest(ValuationInputs x)=>x.InterestExpense??x.FundingExpense??(x.GrossInterestIncome-x.NetInterestIncome);
 public static double Rate(ValuationInputs x,ModelDefinition m)=>Math.Max(0,x.DebtCostRate??x.ReportedDebtRate??x.AssumedDebtRate??m.AssumedDebtRate);
 public static bool Available(ValuationInputs x)=>x.CapitalCoverageVerified&&x.Cfo.HasValue&&x.Capex.HasValue&&x.Sbc.HasValue&&(x.Debt is <=0||x.Debt.HasValue&&x.Cash.HasValue);
 public static double? CashAfterReinvestment(ValuationInputs x)=>x.Cfo-x.Capex-(x.FinancingInterestPaid??0)-x.Sbc;
 public static double? BaseValue(ValuationInputs x,ModelDefinition m,IReadOnlyList<ValuationInputs> peers,ValuationCalculation result,double ke,double gt,Func<int,double> growth,Func<int,double> weight,Func<int,double> discount)
 {
  if(!Available(x)||x.Revenue is not >0||m.CashConversionCap>0&&!x.NetIncome.HasValue)return null;
  var revenue=x.Revenue!.Value;var debt=Math.Max(0,x.Debt??0);var openingDebt=debt;var kd=Rate(x,m);var tax=1-x.TaxRate;
  var reportedInterest=Interest(x)??x.FundingInterestReference??m.AssumedDebtRate*debt;
  // When reported interest is missing, CFO still contains it; the assumed add-back and deduction cancel at the current basis.
  var unmatchedFunding=Math.Max(0,x.FundingCostCarry??0);
  // Finance-lease or other interest not explained by modeled borrowing debt
  // remains an expense instead of disappearing with the historical add-back.
  var cfoMargin=(x.Cfo!.Value+reportedInterest*tax-(x.FinancingInterestPaid??0))/revenue;
  var capexMargin=x.Capex!.Value/revenue;var sbcMargin=x.Sbc!.Value/revenue;
  // Normalized current flows start the forecast; historical conversion anchors the fade.
  var ownCfo=x.HistoricalCfoMargin.HasValue?Math.Min(cfoMargin,x.HistoricalCfoMargin.Value+reportedInterest*tax/revenue):cfoMargin;
  var ownCapex=x.HistoricalCapexMargin??capexMargin;
  // Initial spending is fully charged. Elevated growth investment is nominal and
  // fades over a disclosed cycle; maintenance grows with activity and remains in terminal cash.
  var maintenance=Math.Min(x.Capex.Value,Math.Max(Math.Max(0,x.DepreciationAmortization??0),x.Capex.Value*Math.Clamp(x.MaintenanceCapexFloor??m.MaintenanceCapexFloor,0,1)));
  var maintenanceMargin=maintenance/x.Revenue!.Value;var growthCapital=x.Capex.Value-maintenance;
  var capexYears=Math.Max(1,x.GrowthCapexFadeYears??m.GrowthCapexFadeYears);
  var eligible=peers.Where(p=>p.Revenue>0&&Available(p)).ToList();
  var cashMargins=eligible.Select(p=>(p.Cfo!.Value-p.Capex!.Value-p.Sbc!.Value-(p.FinancingInterestPaid??0))/p.Revenue!.Value);
  var cashOwn=(ownCfo-ownCapex-sbcMargin)-reportedInterest*tax/revenue;
  var cashTarget=SectorValuationPolicy.Target(cashOwn,cashMargins,m,x,x.HistoricalOwnerCashMargin);
  // Recover only the operating cash conversion, while keeping capex and financing distinct.
  var cfoTarget=cashTarget+ownCapex+sbcMargin+reportedInterest*tax/revenue;
  var targetDebt=x.Ebitda>0?(x.TargetNetDebtEbitda??m.TargetNetDebtEbitda)*x.Ebitda.Value:0;
  var pool=Math.Min(debt,Math.Max(0,debt-Math.Max(0,(x.Cash??0)-Math.Max(0,x.RestrictedCash??0)-Math.Max(x.Capex??0,Math.Max(0,x.Revenue??0)*.02))-Math.Max(0,targetDebt)));
  pool*=Math.Clamp(x.DebtRepaymentFraction??m.DebtRepaymentFraction,0,1);var planned=pool/Math.Max(1,x.DebtPaydownYears??m.DebtPaydownYears);var pv=0d;var finalCash=0d;
  for(int y=1;y<=m.ForecastYears;y++)
  {
   revenue*=(1+growth(y))*(m.BaseModelCode=="royalty_cash"?1-(x.ResourceRunoffRate??m.ResourceRunoffRate):1);var w=weight(y);var currentCeiling=(x.Cfo!.Value+reportedInterest*tax-(x.FinancingInterestPaid??0))/x.Revenue!.Value;var preI=revenue*Math.Min(currentCeiling,cfoMargin*(1-w)+cfoTarget*w);
   var capex=revenue*maintenanceMargin+growthCapital*Math.Max(0,1-(y-1)/capexYears);var sbc=revenue*sbcMargin;var interest=kd*debt;var fundingCarry=Math.Max(unmatchedFunding,Math.Max(0,x.FundingCostCarry??0))*revenue/x.Revenue!.Value;
   var contractual=y switch{1=>x.DebtDueYear1??x.CurrentDebt,2=>x.DebtDueYear2,3=>x.DebtDueYear3,4=>x.DebtDueYear4,5=>x.DebtDueYear5,_=>null};
   var due=Math.Max(0,contractual??0)*(1-Math.Clamp(x.DebtRefinanceFraction??m.DebtRefinanceFraction,0,1));
   var repayment=Math.Min(debt,Math.Max(Math.Min(pool,planned),due));pool=Math.Max(0,pool-repayment);
   var cash=preI-capex-sbc-(interest+fundingCarry)*tax-repayment;
   if(m.BaseModelCode=="royalty_cash")cash-=Math.Max(0,x.PreferredDividends??0);
   if(m.CashConversionCap>0&&x.NetIncome.HasValue)
   {
    var earningsCapacity=Math.Max(0,x.NetIncome.Value*revenue/x.Revenue!.Value)*(x.CashConversionCap??m.CashConversionCap);
    // Never replace a negative capex/funding cash result with an earnings proxy.
    cash=Math.Min(cash,earningsCapacity-repayment);
   }
   var close=debt-repayment;pv+=cash/discount(y);finalCash=cash+repayment;
   result.CapitalProjections.Add(new(){ReportId=x.ReportId,Year=y,Revenue=revenue,PreInterestOperatingCash=preI,Capex=capex,Sbc=sbc,DebtOpening=debt,Interest=interest,OtherFundingCost=fundingCarry,DebtRepayment=repayment,DebtClosing=close,ShareholderCash=cash,DiscountFactor=discount(y)});debt=close;
  }
  // Remaining debt continues to carry interest in perpetuity. Do not forgive debt or subtract it again from an equity claim.
  var last=result.CapitalProjections[^1];var terminalGrowth=m.BaseModelCode=="royalty_cash"?(1+gt)*(1-(x.ResourceRunoffRate??m.ResourceRunoffRate))-1:gt;
  var terminal=(last.PreInterestOperatingCash-last.Revenue*maintenanceMargin-last.Sbc)*(1+terminalGrowth)-kd*debt*tax-Math.Max(unmatchedFunding,Math.Max(0,x.FundingCostCarry??0))*last.Revenue/x.Revenue!.Value*(1+terminalGrowth)*tax;
  if(m.BaseModelCode=="royalty_cash")terminal-=Math.Max(0,x.PreferredDividends??0);
  if(m.CashConversionCap>0&&x.NetIncome.HasValue)terminal=Math.Min(terminal,Math.Max(0,x.NetIncome!.Value)*last.Revenue/x.Revenue!.Value*(1+gt)*(x.CashConversionCap??m.CashConversionCap));
  pv+=terminal/((1+ke)*(1+Math.Max(0,x.ForwardDilution))-1-terminalGrowth)/discount(m.ForecastYears);
  return Math.Max(0,pv/x.Shares!.Value);
 }
 public static double? NetAssetLiquidityReserve(ValuationInputs x,ModelDefinition m)
 {
  if(!Available(x))return null;
  // Book/NAV is already net of debt and capitalized property. Reserve only the projected cash funding shortfall.
  return Math.Max(0,x.Capex!.Value+(x.FinancingInterestPaid??0)-x.Cfo!.Value)*m.BookRealisationYears;
 }
 public static double? FinancialReinvestment(ValuationInputs x,double retained,int year=1,ModelDefinition? m=null)
  =>x.Capex.HasValue&&x.DepreciationAmortization.HasValue?Math.Max(0,x.Capex.Value-x.DepreciationAmortization.Value-Math.Max(0,retained))*Math.Max(0,1-(year-1)/Math.Max(1,x.GrowthCapexFadeYears??m?.GrowthCapexFadeYears??5)):null;
}
