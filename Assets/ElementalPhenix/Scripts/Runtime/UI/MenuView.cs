using System;
using System.Collections.Generic;
using ElementalPhenix.Core;
using ElementalPhenix.Rendering;
using UnityEngine;

namespace ElementalPhenix.UI
{
    using Element = UiLayer.Element;

    /// <summary>Menu ouvert par-dessus l'écran titre, ou par-dessus la partie (paramètres).</summary>
    public enum MenuScreen
    {
        None,
        Settings,
        Skins,
        Consent,
        /// <summary>Carte du Voyage des éléments.</summary>
        Journey,
        /// <summary>Sillages débloqués avec les éclats (depuis le menu des phénix).</summary>
        Wakes,
    }

    /// <summary>
    /// Boutons de l'écran titre (paramètres, oiseaux, classement), bouton des paramètres pendant
    /// la partie, boutons de l'écran de fin (partage, classement) et panneau des paramètres.
    /// Chaque ligne du panneau est un bouton dont le libellé change selon l'état
    /// (« SONS : OUI » / « SONS : NON »...) ; tous les libellés sont construits au chargement.
    /// Ouvert pendant la partie, le panneau propose aussi ACCUEIL (abandon de la partie).
    /// </summary>
    public sealed class MenuView
    {
        const float IconButtonSize = 26f;
        const float RowWidth = 200f;
        const float RowHeight = 24f;
        const float RowGap = 6f;
        const float PanelTopDefault = 112f;
        const float DailyButtonY = 284f;
        const float ModeButtonWidth = 124f;
        const float DailyBestY = 306f;
        const float DailyTagY = 140f;
        const float DailyOverBestY = 158f;
        const float PanelWidth = 240f;
        const float OverNewSkinY = 304f;
        const float OverContinueY = 330f;
        const float OverButtonsY = 366f;
        const float ContinueButtonWidth = 190f;
        const float OverButtonWidth = 124f;
        const float SkinsButtonWidth = 100f;
        const float OverButtonHeight = 26f;

        sealed class Row
        {
            public UiAction Action;
            public UiLayer.Button Button;
            public Element[] Labels;
            public Func<int> Variant;
            public Func<bool> Visible;
        }

        readonly UiLayer _ui;
        readonly GameConfig _cfg;
        readonly List<Row> _rows = new List<Row>();
        readonly Element _panelBorder;
        readonly Element _panel;
        readonly Element _panelInner;
        readonly Element _settingsTitle;
        readonly UiLayer.Button _gearButton;
        readonly UiLayer.Button _backButton;
        readonly UiLayer.Button _homeButton;
        readonly UiLayer.Button _trophyButton;
        readonly UiLayer.Button _overRankingButton;
        readonly UiLayer.Button _overShareButton;
        readonly UiLayer.Button _skinsButton;
        readonly UiLayer.Button _continueButton;
        readonly UiLayer.Button _dailyButton;
        readonly UiLayer.Button _journeyButton;
        readonly Element[] _journeyStageTexts;
        readonly Element _dailyTag;
        readonly Element _freeModeLocked;
        Element _dailyBest;
        int _dailyBestShown = -1;
        float _safeTop;
        readonly Element _newSkin;
        SkinsView _skins;
        readonly UiLayer.Button _wakesButton;
        Element _titleShardsText;
        int _titleShardsShown = -1;
        MenuScreen _returnTo;
        bool _inGame;

