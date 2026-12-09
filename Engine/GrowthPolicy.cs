namespace Platform.Valuation;
public static class GrowthPolicy
{
 public static double Apply(double observed,ModelDefinition m)
  =>m.GrowthCeilingEnabled?Math.Clamp(observed,m.GrowthFloor,m.GrowthCap):Math.Max(m.GrowthFloor,observed);
}
