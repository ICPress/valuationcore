namespace Platform.Valuation;

// Forecast policy only. The reported history remains in the source tables and health ratios.
public sealed class SemiconductorGrowthPolicy
{
    public double InitialGrowth {get;}
    public double TerminalGrowth {get;}
    public double HoldYears {get;}
    public double FadeYears {get;}
    public double MarginHoldYears {get;}
    public double MarginFadeYears {get;}
    public bool Available {get;}
    public static bool Applies(ModelDefinition model)=>model.GrowthMethod=="semiconductor_responsive";
    public SemiconductorGrowthPolicy(ValuationInputs x,ModelDefinition m,double requiredReturn)
    {
        Available=x.RevenueGrowth.HasValue;
        
        var momentum=x.GrowthMomentum??0;var slowdown=Math.Max(0,-momentum);
        var signal=(x.RevenueGrowth??0)+(x.GrowthAccelerationResponse??m.GrowthAccelerationResponse)*Math.Max(0,momentum)-(x.GrowthDecelerationResponse??m.GrowthDecelerationResponse)*slowdown;
        // The lower bound keeps revenue positive. There is deliberately no upper growth cap.
        InitialGrowth=Available?Math.Pow(1+Math.Max(-.95,signal),x.GrowthCapture??m.ResponsiveGrowthCapture)-1:0;
        TerminalGrowth=Available?Math.Min(Math.Min(m.TerminalGrowth,Math.Max(0,InitialGrowth)),requiredReturn-.005):0;
        var n=Math.Max(1,m.ForecastYears);
        var sensitivity=x.GrowthDurationSensitivity??m.SlowdownSensitivity;
        HoldYears=Available&&InitialGrowth>TerminalGrowth?Math.Min(n-1,Math.Max(0,x.GrowthPersistenceYears??m.GrowthPersistenceYears)*Math.Exp(-sensitivity*slowdown)):0;
        FadeYears=Math.Min(n-HoldYears,Math.Max(1,(x.GrowthFadeYears??m.GrowthFadeYears)/(1+sensitivity*slowdown)));
        MarginHoldYears=Math.Min(n-1,Math.Max(0,x.MarginPersistenceYears??m.MarginPersistenceYears));
        MarginFadeYears=Math.Min(n-MarginHoldYears,Math.Max(1,x.MarginFadeYears??m.MarginFadeYears));
    }
    public double Growth(int year)
    {
        if(!Available)return 0;
        var u=Math.Clamp((year-HoldYears)/FadeYears,0,1);
        return Math.Exp(Math.Log(1+InitialGrowth)*(1-u)+Math.Log(1+TerminalGrowth)*u)-1;
    }
    public double MarginWeight(int year)=>Math.Clamp((year-MarginHoldYears)/MarginFadeYears,0,1);
}