        public MenuView(UiLayer ui)
        {
            _ui = ui;
            _cfg = ui.Space.Config;
            _panelBorder = ui.Solid(Palette.Outline);
            _panel = ui.Solid(Palette.PanelEdge);
            _panelInner = ui.Solid(Palette.Panel);
            _settingsTitle = ui.Text(Lang.T("PARAMÈTRES", "SETTINGS", "AJUSTES", "EINSTELLUNGEN", "CONFIGURAÇÕES"), TextAlign.Center, Palette.PanelLabel, Palette.Panel);
            _gearButton = ui.CreateButton(VoxelFont.SettingsIcon, Palette.GameOver, Color.white);
            _backButton = ui.CreateButton(Lang.T("RETOUR", "BACK", "VOLVER", "ZURÜCK", "VOLTAR"), Palette.GetReady, Color.white);
            _homeButton = ui.CreateButton(Lang.T("ACCUEIL", "HOME", "INICIO", "MENÜ", "INÍCIO"), Palette.GameOver, Color.white);
            _trophyButton = ui.CreateButton(VoxelFont.TrophyIcon, Palette.GetReady, Color.white);
            _overRankingButton = ui.CreateButton(VoxelFont.TrophyIcon + Lang.T(" CLASSEMENT", " RANKING", " RANKING", " RANGLISTE", " RANKING"), Palette.GetReady, Color.white);
            _overShareButton = ui.CreateButton(VoxelFont.ShareIcon + Lang.T(" PARTAGER", " SHARE", " COMPARTIR", " TEILEN", " COMPARTILHAR"), Palette.Hex("#4EA6D8"), Color.white);
            _skinsButton = ui.CreateButton(Lang.T("PHÉNIX", "PHOENIXES", "FÉNIX", "PHÖNIXE", "FÊNIX"), Palette.GameOver, Color.white);
            _continueButton = ui.CreateButton(VoxelFont.PlayIcon + Lang.T(" RENAÎTRE (PUB)", " REVIVE (AD)", " RENACER (ANUNCIO)", " WIEDERBELEBEN (WERBUNG)", " RENASCER (ANÚNCIO)"), Palette.GetReady, Color.white);
            _dailyButton = ui.CreateButton(VoxelFont.PlayIcon + Lang.T(" DÉFI DU JOUR", " DAILY CHALLENGE", " RETO DEL DÍA", " TAGESAUFGABE", " DESAFIO DO DIA"), Palette.Hex("#E8892B"), Color.white);
            _journeyButton = ui.CreateButton(VoxelFont.PlayIcon + Lang.T(" VOYAGE", " JOURNEY", " VIAJE", " REISE", " JORNADA"), Palette.Hex("#C0392B"), Color.white);
            int stages = _cfg.Journey.Length;
            _journeyStageTexts = new Element[stages];
            for (int i = 0; i < stages; i++)
            {
                int n = i + 1;
                _journeyStageTexts[i] = ui.Text(Lang.T($"ÉTAPE {n} / {stages}", $"STAGE {n} / {stages}", $"ETAPA {n} / {stages}", $"ETAPPE {n} / {stages}", $"ETAPA {n} / {stages}"), TextAlign.Center, Palette.GetReady, Palette.Outline);
            }
            int unlock = _cfg.FreeModeUnlockStage;
            _freeModeLocked = ui.Text(Lang.T($"APRÈS {unlock} MONDES", $"AFTER {unlock} WORLDS", $"TRAS {unlock} MUNDOS", $"NACH {unlock} WELTEN", $"APÓS {unlock} MUNDOS"), TextAlign.Center, Palette.GetReady, Palette.Outline);
            _dailyTag = ui.Text(Lang.T("DÉFI DU JOUR", "DAILY CHALLENGE", "RETO DEL DÍA", "TAGESAUFGABE", "DESAFIO DO DIA"), TextAlign.Center, Palette.GetReady, Palette.Outline);
            _wakesButton = ui.CreateButton(Lang.T("SILLAGES", "TRAILS", "ESTELAS", "SPUREN", "RASTROS"), Palette.Hex("#4EA6D8"), Color.white);
            _newSkin = ui.Text(Lang.T("NOUVEAU PHÉNIX DÉBLOQUÉ !", "NEW PHOENIX UNLOCKED!", "¡NUEVO FÉNIX DESBLOQUEADO!", "NEUER PHÖNIX FREIGESCHALTET!", "NOVA FÊNIX DESBLOQUEADA!"), TextAlign.Center, Palette.GetReady, Palette.Outline);
        }

        /// <summary>Menu des oiseaux (bouton OISEAUX de l'écran titre) ; null = pas de bouton.</summary>
        public SkinsView Skins
        {
            get => _skins;
            set => _skins = value;
        }

        /// <summary>Carte du Voyage (bouton VOYAGE).</summary>
        public JourneyMapView JourneyMap { get; set; }

