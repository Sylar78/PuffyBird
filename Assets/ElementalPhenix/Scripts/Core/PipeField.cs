using System;

namespace ElementalPhenix.Core
{
    /// <summary>Forme d'une paire : deux tuyaux, ou un seul tuyau plus long (extension).</summary>
    public enum PipeKind : byte
    {
        /// <summary>Tuyau du haut (infini) et tuyau du bas, ouverture tirée (§7.2).</summary>
        Pair,
        /// <summary>Tuyau du haut seul : l'ouverture est en bas, entre le tuyau et le sol.</summary>
        TopOnly,
        /// <summary>Tuyau du bas seul : l'ouverture est en haut, entre le tuyau et le haut de l'écran.</summary>
        BottomOnly,
    }

    /// <summary>Mouvement d'un obstacle vivant (<see cref="GameConfig.LivingChance"/>), propre au monde.</summary>
    public enum Living : byte
    {
        None,
        /// <summary>Le haut se balance comme un pendule (lanternes, enseigne, lianes).</summary>
        Swing,
        /// <summary>Les deux moitiés reculent et reviennent ensemble (cristaux, nuages, méduses).</summary>
        Breathe,
        /// <summary>Le haut est relevé, un éclair le prolonge par intermittence (orage).</summary>
        Pulse,
        /// <summary>Le haut attend plus haut et tombe en place à l'approche (rocher, glace).</summary>
        Drop,
    }

    /// <summary>Une paire de tuyaux (§7.5). X est le bord gauche, chapeau inclus.</summary>
    public struct PipePair
    {
        public int Id;
        public float X;
        public float PrevX;
        /// <summary>Valeur tirée pour le haut de l'ouverture (§7.2), même pour un tuyau seul : la suite des tirages reste celle de la spec.</summary>
        public int GapTop;
        /// <summary>Haut de l'ouverture au moment de l'apparition : <see cref="GapTop"/> pour une paire, 0 ou le sol moins l'ouverture pour un tuyau seul.</summary>
        public float BaseTop;
        public PipeKind Kind;
        /// <summary>Distance horizontale depuis la paire précédente (bord gauche à bord gauche), 0 pour la première.</summary>
        public float SpacingBefore;
        public bool Scored;
        /// <summary>L'oiseau est passé à moins de <see cref="GameConfig.NearMissDistance"/> d'un tuyau de cette paire.</summary>
        public bool Grazed;
        /// <summary>Le frôlement a déjà été signalé (une seule fois par paire).</summary>
        public bool GrazeReported;
        /// <summary>L'étoile a protégé l'oiseau contre cette paire : elle ne peut plus le toucher.</summary>
        public bool Pierced;
        /// <summary>Amplitude du mouvement vertical en px (0 = paire fixe).</summary>
        public float MoveAmplitude;
        public float MovePhase;
        /// <summary>Décalage vertical courant des deux tuyaux, y vers le bas.</summary>
        public float Shift;
        public float PrevShift;
        /// <summary>Élargissement de l'ouverture (pouvoir de la lumière), en px, réparti en haut et en bas ; il rejoint <see cref="WidenTarget"/>.</summary>
        public float Widen;
        public float PrevWiden;
        public float WidenTarget;
        /// <summary>L'obstacle a brûlé (pouvoir du feu) : il est aussi <see cref="Pierced"/>.</summary>
        public bool Burned;
        /// <summary>Pas de l'ombre armé contre cette paire : au contact, le phénix réapparaît au milieu de l'ouverture.</summary>
        public bool ShadowGuard;
        /// <summary>Obstacle vivant (<see cref="Core.Living.None"/> : immobile, ou paire mobile).</summary>
        public Living Living;
        public float LivingPhase;
        /// <summary>Haut de l'ouverture à cet instant.</summary>
        public float OpeningTop => BaseTop + Shift - Widen * 0.5f;

        /// <summary>Hauteur de l'ouverture : <see cref="GameConfig.PipeGap"/>, plus l'élargissement de la lumière.</summary>
        public float Gap(GameConfig cfg) => cfg.PipeGap + Widen;

        /// <summary>Angle du haut balancé (radians, positif = bas vers la droite) ; <paramref name="length"/> : du pivot au bas du haut.</summary>
        public float SwingAngle(float time, float length, GameConfig cfg)
        {
            if (Living != Living.Swing || length <= cfg.SwingAmplitude) return 0f;
            float max = (float)Math.Asin(cfg.SwingAmplitude / length);
            return max * (float)Math.Sin(LivingPhase + time * 2.0 * Math.PI / cfg.SwingPeriod);
        }

        /// <summary>Recul de chaque moitié d'une paire qui respire, en px (0 à <see cref="GameConfig.BreatheAmplitude"/>).</summary>
        public float BreatheAt(float time, GameConfig cfg)
        {
            if (Living != Living.Breathe) return 0f;
            return cfg.BreatheAmplitude * 0.5f * (1f - (float)Math.Cos(LivingPhase + time * 2.0 * Math.PI / cfg.BreathePeriod));
        }

        /// <summary>Phase de l'éclair dans [0, 1) : allumé tant qu'elle est sous <see cref="GameConfig.PulseOnRatio"/>.</summary>
        public float PulsePhase(float time, GameConfig cfg)
        {
            double t = time / cfg.PulsePeriod + LivingPhase / (2.0 * Math.PI);
            return (float)(t - Math.Floor(t));
        }

