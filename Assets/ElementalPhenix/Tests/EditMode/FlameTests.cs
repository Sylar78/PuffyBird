using ElementalPhenix.Core;
using NUnit.Framework;

namespace ElementalPhenix.Tests
{
    /// <summary>Flammes du phénix : un choc en éteint une au lieu de terminer la partie (20/12/2026).</summary>
    public class FlameTests
    {
        GameConfig _cfg;

        [SetUp]
        public void SetUp() => _cfg = GameConfig.CreateDefault();

        GameSimulation StartClassic(uint seed)
        {
            var sim = new GameSimulation(_cfg, new MemoryScoreStorage(), seed, startOnTitle: false);
            sim.Press();
            sim.Step();
            sim.ConsumeEvents();
            sim.Pipes.Clear();
            sim.Stars.Clear();
            sim.Shards.Clear();
            return sim;
        }

        /// <summary>Une paire juste devant le phénix, dont l'obstacle du haut le recouvre.</summary>
        void PipeOnTheBird(GameSimulation sim)
        {
            int top = (int)(sim.Bird.CenterY(_cfg) + 60f);
            sim.Pipes.Spawn(_cfg.BirdCenterX + _cfg.BirdRadius + 2f, top);
        }

        static GameEvents Hold(GameSimulation sim, float y, int steps)
        {
            var all = GameEvents.None;
            for (int i = 0; i < steps && sim.State == GameState.Playing; i++)
            {
                sim.Bird.Y = y;
                sim.Bird.Vy = 0f;
                sim.Step();
                all |= sim.ConsumeEvents();
            }
            return all;
        }

        [Test]
        public void ARunStartsWithAllItsFlames()
        {
            var sim = StartClassic(1);
            Assert.AreEqual(_cfg.MaxFlames, sim.Flames);
            Assert.AreEqual(3, _cfg.MaxFlames);
        }

        [Test]
        public void AnObstacleCostsAFlameAndIsCrossed()
        {
            var sim = StartClassic(2);
            PipeOnTheBird(sim);
            var events = Hold(sim, sim.Bird.Y, 40);
            Assert.AreEqual(GameState.Playing, sim.State);
            Assert.AreEqual(_cfg.MaxFlames - 1, sim.Flames);
            Assert.IsTrue((events & GameEvents.FlameLost) != 0);
            Assert.IsTrue((events & GameEvents.Hit) == 0, "pas d'écran de fin");
            Assert.IsTrue(sim.Pipes[0].Pierced);
        }

        [Test]
        public void TheGraceProtectsFromTheNextHit()
        {
            var sim = StartClassic(3);
            PipeOnTheBird(sim);
            Hold(sim, sim.Bird.Y, 3);
            // Plus aucune paire : rien d'autre ne peut toucher le phénix tenu à hauteur fixe.
            sim.Pipes.Clear();
            Assert.AreEqual(_cfg.MaxFlames - 1, sim.Flames);
            Assert.Greater(sim.GraceTime, 0f);
            sim.Projectiles.Spawn(_cfg.BirdCenterX + 20f, sim.Bird.CenterY(_cfg));
            Hold(sim, sim.Bird.Y, 20);
            Assert.AreEqual(_cfg.MaxFlames - 1, sim.Flames, "intouchable : le projectile ne coûte rien");

            // Une fois la grâce passée, un nouveau choc coûte une flamme.
            Hold(sim, sim.Bird.Y, (int)(_cfg.FlameGraceTime * 60f));
            Assert.AreEqual(0f, sim.GraceTime);
            sim.Projectiles.Spawn(_cfg.BirdCenterX + 20f, sim.Bird.CenterY(_cfg));
            Hold(sim, sim.Bird.Y, 20);
            Assert.AreEqual(_cfg.MaxFlames - 2, sim.Flames);
        }

        [Test]
        public void TheGroundMakesThePhoenixBounce()
        {
            var sim = StartClassic(4);
            var all = GameEvents.None;
            float lowest = 0f;
            for (int i = 0; i < 240 && (all & GameEvents.FlameLost) == 0; i++)
            {
                sim.Step();
                all |= sim.ConsumeEvents();
                lowest = System.Math.Max(lowest, sim.Bird.Y);
            }
            Assert.IsTrue((all & GameEvents.FlameLost) != 0);
            Assert.AreEqual(GameState.Playing, sim.State);
            Assert.Less(sim.Bird.Vy, 0f, "le phénix repart vers le haut");
            Assert.LessOrEqual(lowest + _cfg.BirdHeight, _cfg.GroundY);
        }

        [Test]
        public void TheLastFlameEndsTheRun()
        {
            var sim = StartClassic(5);
            sim.ForceFlames(1);
            PipeOnTheBird(sim);
            var events = Hold(sim, sim.Bird.Y, 40);
            Assert.AreEqual(GameState.Dying, sim.State);
            Assert.IsTrue((events & GameEvents.Hit) != 0);
            Assert.IsTrue((events & GameEvents.FlameLost) == 0);
        }

        [Test]
        public void WithoutFlamesTheGroundStillEndsTheRun()
        {
            var sim = StartClassic(6);
            sim.ForceFlames(1);
            for (int i = 0; i < 240 && sim.State == GameState.Playing; i++) sim.Step();
            Assert.AreEqual(GameState.Over, sim.State);
            Assert.IsTrue(sim.DiedOnGround);
        }

        [Test]
        public void EmbersRelightAFlame()
        {
            var sim = StartClassic(7);
            sim.ForceFlames(_cfg.MaxFlames - 1);
            sim.ForceEmbers(_cfg.FlameEmberCost - 1);
            sim.Shards.Spawn(_cfg.BirdCenterX + 2f, sim.Bird.CenterY(_cfg));
            var events = Hold(sim, sim.Bird.Y, 2);
            Assert.IsTrue((events & GameEvents.FlameGained) != 0);
            Assert.AreEqual(_cfg.MaxFlames, sim.Flames);
            Assert.AreEqual(0, sim.Embers);
        }

        [Test]
        public void NoEmbersWhileAllFlamesBurn()
        {
            var sim = StartClassic(8);
            sim.Shards.Spawn(_cfg.BirdCenterX + 2f, sim.Bird.CenterY(_cfg));
            Hold(sim, sim.Bird.Y, 2);
            Assert.AreEqual(1, sim.ShardsThisRun);
            Assert.AreEqual(0, sim.Embers);
        }

        [Test]
        public void FlamesAlsoBurnInTheJourney()
        {
            var sim = new GameSimulation(_cfg, new MemoryScoreStorage(), 3);
            sim.StartJourney(0);
            for (int i = 0; i < 60 && (sim.State != GameState.Ready || sim.IsFadingOut); i++) sim.Step();
            sim.Press();
            sim.Step();
            Assert.AreEqual(_cfg.MaxFlames, sim.Flames);
            sim.Pipes.Clear();
            PipeOnTheBird(sim);
            Hold(sim, sim.Bird.Y, 40);
            Assert.AreEqual(GameState.Playing, sim.State);
            Assert.AreEqual(_cfg.MaxFlames - 1, sim.Flames);
        }
    }
}
