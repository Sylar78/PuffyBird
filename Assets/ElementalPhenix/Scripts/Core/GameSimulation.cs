using System;

namespace ElementalPhenix.Core
{
    /// <summary>
    /// Simulation complète d'une partie (§5, §19), indépendante du rendu et de Unity.
    /// Chaque appel à <see cref="Step"/> avance d'un pas fixe <see cref="GameConfig.Step"/>.
    /// Les entrées sont mises en file et traitées au début du pas suivant (§15).
    /// </summary>
    public sealed class GameSimulation
    {
        const int MaxPendingPresses = 8;

        // Réglages de la partie en cours : ceux du mode classique, ou ceux de l'étape du Voyage.
        GameConfig _cfg;
        readonly GameConfig _baseCfg;
        readonly GameConfig[] _stageCfgs;
        readonly IScoreStorage _storage;
        readonly Rng _rng;
        // Tirages des extensions (tuyaux mobiles, étoiles) : séparés, pour que la suite des
        // ouvertures reste celle de la spec à graine égale.
        readonly Rng _bonusRng;
        // Éclats et courants : troisième générateur, pour ne pas décaler les tirages des extensions plus anciennes.
        readonly Rng _lootRng;
        readonly PipeField _pipes = new PipeField(4);
        readonly StarField _stars = new StarField(4);
        readonly StarField _shards = new StarField(4);
        readonly StarField _currents = new StarField(4);
        // Projectiles du gardien.
        readonly StarField _projectiles = new StarField(4);
        // Projectiles du gardien : quatrième générateur, pour garder les suites des autres.
        readonly Rng _shotRng;
        // Obstacles vivants : cinquième générateur, pour garder les suites des autres.
        readonly Rng _livingRng;
        readonly Bird _bird = new Bird();
        readonly bool _bestReadable;

        int _pendingPresses;
        float _dieSoundTimer;
        float _fadeOut;
        float _fadeIn;
        bool _fadeToTitle;
        int _pairsSpawned;
        bool _dailyPending;
        uint _dailySeed;
        bool _journeyPending;
        int _journeyPendingStage;
        float _clearTime;
        float _boostTime;
        float _speedFactor = 1f;
        // Pouvoirs d'élément : ralenti de l'eau, souffle du vent, ouvertures que la lumière doit encore écarter.
        float _slowTime;
        float _timeScale = 1f;
        float _guideTime;
        int _guideTarget = -1;
        int _lightPending;
        GameEvents _events;

        public GameSimulation(GameConfig cfg, IScoreStorage storage, uint seed, bool startOnTitle = true)
        {
            _cfg = cfg ?? throw new ArgumentNullException(nameof(cfg));
            _baseCfg = cfg;
            _stageCfgs = new GameConfig[cfg.Journey.Length];
            for (int i = 0; i < _stageCfgs.Length; i++) _stageCfgs[i] = cfg.ForStage(i);
            _storage = storage ?? new MemoryScoreStorage();
            _rng = new Rng(seed);
            _bonusRng = new Rng(seed ^ 0x9E3779B9u);
            _lootRng = new Rng(seed ^ 0x85EBCA6Bu);
            _shotRng = new Rng(seed ^ 0xC2B2AE35u);
            _livingRng = new Rng(seed ^ 0x27D4EB2Fu);
            _bestReadable = _storage.TryReadBest(out int best);
            Best = _bestReadable ? Math.Max(0, best) : 0;
            ResetRun();
            if (startOnTitle) SetState(GameState.Title);
            _events = GameEvents.None;
        }

        /// <summary>Réglages de la partie en cours (ceux de l'étape en mode Voyage).</summary>
        public GameConfig Config => _cfg;
        /// <summary>
        /// La partie est une étape du Voyage des éléments (<see cref="JourneyStage"/>) : décor et règle
        /// imposés, objectif de score, aucun record ni médaille. Les essais s'enchaînent jusqu'à ACCUEIL.
        /// </summary>
        public bool IsJourney { get; private set; }
        /// <summary>Étape du Voyage en cours (0 à <c>Journey.Length − 1</c>).</summary>
        public int JourneyStage { get; private set; }
        /// <summary>Points à marquer pour réussir l'étape (0 hors Voyage).</summary>
        public int JourneyGoal => IsJourney ? _baseCfg.Journey[JourneyStage].Goal : 0;
        /// <summary>L'objectif de l'étape est atteint : l'oiseau plane jusqu'à l'écran de fin, sans obstacle ni collision.</summary>
        public bool StageCleared { get; private set; }
        /// <summary>La dernière étape est réussie : le prochain tap ramène à l'écran titre.</summary>
        public bool JourneyComplete => IsJourney && StageCleared && JourneyStage == _baseCfg.Journey.Length - 1;
        /// <summary>La partie (et les suivantes, jusqu'au retour à l'accueil) suit le défi du jour : même graine, donc mêmes tuyaux et même décor pour tous.</summary>
        public bool IsDaily { get; private set; }
        public GameState State { get; private set; }
        /// <summary>Secondes écoulées dans l'état courant.</summary>
        public float StateTime { get; private set; }
        /// <summary>Secondes de simulation totales (animations sinusoïdales).</summary>
        public float Time { get; private set; }
        public int Score { get; private set; }
        public int Best { get; private set; }
        public bool NewBest { get; private set; }
        public Bird Bird => _bird;
        public PipeField Pipes => _pipes;
        public StarField Stars => _stars;
        /// <summary>Éclats d'élément à ramasser (rayon <see cref="GameConfig.ShardRadius"/>).</summary>
        public StarField Shards => _shards;
        /// <summary>Courants ascendants (Voyage, abysses) : colonnes de demi-largeur <see cref="GameConfig.CurrentHalfWidth"/> ; Y est inutilisé.</summary>
        public StarField Currents => _currents;
        /// <summary>Projectiles du gardien (rayon <see cref="GameConfig.ProjectileRadius"/>), plus rapides que le décor.</summary>
        public StarField Projectiles => _projectiles;
        /// <summary>Éclats ramassés pendant la partie en cours.</summary>
        public int ShardsThisRun { get; private set; }
        /// <summary>Braises de la jauge qui rallume une flamme (0 à <see cref="GameConfig.FlameEmberCost"/>).</summary>
        public int Embers { get; private set; }
        /// <summary>Flammes du phénix (1 à <see cref="GameConfig.MaxFlames"/>) : le choc qui éteint la dernière termine la partie.</summary>
        public int Flames { get; private set; }
        /// <summary>Secondes intouchables restantes après une flamme perdue.</summary>
        public float GraceTime => _graceTime;
        float _graceTime;
        /// <summary>Le gardien du monde est là : ses paires sont apparues et l'étape n'est pas encore réussie.</summary>
        public bool GuardianActive => IsJourney && _guardianShown && !StageCleared;
        bool _guardianShown;
        /// <summary>Multiplicateur du défilement : 1, ou jusqu'à <see cref="GameConfig.StarBoostFactor"/> après une étoile.</summary>
        public float SpeedFactor => _speedFactor;
        /// <summary>Secondes d'accélération restantes (0 sans étoile).</summary>
        public float BoostTime => _boostTime;
        /// <summary>Intensité de l'accélération dans [0, 1], pour les effets visuels.</summary>
        public float BoostAmount => (_speedFactor - 1f) / (_cfg.StarBoostFactor - 1f);
        /// <summary>
        /// L'étoile protège l'oiseau : tant que son effet dure, toucher un tuyau la consomme au lieu
        /// de terminer la partie. Le sol tue toujours.
        /// </summary>
        public bool Shielded => State == GameState.Playing && _boostTime > 0f;

