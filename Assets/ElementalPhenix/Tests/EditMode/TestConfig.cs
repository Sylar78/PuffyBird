using ElementalPhenix.Core;

namespace ElementalPhenix.Tests
{
    /// <summary>Réglages des tests.</summary>
    static class TestConfig
    {
        /// <summary>
        /// Réglages par défaut avec une seule flamme : le premier choc termine la partie, comme dans
        /// la spec. Les critères d'acceptation et le pilote automatique se vérifient ainsi sans que les
        /// flammes cachent un choc. Les flammes ont leurs propres tests (<c>FlameTests</c>).
        /// </summary>
        public static GameConfig Spec()
        {
            var cfg = GameConfig.CreateDefault();
            cfg.MaxFlames = 1;
            return cfg;
        }
    }
}