        /// <summary>Menu des sillages (bouton SILLAGES du menu des phénix).</summary>
        public WakesView Wakes { get; set; }

        /// <summary>Étapes du Voyage réussies d'affilée (carte).</summary>
        public Func<int> JourneyCleared { get; set; }
        /// <summary>Mode libre et défi du jour débloqués (assez d'étapes du Voyage réussies).</summary>
        public Func<bool> FreeModeUnlocked { get; set; }
        bool Unlocked => FreeModeUnlocked == null || FreeModeUnlocked();

        /// <summary>Éclats en réserve, affichés sur l'écran titre.</summary>
        public Func<int> ShardCount { get; set; }

        /// <summary>Écran de consentement aux pubs personnalisées ; null = pas de pub, pas d'écran.</summary>
        public ConsentView Consent { get; set; }

        /// <summary>Choix de consentement à afficher (true, false ou null).</summary>
        public Func<bool?> ConsentChoice { get; set; }

        /// <summary>La partie qui vient de finir a débloqué un oiseau : annonce sur l'écran de fin.</summary>
        public bool NewSkinUnlocked { get; set; }

        /// <summary>Seconde chance proposée sur l'écran de fin (partie pas encore relancée, vidéo prête).</summary>
        public Func<bool> ContinueAvailable { get; set; }

        /// <summary>Meilleur score d'aujourd'hui au défi du jour (0 : pas encore joué).</summary>
        public Func<int> DailyBestScore { get; set; }

        /// <summary>Étape du Voyage proposée par le bouton VOYAGE (0 à 8).</summary>
        public Func<int> JourneyStage { get; set; }

        /// <summary>Cache les boutons et bandeaux de l'écran de fin le temps d'une capture d'écran à partager.</summary>
        public bool HideOverlay { get; set; }

        /// <summary>Un classement en ligne existe sur cette plateforme : boutons trophée affichés.</summary>
        public bool LeaderboardAvailable { get; set; }

        public MenuScreen Screen { get; private set; }

        public bool IsOpen => Screen != MenuScreen.None;

        public void Open(MenuScreen screen)
        {
            if (screen == MenuScreen.Skins && _skins == null) return;
            if (screen == MenuScreen.Consent && Consent == null) return;
            if (screen == MenuScreen.Journey && JourneyMap == null) return;
            if (screen == MenuScreen.Wakes && Wakes == null) return;
            _returnTo = screen == MenuScreen.Consent ? Screen : MenuScreen.None;
            // Retour des sillages vers les phénix : le phénix parcouru reste celui affiché.
            bool fromWakes = Screen == MenuScreen.Wakes && screen == MenuScreen.Skins;
            Screen = screen;
            if (screen == MenuScreen.Skins && !fromWakes) _skins.Reset();
            if (screen == MenuScreen.Journey) JourneyMap.Reset(JourneyStage != null ? JourneyStage() : 0);
            if (screen == MenuScreen.Wakes) Wakes.Reset();
        }

        public void Close() => Screen = MenuScreen.None;

        /// <summary>Revient à l'écran d'où le consentement a été ouvert (paramètres), ou ferme le menu.</summary>
        public void Back() => Screen = _returnTo;

        /// <summary>
        /// Ajoute une ligne aux paramètres : un bouton qui déclenche <paramref name="action"/> et
        /// affiche <c>labels[variant()]</c>. À appeler au chargement.
        /// </summary>
        public void AddSettingsRow(UiAction action, Func<int> variant, Func<bool> visible, params string[] labels)
        {
            var row = new Row
            {
                Action = action,
                Button = _ui.CreateButton(null, Palette.Hex("#4EA6D8"), Color.white),
                Labels = new Element[labels.Length],
                Variant = variant,
                Visible = visible,
            };
            for (int i = 0; i < labels.Length; i++) row.Labels[i] = _ui.Text(labels[i], TextAlign.Center, Color.white, Palette.Outline);
            _rows.Add(row);
        }