        /// <summary>
        /// Élément du phénix choisi (fixé par le rendu d'après le catalogue). <see cref="PhoenixElement.None"/> :
        /// aucun pouvoir, le jeu de la spec.
        /// </summary>
        public PhoenixElement Element { get; set; }
        /// <summary>Le pouvoir d'élément agit dans cette partie : un élément, et le Voyage ou les pouvoirs autorisés en classique.</summary>
        public bool PowersActive => Element != PhoenixElement.None && (IsJourney || _baseCfg.ElementPowersInClassic);
        /// <summary>Jauge d'élément (0 à <see cref="GameConfig.PowerChargeCost"/>).</summary>
        public int ElementCharge { get; private set; }
        /// <summary>Jauge pleine : le pouvoir se déclenchera à l'approche du prochain obstacle.</summary>
        public bool PowerReady => PowersActive && ElementCharge >= _cfg.PowerChargeCost;
        /// <summary>Paire visée par le dernier pouvoir déclenché, ou −1.</summary>
        public int PowerPipeId { get; private set; } = -1;
        /// <summary>Échelle du temps de jeu : 1, ou jusqu'à <see cref="GameConfig.WaterTimeScale"/> pendant la marée lente.</summary>
        public float TimeScale => _timeScale;
        /// <summary>Intensité du ralenti dans [0, 1], pour les effets visuels.</summary>
        public float SlowAmount => (1f - _timeScale) / (1f - _cfg.WaterTimeScale);
        /// <summary>Le courant porteur mène le phénix vers l'ouverture visée.</summary>
        public bool Guiding => State == GameState.Playing && _guideTime > 0f;
        /// <summary>Secondes restantes du courant porteur (0 sans souffle), et paire visée.</summary>
        public float GuideTime => _guideTime;
        public int GuideTarget => _guideTarget;
        /// <summary>Secondes restantes de la marée lente (temps réel).</summary>
        public float SlowTime => _slowTime;

        float _viewMargin;

        /// <summary>
        /// Largeur visible au-delà de l'écran logique, de chaque côté, en px (0 en 9:16), bornée à
        /// <see cref="GameConfig.MaxViewMargin"/>. Fixée par le rendu selon le format de l'écran.
        /// </summary>
        public float ViewMargin
        {
            get => _viewMargin;
            set => _viewMargin = Math.Max(0f, Math.Min(_cfg.MaxViewMargin, value));
        }
        /// <summary>Distance totale défilée en px ; figée pendant DYING et OVER (sauf après une étape réussie du Voyage).</summary>
        public double ScrollDistance { get; private set; }
        public double PrevScrollDistance { get; private set; }
        public float GroundOffset { get; private set; }
        /// <summary>Temps restant du flash blanc ; alpha = Flash / FlashTime.</summary>
        public float Flash { get; private set; }
        public BirdColor BirdColor { get; private set; }
        public Theme Theme { get; private set; }
        public int RunId { get; private set; }
        /// <summary>Identifiant de la paire touchée, ou -1.</summary>
        public int HitPipeId { get; private set; } = -1;
        /// <summary>Identifiant de la dernière paire traversée grâce à l'étoile, ou -1.</summary>
        public int ShieldPipeId { get; private set; } = -1;
        public bool DiedOnGround { get; private set; }
        public Medal Medal => IsJourney ? Medal.None : Medals.For(Score, _cfg);
        public bool Muted
        {
            get => _storage.Muted;
            set => _storage.Muted = value;
        }

        /// <summary>Opacité du fondu au noir (0 = invisible, 1 = noir).</summary>
        public float FadeAlpha
        {
            get
            {
                if (_fadeOut > 0f) return 1f - _fadeOut / _cfg.FadeTime;
                if (_fadeIn > 0f) return _fadeIn / _cfg.FadeTime;
                return 0f;
            }
        }

        /// <summary>Vrai pendant le fondu sortant : les entrées sont ignorées.</summary>
        public bool IsFadingOut => _fadeOut > 0f;

        public bool CanRestart => State == GameState.Over && StateTime > _cfg.OverInputDelay && !IsFadingOut;

