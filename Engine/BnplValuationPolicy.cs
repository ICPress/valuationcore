namespace Platform.Valuation;

// Earnings and transaction-dollar legs share definitions, not reporting periods.
public static class BnplValuationPolicy
{
 public static double? Value(ValuationInputs x,ModelDefinition m,IReadOnlyList<ValuationInputs> peers,double k,bool unit)
 {
  var volume=unit?x.UnitVolume:x.Revenue;var income=unit?x.UnitIncome:x.NetIncome;
  if(volume is not >0||!income.HasValue||x.Shares is not >0)return null;
  if(!unit&&(!x.Capex.HasValue||!x.DepreciationAmortization.HasValue))return null;
  var own=(unit?x.HistoricalUnitMargin:x.HistoricalMargin)??income.Value/volume.Value;
  var comparable=peers.Where(p=>(unit?p.UnitVolume:p.Revenue)>0&&(unit?p.UnitIncome:p.NetIncome).HasValue&&(!unit||p.UnitKey==x.UnitKey))
   .Select(p=>(unit?p.UnitIncome!.Value/p.UnitVolume!.Value:p.NetIncome!.Value/p.Revenue!.Value));
  var settings=new ModelDefinition();foreach(var prop in typeof(ModelDefinition).GetProperties())prop.SetValue(settings,prop.GetValue(m));
  settings.MaximumMarginRecovery=unit?x.UnitMarginRecoveryCap??m.UnitMarginRecoveryCap:x.MaximumMarginRecovery??m.MaximumMarginRecovery;
  // This is an explicitly configured BNPL turnaround model, not the generic
  // no-recovery default. Revenue and GMV have distinct margin units and caps.
  var margins=comparable.Where(double.IsFinite).ToArray();
  var benchmark=margins.Length>=m.MinimumPeers?SectorValuationPolicy.Median(margins):own;
  var change=Math.Clamp(x.ProfitabilityRecoveryRatio??m.PeerWeight,0,1)*(benchmark-own);
  if(change>0)change=Math.Min(change,Math.Max(0,settings.MaximumMarginRecovery));
  var target=Math.Clamp(own+change,Math.Min(m.TerminalMarginFloor,own),Math.Max(m.TerminalMarginCap,Math.Min(own,0)));
  var initial=income.Value/volume.Value;var growth=unit?x.UnitActivityGrowth:x.RevenueGrowth;
  var g=growth.HasValue?GrowthPolicy.Apply(growth.Value,m):0;
  var terminalGrowth=growth.HasValue?Math.Min(Math.Min(m.TerminalGrowth,Math.Max(0,g)),k-.005):0;
  var duration=Math.Max(1,m.GrowthFadeYears/(1+m.SlowdownSensitivity*Math.Max(0,x.GrowthSlowdown)));
  var v=volume.Value;var pv=0d;var terminal=0d;
  var incremental=unit?0:Math.Max(0,x.Capex!.Value-x.DepreciationAmortization!.Value)/volume.Value;
  double Discount(int y)=>Math.Pow((1+k)*(1+Math.Max(0,x.ForwardDilution)),y);
  for(int y=1;y<=m.ForecastYears;y++)
  {
   var gy=terminalGrowth+(g-terminalGrowth)*Math.Max(0,1-y/duration);v*=1+gy;
   var margin=initial+(target-initial)*Math.Min(1,y/duration);
   // GAAP common earnings already expense funding, credit losses, SBC and tax.
   // Only incremental capex after reported D&A is charged again in the base.
   terminal=v*(margin-incremental*Math.Max(0,1-(y-1)/Math.Max(1,x.GrowthCapexFadeYears??m.GrowthCapexFadeYears)));pv+=terminal/Discount(y);
  }
  pv+=terminal*(1+terminalGrowth)/(k-terminalGrowth)/Discount(m.ForecastYears);
  return Math.Max(0,pv/x.Shares.Value);
 }
}