        public void Update(GameSimulation sim, float safeTopPx)
        {
            var state = sim.State;
            _safeTop = safeTopPx;
            bool fading = sim.IsFadingOut;
            bool title = state == GameState.Title && !fading;
            // Pendant la partie, les paramètres restent accessibles (la partie est mise en pause).
            bool inGame = !fading && (state == GameState.Ready || state == GameState.Playing || state == GameState.Paused);
            _inGame = inGame;
            if (!title && !inGame) Close();
            // Les menus des oiseaux, des sillages et la carte ne s'ouvrent que depuis l'écran titre.
            if (!title && (Screen == MenuScreen.Skins || Screen == MenuScreen.Wakes || Screen == MenuScreen.Journey)) Close();

            float iconY = safeTopPx + _cfg.ScoreTopMargin + IconButtonSize * 0.5f;
            if ((title || inGame) && !IsOpen) _ui.PlaceButton(_gearButton, UiAction.OpenSettings, _cfg.Width - 22f, iconY, IconButtonSize, IconButtonSize, 2f, hitMargin: 9f);
            else UiLayer.Hide(_gearButton);
            if (title && !IsOpen)
            {
                if (LeaderboardAvailable) _ui.PlaceButton(_trophyButton, UiAction.OpenLeaderboard, 22f, iconY, IconButtonSize, IconButtonSize, 2f, hitMargin: 9f);
                else UiLayer.Hide(_trophyButton);
                if (_skins != null) _ui.PlaceButton(_skinsButton, UiAction.OpenSkins, _cfg.Width * 0.5f, iconY, SkinsButtonWidth, IconButtonSize, 2f, hitMargin: 6f);
                else UiLayer.Hide(_skinsButton);
                // VOYAGE à gauche, DÉFI DU JOUR à droite, chacun avec sa ligne d'information dessous.
                _ui.PlaceButton(_journeyButton, UiAction.PlayJourney, JourneyX, DailyButtonY, ModeButtonWidth, IconButtonSize, 1.6f, hitMargin: 4f);
                _ui.PlaceButton(_dailyButton, UiAction.PlayDaily, DailyX, DailyButtonY, ModeButtonWidth, IconButtonSize, 1.6f, hitMargin: 4f);
                ShowJourneyStage(JourneyStage != null ? JourneyStage() : 0);
                int shards = ShardCount != null ? ShardCount() : 0;
                if (shards > 0) _ui.Place(TitleShardsText(shards), _cfg.Width * 0.5f, iconY + IconButtonSize * 0.5f + 8f, 1.3f);
                else UiLayer.Hide(_titleShardsText);
            }
            else
            {
                UiLayer.Hide(_trophyButton);
                UiLayer.Hide(_skinsButton);
                UiLayer.Hide(_dailyButton);
                UiLayer.Hide(_journeyButton);
                ShowJourneyStage(-1);
                UiLayer.Hide(_titleShardsText);
            }

            // Défi du jour : meilleur score du jour sous le bouton (titre), bandeau en attente de partie et à l'écran de fin.
            int dailyBest = DailyBestScore != null ? DailyBestScore() : 0;
            bool dailyReady = sim.IsDaily && state == GameState.Ready && !IsOpen && !fading;
            bool dailyOver = sim.IsDaily && state == GameState.Over && !fading && OverScreenTimeline.PanelVisible(sim.StateTime);
            if (dailyReady || dailyOver)
            {
                float tagY = dailyOver ? DailyTagY : 128f;
                _ui.Place(_dailyTag, _cfg.Width * 0.5f, tagY, 1.6f);
                UiLayer.Hide(_freeModeLocked);
                if (dailyBest > 0) _ui.Place(DailyBestText(dailyBest), _cfg.Width * 0.5f, tagY + 18f, 1.4f);
                else UiLayer.Hide(_dailyBest);
            }
            else
            {
                UiLayer.Hide(_dailyTag);
                // Défi verrouillé tant que le Voyage n'a pas assez avancé : la condition remplace le meilleur score.
                bool locked = !Unlocked;
                if (title && !IsOpen && locked) _ui.Place(_freeModeLocked, DailyX, DailyBestY, 1.2f, maxWidth: ModeButtonWidth + 8f);
                else UiLayer.Hide(_freeModeLocked);
                if (title && !IsOpen && !locked && dailyBest > 0) _ui.Place(DailyBestText(dailyBest), DailyX, DailyBestY, 1.2f, maxWidth: ModeButtonWidth + 8f);
                else UiLayer.Hide(_dailyBest);
            }

            // Fin de partie : seconde chance, partage et classement entre le panneau et « TOUCHE POUR REJOUER ».
            bool overButtons = !HideOverlay && sim.State == GameState.Over && !sim.IsFadingOut && OverScreenTimeline.ButtonsVisible(sim.StateTime, _cfg);
            if (overButtons)
            {
                float cx = _cfg.Width * 0.5f;
                if (LeaderboardAvailable)
                {
                    float offset = OverButtonWidth * 0.5f + 6f;
                    _ui.PlaceButton(_overShareButton, UiAction.Share, cx - offset, OverButtonsY, OverButtonWidth, OverButtonHeight, 1.6f);
                    _ui.PlaceButton(_overRankingButton, UiAction.OpenLeaderboard, cx + offset, OverButtonsY, OverButtonWidth, OverButtonHeight, 1.6f);
                }
                else
                {
                    _ui.PlaceButton(_overShareButton, UiAction.Share, cx, OverButtonsY, OverButtonWidth, OverButtonHeight, 1.6f);
                    UiLayer.Hide(_overRankingButton);
                }
            }
            else
            {
                UiLayer.Hide(_overShareButton);
                UiLayer.Hide(_overRankingButton);
            }
            if (overButtons && ContinueAvailable != null && ContinueAvailable())
                _ui.PlaceButton(_continueButton, UiAction.Continue, _cfg.Width * 0.5f, OverContinueY, ContinueButtonWidth, OverButtonHeight, 1.6f);
            else UiLayer.Hide(_continueButton);
            if (overButtons && NewSkinUnlocked) _ui.Place(_newSkin, _cfg.Width * 0.5f, OverNewSkinY, 1.4f);
            else UiLayer.Hide(_newSkin);

            if (Screen == MenuScreen.Settings) DrawSettings();
            else HideSettings();
            if (Screen == MenuScreen.Skins)
            {
                _skins.Draw();
                if (Wakes != null) _ui.PlaceButton(_wakesButton, UiAction.OpenWakes, _cfg.Width * 0.5f, 410f, 120f, 22f, 1.6f);
            }
            else
            {
                _skins?.Hide();
                UiLayer.Hide(_wakesButton);
            }
            if (Screen == MenuScreen.Wakes) Wakes.Draw();
            else Wakes?.Hide();
            if (Screen == MenuScreen.Journey) JourneyMap.Draw(JourneyCleared != null ? JourneyCleared() : 0, Time.unscaledTime);
            else JourneyMap?.Hide();
            if (Screen == MenuScreen.Consent) Consent.Draw(ConsentChoice?.Invoke());
            else Consent?.Hide();
        }