        /// <summary>La partie a déjà eu sa seconde chance (une seule par partie).</summary>
        public bool Continued { get; private set; }

        /// <summary>Seconde chance possible : écran de fin, pas encore utilisée.</summary>
        public bool CanContinue => State == GameState.Over && !Continued && !IsFadingOut && !StageCleared;

        /// <summary>
        /// Seconde chance (vidéo récompensée choisie par le joueur) : l'oiseau repart de sa position
        /// de départ en <see cref="GameState.Ready"/>, avec le même score et le même décor ; les
        /// tuyaux et les étoiles sont retirés, le prochain tap relance la partie comme au début.
        /// </summary>
        public void ContinueRun()
        {
            if (!CanContinue) return;
            Continued = true;
            Flames = 1;
            Embers = 0;
            _graceTime = 0f;
            _bird.Reset(_cfg.BirdStartY);
            ClearField();
            _events |= GameEvents.Swoosh;
            SetState(GameState.Ready);
        }

        /// <summary>Retire tuyaux, étoiles, éclats et courants, et efface la chute en cours.</summary>
        void ClearField()
        {
            _pipes.Clear();
            _stars.Clear();
            _shards.Clear();
            _currents.Clear();
            _projectiles.Clear();
            _boostTime = 0f;
            _speedFactor = 1f;
            StopPowers();
            Flash = 0f;
            HitPipeId = -1;
            ShieldPipeId = -1;
            DiedOnGround = false;
            _dieSoundTimer = 0f;
        }

        /// <summary>Arrête le ralenti, le souffle et l'écartement en attente (la jauge reste).</summary>
        void StopPowers()
        {
            _slowTime = 0f;
            _timeScale = 1f;
            _guideTime = 0f;
            _guideTarget = -1;
            _lightPending = 0;
        }

        public void Press()
        {
            if (_pendingPresses < MaxPendingPresses) _pendingPresses++;
        }

        /// <summary>Pause automatique quand l'application perd le focus pendant une partie (§4.4).</summary>
        public void Pause()
        {
            if (State == GameState.Playing) SetState(GameState.Paused);
        }

        public void Resume()
        {
            if (State == GameState.Paused) SetState(GameState.Playing);
        }

        /// <summary>
        /// Abandon de la partie (bouton ACCUEIL des paramètres) : fondu au noir puis écran titre,
        /// avec un nouveau décor. Le score de la partie abandonnée n'est pas enregistré.
        /// </summary>
        public void QuitToTitle()
        {
            if (State == GameState.Title || IsFadingOut) return;
            // Figée pendant le fondu : l'oiseau ne peut plus mourir ni marquer.
            Pause();
            BeginTransition();
            _fadeToTitle = true;
        }

        /// <summary>
        /// Lance le défi du jour depuis l'écran titre : fondu, puis une partie dont toute la suite
        /// aléatoire (ouvertures, étoiles, mouvements, décor) vient de <paramref name="seed"/>. Chaque nouvel
        /// essai repart de la même graine ; ACCUEIL (<see cref="QuitToTitle"/>) quitte le défi.
        /// </summary>
        public void StartDaily(uint seed)
        {
            if (State != GameState.Title || IsFadingOut) return;
            _dailyPending = true;
            _dailySeed = seed;
            BeginTransition();
        }

        /// <summary>
        /// Lance une étape du Voyage des éléments depuis l'écran titre : fondu, puis la partie avec le
        /// décor et la règle de l'étape. Une étape réussie mène à la suivante au tap ; ACCUEIL quitte le Voyage.
        /// </summary>
        public void StartJourney(int stage)
        {
            if (State != GameState.Title || IsFadingOut) return;
            _journeyPending = true;
            _journeyPendingStage = Math.Max(0, Math.Min(_baseCfg.Journey.Length - 1, stage));
            BeginTransition();
        }

        public GameEvents ConsumeEvents()
        {
            var e = _events;
            _events = GameEvents.None;
            return e;
        }

