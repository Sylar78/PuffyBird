namespace ElementalPhenix.Core
{
    /// <summary>Une étoile de vitesse, centre en px logiques (y vers le bas).</summary>
    public struct Star
    {
        public int Id;
        public bool Active;
        public float X;
        public float PrevX;
        public float Y;
        /// <summary>Élément de l'objet (projectiles du gardien), <see cref="PhoenixElement.None"/> sinon.</summary>
        public PhoenixElement Kind;
    }

    /// <summary>
    /// Objets ponctuels qui défilent avec les tuyaux, dans un tableau de taille fixe (aucune
    /// allocation en jeu) : étoiles de vitesse, éclats d'élément, courants et projectiles du gardien.
    /// </summary>
    public sealed class StarField
    {
        readonly Star[] _stars;
        int _nextId;

        public StarField(int capacity = 4)
        {
            _stars = new Star[capacity];
        }

        public int Capacity => _stars.Length;

        /// <summary>Emplacement i (0 à Capacity − 1), actif ou non.</summary>
        public ref Star this[int index] => ref _stars[index];

        public int ActiveCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _stars.Length; i++) if (_stars[i].Active) n++;
                return n;
            }
        }

        public void Clear()
        {
            for (int i = 0; i < _stars.Length; i++) _stars[i].Active = false;
        }

        public void Spawn(float x, float y, PhoenixElement kind = PhoenixElement.None)
        {
            int slot = -1;
            for (int i = 0; i < _stars.Length; i++)
            {
                if (!_stars[i].Active)
                {
                    slot = i;
                    break;
                }
            }
            if (slot < 0) return;
            _stars[slot] = new Star { Id = _nextId++, Active = true, X = x, PrevX = x, Y = y, Kind = kind };
        }

        public void SavePrevious()
        {
            for (int i = 0; i < _stars.Length; i++) _stars[i].PrevX = _stars[i].X;
        }

        /// <param name="radius">Demi-largeur de l'objet pour sa disparition hors champ (rayon de l'étoile par défaut).</param>
        public void Advance(float dx, GameConfig cfg, float viewMargin, float radius = -1f)
        {
            if (radius < 0f) radius = cfg.StarRadius;
            for (int i = 0; i < _stars.Length; i++)
            {
                ref var s = ref _stars[i];
                if (!s.Active) continue;
                s.X -= dx;
                if (s.X + radius < -cfg.PipeDespawnMargin - viewMargin) s.Active = false;
            }
        }
    }
}