        float JourneyX => _cfg.Width * 0.5f - ModeButtonWidth * 0.5f - 5f;
        float DailyX => _cfg.Width * 0.5f + ModeButtonWidth * 0.5f + 5f;

        /// <summary>« ÉTAPE n / 9 » sous le bouton VOYAGE ; <paramref name="stage"/> négatif : rien.</summary>
        void ShowJourneyStage(int stage)
        {
            for (int i = 0; i < _journeyStageTexts.Length; i++)
            {
                if (i == stage) _ui.Place(_journeyStageTexts[i], JourneyX, DailyBestY, 1.2f, maxWidth: ModeButtonWidth + 8f);
                else UiLayer.Hide(_journeyStageTexts[i]);
            }
        }

        /// <summary>« ÉCLATS : n » sur l'écran titre, reconstruit seulement quand n change (hors partie).</summary>
        Element TitleShardsText(int shards)
        {
            if (_titleShardsText != null && shards == _titleShardsShown) return _titleShardsText;
            _titleShardsShown = shards;
            var mesh = VoxelFont.Build(WakesView.ShardsLabel(shards), TextAlign.Center, Palette.Hex("#8FE6FF"), Palette.Outline);
            if (_titleShardsText == null)
            {
                _titleShardsText = _ui.Create("Éclats", mesh, _ui.TextMaterial);
            }
            else
            {
                UnityEngine.Object.Destroy(_titleShardsText.Filter.sharedMesh);
                _titleShardsText.Filter.sharedMesh = mesh;
            }
            return _titleShardsText;
        }

