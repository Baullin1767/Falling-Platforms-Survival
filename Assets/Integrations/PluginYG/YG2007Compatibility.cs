#if UNITY_EDITOR
namespace YG
{
    // InterstitialAdv 1.02 expects this Editor simulation switch, introduced after base 2.007.
    // Keep the vendor base intact; remove this shim when upgrading the base to a version owning it.
    public partial class InfoYG
    {
        public partial class SimulationSettings
        {
            public bool enableInterAdv = true;
        }
    }
}

#endif