        public void Step()
        {
            float dt = _cfg.Step;
            ProcessPresses();

            PrevScrollDistance = ScrollDistance;
            _bird.PrevY = _bird.Y;
            _pipes.SavePrevious();
            _stars.SavePrevious();
            _projectiles.SavePrevious();

            // En pause, tout est figé, sauf le fondu d'un retour à l'accueil.
            if (State == GameState.Paused && !IsFadingOut) return;

            // Marée lente : le temps du jeu ralentit (défilement, chute, tuyaux mobiles, étoile), pas les écrans.
            if (State == GameState.Playing) ElementPowers.StepSlow(ref _slowTime, ref _timeScale, dt, _cfg);
            float gdt = dt * _timeScale;
            Time += gdt;
            StateTime += dt;
            if (Flash > 0f) Flash = Math.Max(0f, Flash - dt);
            UpdateTransition(dt);
            UpdateDieSound(dt);

            // Après une étape réussie, le vol continue derrière l'écran de fin.
            bool scrolling = State == GameState.Title || State == GameState.Ready || State == GameState.Playing
                || (State == GameState.Over && StageCleared);
            if (scrolling)
            {
                if (State == GameState.Playing)
                {
                    StepBoost(ref _boostTime, ref _speedFactor, gdt, _cfg);
                    if (_graceTime > 0f) _graceTime = Math.Max(0f, _graceTime - dt);
                }
                float dx = _cfg.ScrollSpeed * _speedFactor * gdt;
                ScrollDistance += dx;
                GroundOffset = (GroundOffset + dx) % _cfg.GroundPattern;
                _bird.AnimateWings(gdt, _cfg);
            }

            if (State == GameState.Title || State == GameState.Ready)
            {
                _bird.Y = _cfg.BirdStartY + (float)Math.Sin(Time * Math.PI * 2.0 * _cfg.BobFrequency) * _cfg.BobAmplitude;
                _bird.Rot = 0f;
                return;
            }

            if (State == GameState.Over && StageCleared)
            {
                Glide(dt);
                _pipes.Advance(dt, _rng, _cfg, _viewMargin, _speedFactor, spawn: false);
                AdvanceFloaters(_cfg.ScrollSpeed * _speedFactor * dt);
                return;
            }

            if (State == GameState.Playing || State == GameState.Dying)
            {
                float rotSpeed = State == GameState.Dying ? _cfg.RotSpeedDying : _cfg.RotSpeed;
                if (StageCleared) Glide(dt);
                else _bird.Integrate(gdt, rotSpeed, _cfg, State == GameState.Playing ? PlayingAcceleration(gdt) : _cfg.GustAt(Time));
                if (_bird.Y + _cfg.BirdHeight >= _cfg.GroundY)
                {
                    _bird.Y = _cfg.GroundY - _cfg.BirdHeight;
                    if (State == GameState.Playing && !StageCleared && AbsorbHit())
                    {
                        // Flamme perdue (ou déjà intouchable) : le phénix rebondit sur le sol.
                        _bird.Vy = _cfg.FlapVelocity;
                    }
                    else
                    {
                        Die(true);
                        return;
                    }
                }
            }

            if (State != GameState.Playing) return;

            if (_pipes.Advance(gdt, _rng, _cfg, _viewMargin, _speedFactor, spawn: !StageCleared)) OnPairSpawned();
            _pipes.UpdateMotion(Time, _cfg);
            AdvanceFloaters(_cfg.ScrollSpeed * _speedFactor * gdt);
            UpdateWiden(gdt);

            if (StageCleared)
            {
                _clearTime += dt;
                if (_clearTime >= _cfg.JourneyClearTime)
                {
                    SetState(GameState.Over);
                    _events |= GameEvents.Swoosh;
                }
                return;
            }

            float cx = _cfg.BirdCenterX;
            float cy = _bird.CenterY(_cfg);
            TriggerPower(cx);
            for (int i = 0; i < _stars.Capacity; i++)
            {
                ref var star = ref _stars[i];
                if (!star.Active || !Collision.CircleCircle(cx, cy, _cfg.BirdRadius, star.X, star.Y, _cfg.StarRadius)) continue;
                star.Active = false;
                _boostTime = _cfg.StarBoostDuration;
                _events |= GameEvents.Star;
            }
            for (int i = 0; i < _shards.Capacity; i++)
            {
                ref var shard = ref _shards[i];
                if (!shard.Active || !Collision.CircleCircle(cx, cy, _cfg.BirdRadius, shard.X, shard.Y, _cfg.ShardRadius)) continue;
                shard.Active = false;
                ShardsThisRun++;
                AddEmbers(_cfg.EmbersPerShard);
                AddCharge(_cfg.PowerChargePerShard);
                _events |= GameEvents.Shard;
            }
            if (HitByProjectile(cx, cy)) return;
            for (int i = 0; i < _pipes.Count; i++)
            {
                ref var p = ref _pipes[i];
                // Le score est testé avant la collision de la même paire (§9.3).
                if (!p.Scored && cx >= p.X + _cfg.PipeWidth * 0.5f)
                {
                    p.Scored = true;
                    Score++;
                    _events |= GameEvents.Point;
                    AddCharge(_cfg.PowerChargePerPoint);
                    AddEmbers(_cfg.EmbersPerPoint);
                    if (IsJourney)
                    {
                        if (Score >= JourneyGoal)
                        {
                            // Objectif atteint : plus de tuyau ni de collision, l'oiseau plane jusqu'à l'écran de fin.
                            StageCleared = true;
                            _clearTime = 0f;
                            _boostTime = 0f;
                            StopPowers();
                            _projectiles.Clear();
                            _events |= GameEvents.StageCleared;
                            return;
                        }
                    }
                    else
                    {
                        if (Medals.For(Score, _cfg) != Medals.For(Score - 1, _cfg)) _events |= GameEvents.Milestone;
                    }
                }
                if (p.Pierced) continue;
                if (Collision.HitsObstacle(cx, cy, _cfg.BirdRadius, p, p.OpeningTop, p.X, Time, _cfg))
                {
                    if (_graceTime > 0f)
                    {
                        // Intouchable après une flamme perdue : l'obstacle est traversé.
                        p.Pierced = true;
                        continue;
                    }
                    if (p.ShadowGuard)
                    {
                        // Pas de l'ombre : le phénix se fond dans l'ombre et réapparaît au milieu de
                        // l'ouverture, sans élan ; cette paire ne peut plus le toucher.
                        p.ShadowGuard = false;
                        p.Pierced = true;
                        _bird.Y = ElementPowers.OpeningCenter(p, _cfg) - _cfg.BirdHeight * 0.5f;
                        _bird.PrevY = _bird.Y;
                        _bird.Vy = 0f;
                        _bird.Rot = 0f;
                        _events |= GameEvents.ShadowStep;
                        continue;
                    }
                    if (_boostTime > 0f)
                    {
                        ShieldPipeId = p.Id;
                        // L'étoile est perdue : l'oiseau traverse cette paire sans mourir, et la vitesse
                        // et son éclat redescendent à la normale.
                        p.Pierced = true;
                        _boostTime = 0f;
                        _events |= GameEvents.StarShield;
                        continue;
                    }
                    if (AbsorbHit())
                    {
                        // Une flamme s'éteint : le phénix traverse cette paire et la partie continue.
                        ShieldPipeId = p.Id;
                        p.Pierced = true;
                        continue;
                    }
                    HitPipeId = p.Id;
                    Die(false);
                    return;
                }
                if (p.GrazeReported) continue;
                // Frôlement : tuyau approché à moins de NearMissDistance pendant la traversée, signalé
                // quand l'oiseau l'a dépassé sans le toucher.
                // (Pas pour un obstacle vivant : sa géométrie bouge, le frôlement n'y serait pas fiable.)
                if (p.Living == Living.None && cx + _cfg.BirdRadius > p.X && cx - _cfg.BirdRadius < p.X + _cfg.PipeWidth
                    && Collision.PipeGap(cx, cy, _cfg.BirdRadius, p.OpeningTop, p.X, _cfg, p.Kind, p.Gap(_cfg)) <= _cfg.NearMissDistance)
                {
                    p.Grazed = true;
                }
                if (p.Grazed && cx - _cfg.BirdRadius >= p.X + _cfg.PipeWidth)
                {
                    p.GrazeReported = true;
                    _events |= GameEvents.NearMiss;
                }
            }
        }