        public bool PulseOn(float time, GameConfig cfg) => Living == Living.Pulse && PulsePhase(time, cfg) < cfg.PulseOnRatio;

        /// <summary>Hauteur du haut qui tombe au-dessus de sa place, en px ; <paramref name="distance"/> : bord gauche moins centre du phénix.</summary>
        public float DropAt(float distance, GameConfig cfg)
        {
            if (Living != Living.Drop) return 0f;
            float k = (distance - (cfg.DropDistance - cfg.DropFall)) / cfg.DropFall;
            if (k <= 0f) return 0f;
            if (k >= 1f) return cfg.DropHeight;
            // Chute accélérée : lente au départ, rapide à l'arrivée.
            return cfg.DropHeight * (1f - (1f - k) * (1f - k));
        }

        /// <summary>Décalage vertical au temps de simulation <paramref name="time"/> (paires mobiles).</summary>
        public float ShiftAt(float time, GameConfig cfg)
        {
            if (MoveAmplitude == 0f) return 0f;
            return MoveAmplitude * (float)Math.Sin(MovePhase + time * 2.0 * Math.PI / cfg.PipeMovePeriod);
        }
    }

    /// <summary>
    /// Paires de tuyaux actives, dans un tampon circulaire de taille fixe :
    /// aucune allocation pendant la partie (§18.2). Au plus 3 paires sont visibles en 9:16, 4 en 3:4.
    /// </summary>
    public sealed class PipeField
    {
        readonly PipePair[] _pairs;
        int _head;
        int _count;
        int _nextId;

        public PipeField(int capacity = 4)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            _pairs = new PipePair[capacity];
        }

        /// <summary>
        /// Distance entre la dernière paire et la prochaine (bord gauche à bord gauche), choisie par la
        /// simulation à l'apparition de la dernière ; 0 = <see cref="GameConfig.PipeSpacing"/>.
        /// </summary>
        public float NextSpacing;

        public int Count => _count;
        public int Capacity => _pairs.Length;

        /// <summary>Paire i, de la plus ancienne (0, la plus à gauche) à la plus récente.</summary>
        public ref PipePair this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _pairs[(_head + index) % _pairs.Length];
            }
        }

        public ref PipePair Last => ref this[_count - 1];

        public void Clear()
        {
            _head = 0;
            _count = 0;
            NextSpacing = 0f;
        }

        public void Spawn(float x, int gapTop)
        {
            if (_count == _pairs.Length) RemoveFirst();
            int slot = (_head + _count) % _pairs.Length;
            _pairs[slot] = new PipePair { Id = _nextId++, X = x, PrevX = x, GapTop = gapTop, BaseTop = gapTop, Scored = false };
            _count++;
        }

        public void SpawnRandom(float x, Rng rng, GameConfig cfg) => Spawn(x, rng.Range(cfg.GapTopMin, cfg.GapTopMax));

        public void RemoveFirst()
        {
            if (_count == 0) return;
            _head = (_head + 1) % _pairs.Length;
            _count--;
        }

        public void SavePrevious()
        {
            for (int i = 0; i < _count; i++)
            {
                ref var p = ref this[i];
                p.PrevX = p.X;
                p.PrevShift = p.Shift;
                p.PrevWiden = p.Widen;
            }
        }

        /// <summary>Met à jour le décalage vertical des paires mobiles.</summary>
        public void UpdateMotion(float time, GameConfig cfg)
        {
            for (int i = 0; i < _count; i++)
            {
                ref var p = ref this[i];
                p.Shift = p.ShiftAt(time, cfg);
            }
        }

        /// <summary>
        /// Défilement, suppression et apparition pour un pas (§7.3, §7.4). L'apparition se
        /// base sur la position du dernier tuyau, pas sur un minuteur : l'espacement est
        /// exactement <see cref="NextSpacing"/> (<see cref="GameConfig.PipeSpacing"/> par défaut).
        /// </summary>
        /// <param name="viewMargin">
        /// Largeur visible au-delà de l'écran logique de chaque côté, en px (0 en 9:16). Les tuyaux
        /// apparaissent et disparaissent d'autant plus loin, donc toujours hors champ. Les positions
        /// et l'ordre des tirages ne changent pas : seule l'apparition est plus précoce.
        /// </param>
        /// <param name="speedFactor">Multiplicateur du défilement (étoile de vitesse).</param>
        /// <param name="spawn">Faux : plus aucune paire n'apparaît (fin d'une étape du Voyage).</param>
        /// <returns>Vrai si une nouvelle paire est apparue (c'est alors <see cref="Last"/>).</returns>
        public bool Advance(float dt, Rng rng, GameConfig cfg, float viewMargin = 0f, float speedFactor = 1f, bool spawn = true)
        {
            float dx = cfg.ScrollSpeed * speedFactor * dt;
            for (int i = 0; i < _count; i++) this[i].X -= dx;
            if (_count > 0 && this[0].X + cfg.PipeWidth < -cfg.PipeDespawnMargin - viewMargin) RemoveFirst();
            float spacing = NextSpacing > 0f ? NextSpacing : cfg.PipeSpacing;
            if (spawn && _count > 0 && Last.X <= cfg.Width + cfg.SpawnLookahead + viewMargin - spacing)
            {
                SpawnRandom(Last.X + spacing, rng, cfg);
                Last.SpacingBefore = spacing;
                NextSpacing = 0f;
                return true;
            }
            return false;
        }
    }
}