        /// <summary>« MEILLEUR AUJOURD'HUI : n », reconstruit seulement quand n change (à la mort, hors partie).</summary>
        Element DailyBestText(int best)
        {
            if (_dailyBest != null && best == _dailyBestShown) return _dailyBest;
            _dailyBestShown = best;
            string text = Lang.T($"MEILLEUR AUJOURD'HUI : {best}", $"TODAY'S BEST: {best}", $"MEJOR DE HOY: {best}", $"HEUTE BESTE: {best}", $"MELHOR DE HOJE: {best}");
            var mesh = VoxelFont.Build(text, TextAlign.Center, Palette.GetReady, Palette.Outline);
            if (_dailyBest == null)
            {
                _dailyBest = _ui.Create("Meilleur du jour", mesh, _ui.TextMaterial);
            }
            else
            {
                UnityEngine.Object.Destroy(_dailyBest.Filter.sharedMesh);
                _dailyBest.Filter.sharedMesh = mesh;
            }
            return _dailyBest;
        }

        void DrawSettings()
        {
            int visible = 0;
            foreach (var row in _rows)
            {
                if (row.Visible == null || row.Visible()) visible++;
            }
            int buttons = visible + (_inGame ? 2 : 1);
            float contentHeight = 34f + buttons * (RowHeight + RowGap) + 6f;
            float left = (_cfg.Width - PanelWidth) * 0.5f;
            // Le panneau se centre dans la hauteur quand il y a beaucoup de lignes, sans passer sous l'encoche.
            float panelTop = Mathf.Clamp((_cfg.Height - contentHeight) * 0.5f - 6f, _safeTop + 8f, PanelTopDefault);
            _ui.PlaceBox(_panelBorder, left - 2f, panelTop - 2f, PanelWidth + 4f, contentHeight + 4f, UiLayer.PanelZ + 0.03f);
            _ui.PlaceBox(_panel, left, panelTop, PanelWidth, contentHeight, UiLayer.PanelZ + 0.02f);
            _ui.PlaceBox(_panelInner, left + 6f, panelTop + 6f, PanelWidth - 12f, contentHeight - 12f, UiLayer.PanelZ);
            _ui.Place(_settingsTitle, _cfg.Width * 0.5f, panelTop + 14f, 2f);

            float y = panelTop + 34f + RowHeight * 0.5f + 4f;
            float cx = _cfg.Width * 0.5f;
            foreach (var row in _rows)
            {
                if (row.Visible != null && !row.Visible())
                {
                    HideRow(row);
                    continue;
                }
                int variant = row.Variant == null ? 0 : Mathf.Clamp(row.Variant(), 0, row.Labels.Length - 1);
                for (int i = 0; i < row.Labels.Length; i++)
                {
                    if (i != variant) UiLayer.Hide(row.Labels[i]);
                }
                _ui.PlaceButton(row.Button, row.Action, cx, y, RowWidth, RowHeight, 1.6f, row.Labels[variant], hitMargin: RowGap * 0.5f);
                y += RowHeight + RowGap;
            }
            if (_inGame)
            {
                _ui.PlaceButton(_homeButton, UiAction.GoHome, cx, y, RowWidth * 0.6f, RowHeight, 1.6f, hitMargin: RowGap * 0.5f);
                y += RowHeight + RowGap;
            }
            else
            {
                UiLayer.Hide(_homeButton);
            }
            _ui.PlaceButton(_backButton, UiAction.CloseMenu, cx, y, RowWidth * 0.6f, RowHeight, 1.6f, hitMargin: RowGap * 0.5f);
        }

        void HideSettings()
        {
            UiLayer.Hide(_panelBorder);
            UiLayer.Hide(_panel);
            UiLayer.Hide(_panelInner);
            UiLayer.Hide(_settingsTitle);
            UiLayer.Hide(_backButton);
            UiLayer.Hide(_homeButton);
            foreach (var row in _rows) HideRow(row);
        }

        static void HideRow(Row row)
        {
            UiLayer.Hide(row.Button);
            foreach (var label in row.Labels) UiLayer.Hide(label);
        }
    }
}