        /// <summary>Nouvelle partie : décor tiré au hasard, état READY (§19 resetRun).</summary>
        public void ResetRun()
        {
            // L'oiseau est toujours de la même couleur, mais le tirage de §6.8 est conservé :
            // la suite des ouvertures pour une graine donnée reste celle de la spec.
            if (_dailyPending)
            {
                IsDaily = true;
                IsJourney = false;
                _dailyPending = false;
            }
            else if (_journeyPending)
            {
                IsJourney = true;
                IsDaily = false;
                JourneyStage = _journeyPendingStage;
                _journeyPending = false;
            }
            else if (_fadeToTitle)
            {
                IsDaily = false;
                IsJourney = false;
            }
            else if (IsJourney && StageCleared)
            {
                // Étape réussie : la suivante (la dernière ramène à l'écran titre, voir HandlePress).
                JourneyStage = Math.Min(JourneyStage + 1, _baseCfg.Journey.Length - 1);
            }
            _cfg = IsJourney ? _stageCfgs[JourneyStage] : _baseCfg;
            StageCleared = false;
            _clearTime = 0f;
            if (IsDaily)
            {
                _rng.Reseed(_dailySeed);
                _bonusRng.Reseed(_dailySeed ^ 0x9E3779B9u);
                _lootRng.Reseed(_dailySeed ^ 0x85EBCA6Bu);
                _shotRng.Reseed(_dailySeed ^ 0xC2B2AE35u);
                _livingRng.Reseed(_dailySeed ^ 0x27D4EB2Fu);
            }
            _rng.Range(0, 2);
            BirdColor = _cfg.BirdColor;
            Theme = (Theme)_rng.Range(0, _cfg.ThemeCount - 1);
            if (IsJourney) Theme = _baseCfg.Journey[JourneyStage].Theme;
            _bird.Reset(_cfg.BirdStartY);
            _pipes.Clear();
            _stars.Clear();
            _shards.Clear();
            _currents.Clear();
            _projectiles.Clear();
            _pairsSpawned = 0;
            ShardsThisRun = 0;
            Embers = 0;
            Flames = _cfg.MaxFlames;
            _graceTime = 0f;
            _guardianShown = false;
            _boostTime = 0f;
            _speedFactor = 1f;
            StopPowers();
            ElementCharge = 0;
            PowerPipeId = -1;
            Score = 0;
            NewBest = false;
            Continued = false;
            Flash = 0f;
            HitPipeId = -1;
            ShieldPipeId = -1;
            DiedOnGround = false;
            _dieSoundTimer = 0f;
            RunId++;
            SetState(GameState.Ready);
            _events |= GameEvents.NewRun;
        }

        void ProcessPresses()
        {
            while (_pendingPresses > 0)
            {
                _pendingPresses--;
                HandlePress();
            }
        }

        void HandlePress()
        {
            if (IsFadingOut) return;
            switch (State)
            {
                case GameState.Title:
                    BeginTransition();
                    break;
                case GameState.Ready:
                    SetState(GameState.Playing);
                    _events |= GameEvents.RunStarted;
                    _pipes.SpawnRandom(_cfg.FirstPipeX, _rng, _cfg);
                    OnPairSpawned();
                    Flap();
                    break;
                case GameState.Playing:
                    if (!StageCleared) Flap();
                    break;
                case GameState.Paused:
                    Resume();
                    break;
                case GameState.Over:
                    if (StateTime <= _cfg.OverInputDelay) break;
                    BeginTransition();
                    // Voyage terminé : retour à l'écran titre.
                    if (JourneyComplete) _fadeToTitle = true;
                    break;
            }
        }

        /// <summary>
        /// Extensions appliquées à la paire qui vient d'apparaître, tirées avec le second générateur :
        /// <list type="bullet">
        /// <item>parfois un tuyau seul, plus long, dont l'ouverture touche le haut de l'écran ou le sol,
        /// du côté de l'ouverture précédente pour rester franchissable ;</item>
        /// <item>à partir de <see cref="GameConfig.MovingPipesFromScore"/> paires, un mouvement vertical
        /// une fois sur deux environ ;</item>
        /// <item>parfois une étoile de vitesse à mi-chemin de la paire précédente ;</item>
        /// <item>la distance jusqu'à la paire suivante : parfois une pause sans tuyau, et un peu plus
        /// de place après un tuyau seul pour rejoindre l'ouverture suivante.</item>
        /// </list>
        /// </summary>
        void OnPairSpawned()
        {
            int index = _pairsSpawned++;
            ref var last = ref _pipes.Last;
            float spacing = _cfg.PipeSpacing;
            int guardianStep = GuardianStepOf();

            if (guardianStep >= 0)
            {
                // Gardien : paire fixe dont l'ouverture suit le motif du monde, espacement normal.
                last.BaseTop = GuardianTop(guardianStep);
                if (!_guardianShown)
                {
                    _guardianShown = true;
                    _events |= GameEvents.Guardian;
                }
            }
            else if (index >= _cfg.SinglePipeFromPair && _pipes.Count >= 2 && _bonusRng.NextFloat() < _cfg.SinglePipeChance)
            {
                ref var prev = ref _pipes[_pipes.Count - 2];
                float middle = (_cfg.GroundY - _cfg.PipeGap) * 0.5f;
                if (prev.Kind == PipeKind.Pair && prev.BaseTop + prev.MoveAmplitude <= middle)
                {
                    last.Kind = PipeKind.BottomOnly;
                    last.BaseTop = 0f;
                }
                else if (prev.Kind == PipeKind.Pair && prev.BaseTop - prev.MoveAmplitude >= middle)
                {
                    last.Kind = PipeKind.TopOnly;
                    last.BaseTop = _cfg.GroundY - _cfg.PipeGap;
                }
                if (last.Kind != PipeKind.Pair) spacing = _cfg.AfterSinglePipeSpacing;
            }
            if (guardianStep < 0 && index >= _cfg.MovingPipesFromScore && last.Kind == PipeKind.Pair && _bonusRng.NextFloat() < _cfg.MovingPipeChance)
            {
                last.MoveAmplitude = _cfg.PipeMoveAmplitude;
                last.MovePhase = (float)(_bonusRng.NextFloat() * 2.0 * Math.PI);
                last.Shift = last.ShiftAt(Time, _cfg);
                last.PrevShift = last.Shift;
            }
            // Obstacle vivant : seulement une paire fixe à deux obstacles, jamais pour le gardien. Les
            // deux tirages ont toujours lieu, pour garder la suite à graine égale.
            float livingRoll = _livingRng.NextFloat();
            float livingPhase = (float)(_livingRng.NextFloat() * 2.0 * Math.PI);
            if (guardianStep < 0 && index >= _cfg.LivingFirstPair && last.Kind == PipeKind.Pair && last.MoveAmplitude == 0f && livingRoll < _cfg.LivingChance)
            {
                last.Living = LivingOf(Theme);
                last.LivingPhase = livingPhase;
            }
            // Entre cette paire et la précédente : une étoile, sinon un courant, sinon un éclat (au plus un).
            // Les tirages ont toujours lieu, pour garder les suites des extensions à graine égale ; mais
            // l'intervalle d'un gardien (son projectile) ne reçoit rien d'autre.
            if (_pipes.Count >= 2)
            {
                ref var prev = ref _pipes[_pipes.Count - 2];
                float x = (prev.X + _cfg.PipeWidth + last.X) * 0.5f;
                float middle = (prev.BaseTop + last.BaseTop + _cfg.PipeGap) * 0.5f;
                bool free = guardianStep < 0;
                if (!free) SpawnProjectile(x, middle);
                if (index >= _cfg.StarFirstPair && _bonusRng.NextFloat() < _cfg.StarChance)
                {
                    float y = middle + (_bonusRng.NextFloat() * 2f - 1f) * _cfg.StarJitter;
                    if (free) _stars.Spawn(x, y);
                }
                else if (_cfg.CurrentChance > 0f && index >= _cfg.CurrentFirstPair && _lootRng.NextFloat() < _cfg.CurrentChance)
                {
                    if (free) _currents.Spawn(x, 0f);
                }
                else if (index >= _cfg.ShardFirstPair && _lootRng.NextFloat() < _cfg.ShardChance)
                {
                    // À l'écart du milieu, en haut ou en bas : il faut aller le chercher.
                    float side = _lootRng.NextFloat() < 0.5f ? -1f : 1f;
                    float y = middle + side * _cfg.ShardSpread * (0.5f + 0.5f * _lootRng.NextFloat());
                    y = Math.Max(_cfg.ShardMarginTop, Math.Min(_cfg.GroundY - _cfg.ShardMarginGround, y));
                    if (free) _shards.Spawn(x, y);
                }
            }
            // Révélation : les paires que la lumière n'a pas encore pu écarter (elles n'existaient pas).
            if (_lightPending > 0)
            {
                _lightPending--;
                last.WidenTarget = _cfg.LightWiden;
            }
            if (guardianStep < 0 && index >= _cfg.BreatherFromPair && _bonusRng.NextFloat() < _cfg.BreatherChance) spacing = _cfg.BreatherSpacing;
            _pipes.NextSpacing = spacing;
        }

        /// <summary>
        /// Projectile du gardien : lancé loin à droite et plus rapide que le décor, il croise le phénix au
        /// moment où le milieu de l'intervalle passe devant lui, à la hauteur du milieu des ouvertures.
        /// </summary>
        void SpawnProjectile(float x, float middle)
        {
            float cx = _cfg.BirdCenterX;
            float x0 = cx + (1f + _cfg.ProjectileSpeedRatio) * (x - cx);
            float y = middle + (_shotRng.NextFloat() * 2f - 1f) * _cfg.ProjectileJitter;
            _projectiles.Spawn(x0, y, GuardianElement(JourneyStage));
            _events |= GameEvents.GuardianAttack;
        }

        /// <summary>Mouvement des obstacles vivants de chaque monde.</summary>
        public static Living LivingOf(Theme theme)
        {
            switch (theme)
            {
                case Theme.City:
                case Theme.Japan:
                case Theme.Jungle:
                    return Living.Swing;
                case Theme.Storm:
                    return Living.Pulse;
                case Theme.Day:
                case Theme.Snow:
                    return Living.Drop;
                default:
                    return Living.Breathe;
            }
        }

        /// <summary>Élément des projectiles du gardien de l'étape <paramref name="stage"/> (un par monde, en boucle).</summary>
        public static PhoenixElement GuardianElement(int stage)
        {
            switch (stage % 5)
            {
                case 0: return PhoenixElement.Light;
                case 1: return PhoenixElement.Shadow;
                case 2: return PhoenixElement.Fire;
                case 3: return PhoenixElement.Wind;
                default: return PhoenixElement.Water;
            }
        }

        /// <summary>Un projectile touche le phénix : l'étoile le protège une fois, sinon la partie s'arrête.</summary>
        bool HitByProjectile(float cx, float cy)
        {
            for (int i = 0; i < _projectiles.Capacity; i++)
            {
                ref var shot = ref _projectiles[i];
                if (!shot.Active || !Collision.CircleCircle(cx, cy, _cfg.BirdRadius, shot.X, shot.Y, _cfg.ProjectileRadius)) continue;
                shot.Active = false;
                if (_graceTime > 0f) continue;
                if (_boostTime > 0f)
                {
                    _boostTime = 0f;
                    _events |= GameEvents.StarShield;
                    continue;
                }
                if (AbsorbHit()) continue;
                HitPipeId = -1;
                Die(false);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Rang de la paire qui vient d'apparaître dans le motif du gardien (0 à <see cref="GameConfig.GuardianPairs"/> − 1),
        /// ou −1 : hors Voyage, ou pas encore les dernières paires de l'étape. Compté depuis les points
        /// restant à marquer, pour rester juste après une seconde chance.
        /// </summary>
        int GuardianStepOf()
        {
            if (!IsJourney) return -1;
            int unscored = 0;
            for (int i = 0; i < _pipes.Count; i++)
            {
                if (!_pipes[i].Scored) unscored++;
            }
            int point = Score + unscored;
            int first = JourneyGoal - _cfg.GuardianPairs + 1;
            if (point < first || point > JourneyGoal) return -1;
            return point - first;
        }

        /// <summary>Haut de l'ouverture de la paire <paramref name="step"/> du motif du gardien, dans la plage de §7.2.</summary>
        float GuardianTop(int step)
        {
            float center = (_cfg.GapTopMin + _cfg.GapTopMax) * 0.5f;
            float a = _cfg.GuardianStep;
            float top;
            switch (_cfg.GuardianPattern)
            {
                case GuardianPattern.Climb: top = center + a - step * a; break;
                case GuardianPattern.Dive: top = center - a + step * a; break;
                default: top = center + (step % 2 == 0 ? a : -a); break;
            }
            return Math.Max(_cfg.GapTopMin, Math.Min(_cfg.GapTopMax, top));
        }

        /// <summary>
        /// Accélération des courants à l'abscisse <paramref name="x"/> (0 hors courant). <paramref name="scroll"/>
        /// décale les courants vers la gauche (anticipation du pilote automatique).
        /// </summary>
        public static float CurrentAt(float x, StarField currents, float scroll, GameConfig cfg)
        {
            for (int i = 0; i < currents.Capacity; i++)
            {
                ref var c = ref currents[i];
                if (c.Active && Math.Abs(x - (c.X - scroll)) <= cfg.CurrentHalfWidth) return cfg.CurrentAcceleration;
            }
            return 0f;
        }

        void AdvanceFloaters(float dx)
        {
            _stars.Advance(dx, _cfg, _viewMargin);
            _shards.Advance(dx, _cfg, _viewMargin, _cfg.ShardRadius);
            _currents.Advance(dx, _cfg, _viewMargin, _cfg.CurrentHalfWidth);
            _projectiles.Advance(dx * (1f + _cfg.ProjectileSpeedRatio), _cfg, _viewMargin, _cfg.ProjectileRadius);
        }

        /// <summary>
        /// Accélération verticale ajoutée à la gravité pendant la partie : rafales et courants, ou le
        /// courant porteur du vent, qui les remplace tant qu'il mène le phénix vers l'ouverture visée.
        /// </summary>
        float PlayingAcceleration(float gdt)
        {
            if (_guideTime > 0f)
            {
                _guideTime = Math.Max(0f, _guideTime - gdt);
                int index = IndexOfPipe(_guideTarget);
                // Ouverture franchie (ou paire disparue) : le souffle retombe.
                if (index >= 0 && _cfg.BirdCenterX - _cfg.BirdRadius < _pipes[index].X + _cfg.PipeWidth)
                {
                    return ElementPowers.GuideAcceleration(_bird.CenterY(_cfg), _bird.Vy, ElementPowers.OpeningCenter(_pipes[index], _cfg), _cfg);
                }
                _guideTime = 0f;
                _guideTarget = -1;
            }
            return _cfg.GustAt(Time) + CurrentAt(_cfg.BirdCenterX, _currents, 0f, _cfg);
        }

        int IndexOfPipe(int id)
        {
            for (int i = 0; i < _pipes.Count; i++)
            {
                if (_pipes[i].Id == id) return i;
            }
            return -1;
        }

        void AddCharge(int amount)
        {
            if (!PowersActive || ElementCharge >= _cfg.PowerChargeCost) return;
            ElementCharge = Math.Min(_cfg.PowerChargeCost, ElementCharge + amount);
            if (ElementCharge >= _cfg.PowerChargeCost) _events |= GameEvents.PowerReady;
        }

        /// <summary>
        /// Jauge pleine : le pouvoir vise la première paire pas encore franchie (ni déjà traversable) dès
        /// que son bord gauche est à moins de <see cref="GameConfig.PowerTriggerDistance"/> du phénix.
        /// </summary>
        void TriggerPower(float cx)
        {
            if (!PowerReady) return;
            for (int i = 0; i < _pipes.Count; i++)
            {
                ref var p = ref _pipes[i];
                if (p.Scored || p.Pierced || p.X + _cfg.PipeWidth < cx - _cfg.BirdRadius) continue;
                if (p.X - cx > _cfg.PowerTriggerDistance) return;
                ElementCharge = 0;
                PowerPipeId = p.Id;
                _events |= GameEvents.ElementPower;
                switch (Element)
                {
                    case PhoenixElement.Fire:
                        p.Burned = true;
                        p.Pierced = true;
                        break;
                    case PhoenixElement.Water:
                        _slowTime = _cfg.WaterSlowDuration;
                        break;
                    case PhoenixElement.Wind:
                        _guideTime = _cfg.WindGuideMaxTime;
                        _guideTarget = p.Id;
                        break;
                    case PhoenixElement.Light:
                        int left = _cfg.LightPairs;
                        for (int k = i; k < _pipes.Count && left > 0; k++, left--) _pipes[k].WidenTarget = _cfg.LightWiden;
                        _lightPending = left;
                        break;
                    case PhoenixElement.Shadow:
                        p.ShadowGuard = true;
                        break;
                }
                return;
            }
        }

        /// <summary>Les ouvertures touchées par la lumière s'écartent en douceur jusqu'à leur cible.</summary>
        void UpdateWiden(float gdt)
        {
            for (int i = 0; i < _pipes.Count; i++)
            {
                ref var p = ref _pipes[i];
                if (p.Widen < p.WidenTarget) p.Widen = Math.Min(p.WidenTarget, p.Widen + _cfg.LightWidenRate * gdt);
            }
        }

        /// <summary>Les braises s'accumulent tant qu'il manque une flamme ; la jauge pleine en rallume une.</summary>
        void AddEmbers(int amount)
        {
            if (Flames >= _cfg.MaxFlames) return;
            Embers += amount;
            if (Embers < _cfg.FlameEmberCost) return;
            Embers = 0;
            Flames++;
            _events |= GameEvents.FlameGained;
        }

        /// <summary>
        /// Un choc : déjà intouchable, il ne coûte rien ; sinon il éteint une flamme s'il en reste plus
        /// d'une, et le phénix devient intouchable. Faux : c'était la dernière, la partie se termine.
        /// </summary>
        bool AbsorbHit()
        {
            if (_graceTime > 0f) return true;
            if (Flames <= 1) return false;
            Flames--;
            ShieldPipeId = -1;
            _graceTime = _cfg.FlameGraceTime;
            _events |= GameEvents.FlameLost;
            return true;
        }

        /// <summary>
        /// Un pas de l'accélération : le minuteur décroît, le multiplicateur rejoint sa cible en
        /// <see cref="GameConfig.StarBoostRamp"/> secondes. Fonction pure, rejouée par le pilote automatique.
        /// </summary>
        public static void StepBoost(ref float boostTime, ref float speedFactor, float dt, GameConfig cfg)
        {
            if (boostTime > 0f) boostTime = Math.Max(0f, boostTime - dt);
            // Le retour à la vitesse normale commence avant la fin : 5 s après la prise, c'est fini.
            float target = boostTime > cfg.StarBoostRamp ? cfg.StarBoostFactor : 1f;
            float rate = (cfg.StarBoostFactor - 1f) / cfg.StarBoostRamp * dt;
            speedFactor = speedFactor < target ? Math.Min(target, speedFactor + rate) : Math.Max(target, speedFactor - rate);
        }

        /// <summary>
        /// Vol de fin d'étape : l'oiseau rejoint en douceur sa hauteur de départ, nez à l'horizontale,
        /// sans gravité ni collision.
        /// </summary>
        void Glide(float dt)
        {
            float target = _cfg.BirdStartY - _bird.Y;
            _bird.Vy = target * _cfg.JourneyGlideReturn;
            _bird.Y += _bird.Vy * dt;
            _bird.Rot += (0f - _bird.Rot) * Math.Min(1f, dt * 4f);
        }

        void Flap()
        {
            _bird.Flap(_cfg);
            _events |= GameEvents.Flap;
        }

        void Die(bool onGround)
        {
            StopPowers();
            if (State == GameState.Playing)
            {
                _events |= GameEvents.Hit;
                Flash = _cfg.FlashTime;
                DiedOnGround = onGround;
                // Le Voyage change la physique : ses scores ne comptent pas pour le record.
                if (!IsJourney && Score > Best)
                {
                    Best = Score;
                    NewBest = true;
                    // Valeur existante illisible : on ne l'écrase jamais (§17).
                    if (_bestReadable) _storage.WriteBest(Best);
                }
                if (!onGround)
                {
                    _dieSoundTimer = _cfg.DieSoundDelay;
                    SetState(GameState.Dying);
                    if (_bird.Vy < 0f) _bird.Vy = 0f;
                    return;
                }
            }
            if (onGround)
            {
                SetState(GameState.Over);
                _events |= GameEvents.Swoosh;
            }
        }

        void BeginTransition()
        {
            _fadeToTitle = false;
            _events |= GameEvents.Swoosh;
            _fadeOut = _cfg.FadeTime;
            _fadeIn = 0f;
        }

        void UpdateTransition(float dt)
        {
            if (_fadeOut > 0f)
            {
                _fadeOut -= dt;
                if (_fadeOut <= 0f)
                {
                    _fadeOut = 0f;
                    ResetRun();
                    if (_fadeToTitle) SetState(GameState.Title);
                    _fadeToTitle = false;
                    _fadeIn = _cfg.FadeTime;
                }
            }
            else if (_fadeIn > 0f)
            {
                _fadeIn = Math.Max(0f, _fadeIn - dt);
            }
        }

        void UpdateDieSound(float dt)
        {
            if (_dieSoundTimer <= 0f) return;
            _dieSoundTimer -= dt;
            if (_dieSoundTimer <= 0f)
            {
                _dieSoundTimer = 0f;
                _events |= GameEvents.Die;
            }
        }

        void SetState(GameState state)
        {
            State = state;
            StateTime = 0f;
            _events |= GameEvents.StateChanged;
        }

        // Accès réservés aux tests.
        internal void ForcePlaying()
        {
            SetState(GameState.Playing);
        }

        internal void ForceScore(int score)
        {
            Score = score;
        }

        internal void ForceBoost(float seconds)
        {
            _boostTime = seconds;
        }

        internal void ForceEmbers(int embers)
        {
            Embers = embers;
        }

        internal void ForceFlames(int flames)
        {
            Flames = flames;
        }

        internal void ForceCharge(int charge)
        {
            ElementCharge = charge;
        }
    }
}
