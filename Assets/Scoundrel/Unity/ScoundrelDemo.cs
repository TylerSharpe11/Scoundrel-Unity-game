using System;
using System.Collections.Generic;
using Scoundrel.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;


namespace Scoundrel.Unity
{
    /// <summary>
    /// Drop this on an empty GameObject and press Play.
    /// It builds a basic UI at runtime and drives the Core GameEngine.
    /// </summary>
    public sealed class ScoundrelDemo : MonoBehaviour
    {
        private GameEngine _engine;

        // UI references
        private Text _statsText;
        private Text _logText;

        private Button[] _cardButtons;
        private Text[] _cardTexts;
        private Image[] _cardImages;

        private Button _runButton;
        private Button _restartButton;

        private GameObject _monsterChoicePanel;
        private Button _barehandsButton;
        private Button _weaponButton;
        private Text _choiceText;

        private GameObject _gameOverPanel;
        private Text _gameOverText;
        private Text _gameOverSubText;
        private Button _gameOverRestartButton;

        private Sprite _monsterSprite;
        private Sprite _potionSprite;
        private Sprite _weaponSprite;
        private Sprite _emptySprite;

        private int _pendingMonsterIndex = -1;

        private readonly Queue<string> _logLines = new Queue<string>();

        private void Awake()
        {
            BuildUI();
            StartNewRun();
            Render();
        }

        private void StartNewRun(int? seedOverride = null)
        {
            int seed = seedOverride ?? Environment.TickCount;
            _engine = GameEngine.CreateNew(seed);

            PushLog($"New run. Seed: {seed}");
            PushLog("Click a card to resolve it. Run is only allowed at the start of a fresh 4-card room.");

            HideGameOver();
            HideMonsterChoice();
        }

        private void Render()
        {
            var s = _engine.State;
            bool isGameOver = s.Hp <= 0;

            if (_gameOverPanel != null)
            {
                _gameOverPanel.SetActive(isGameOver);
            }

            string weapon = s.EquippedWeapon != null
                ? $"{s.EquippedWeapon.Value.ToShortString()} (last kill: {(s.WeaponLastDefeatedValue?.ToString() ?? "none")})"
                : "None";

            _statsText.text =
                $"HP: {s.Hp}/{RunState.MaxHealth}\n" +
                $"Weapon: {weapon}\n" +
                $"Deck: {s.Deck.Count}   Room: {s.Room.Count}\n" +
                $"Actions left this turn: {s.ActionsRemaining}\n" +
                $"Potion used this turn: {s.PotionUsedThisTurn}\n" +
                $"Can Run: {_engine.CanRunNow()}";

            for (int i = 0; i < _cardButtons.Length; i++)
            {
                if (i < s.Room.Count)
                {
                    var c = s.Room[i];
                    _cardImages[i].sprite = GetSpriteForCard(c);
                    _cardImages[i].color = Color.white;
                    _cardButtons[i].interactable = !isGameOver && s.ActionsRemaining > 0;
                    _cardTexts[i].text = $"{c.ToShortString()}  ({c.Kind}, v={c.Value})";
                }
                else
                {
                    _cardImages[i].sprite = _emptySprite;
                    _cardImages[i].color = Color.white;
                    _cardButtons[i].interactable = false;
                    _cardTexts[i].text = "---";
                }
            }

            _runButton.interactable = !isGameOver && _engine.CanRunNow();
        }

        private void OnRunClicked()
        {
            var result = _engine.Apply(Move.RunRoom());
            HandleResult(result);
        }

        private void OnRestartClicked()
        {
            StartNewRun();
            Render();
        }

        private void OnCardClicked(int index)
        {
            var s = _engine.State;
            if (index < 0 || index >= s.Room.Count) return;
            if (s.ActionsRemaining <= 0) return;

            var c = s.Room[index];
            if (c.Kind == CardKind.Monster && _engine.HasWeapon)
            {
                // Show choice panel: barehands or weapon
                _pendingMonsterIndex = index;

                bool breaks = _engine.WouldWeaponBreakOn(c);
                _choiceText.text = breaks
                    ? $"Fight {c.ToShortString()} with weapon? (WARNING: will break)"
                    : $"Fight {c.ToShortString()} with weapon?";

                _weaponButton.GetComponentInChildren<Text>().text = breaks ? "Use Weapon (Breaks)" : "Use Weapon";
                ShowMonsterChoice();
                return;
            }

            // Non-monster (or no weapon): single action
            var result = _engine.Apply(Move.PlayCard(index, null));
            HandleResult(result);
        }

        private void OnBarehandsChoice()
        {
            if (_pendingMonsterIndex < 0) return;

            var result = _engine.Apply(Move.PlayCard(_pendingMonsterIndex, CombatMode.BareHands));
            _pendingMonsterIndex = -1;
            HideMonsterChoice();
            HandleResult(result);
        }

        private void OnWeaponChoice()
        {
            if (_pendingMonsterIndex < 0) return;

            var result = _engine.Apply(Move.PlayCard(_pendingMonsterIndex, CombatMode.UseWeapon));
            _pendingMonsterIndex = -1;
            HideMonsterChoice();
            HandleResult(result);
        }

        private void HandleResult(ApplyResult result)
        {
            foreach (var line in result.Log)
                PushLog(line);

            Render();

            if (result.RunEnded)
            {
                PushLog(result.PlayerWon ? "=== WIN ===" : "=== LOSS ===");
                if (!result.PlayerWon)
                {
                    ShowGameOver();
                }
                Render();
            }
        }

        // ---------------- UI creation ----------------

        private void BuildUI()
        {
            EnsureCardSprites();

            // Canvas
            var canvasGO = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1000, 700);

            // EventSystem (needed for buttons)
            if (FindObjectOfType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            }



            // Layout root
            var root = CreatePanel(canvasGO.transform, "Root", new Vector2(0, 0), new Vector2(1, 1));
            var rootLayout = root.AddComponent<HorizontalLayoutGroup>();
            rootLayout.spacing = 12;
            rootLayout.padding = new RectOffset(12, 12, 12, 12);
            rootLayout.childControlHeight = true;
            rootLayout.childControlWidth = true;
            rootLayout.childForceExpandHeight = true;
            rootLayout.childForceExpandWidth = true;

            // Left column: cards + actions
            var left = CreatePanel(root.transform, "Left", Vector2.zero, Vector2.one);
            var leftLayout = left.AddComponent<VerticalLayoutGroup>();
            leftLayout.spacing = 10;
            leftLayout.childControlWidth = true;
            leftLayout.childControlHeight = true;
            leftLayout.childForceExpandWidth = true;
            leftLayout.childForceExpandHeight = false;

            // Right column: stats + log
            var right = CreatePanel(root.transform, "Right", Vector2.zero, Vector2.one);
            var rightLayout = right.AddComponent<VerticalLayoutGroup>();
            rightLayout.spacing = 10;
            rightLayout.childControlWidth = true;
            rightLayout.childControlHeight = true;
            rightLayout.childForceExpandWidth = true;
            rightLayout.childForceExpandHeight = true;

            // Stats
            _statsText = CreateText(right.transform, "StatsText", "Stats...");
            _statsText.alignment = TextAnchor.UpperLeft;

            // Log
            _logText = CreateText(right.transform, "LogText", "");
            _logText.alignment = TextAnchor.LowerLeft;

            // Card buttons (4)
            _cardButtons = new Button[4];
            _cardTexts = new Text[4];
            _cardImages = new Image[4];

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var btn = CreateButton(left.transform, $"Card{i}", "---", () => OnCardClicked(idx), out var label);
                _cardButtons[i] = btn;
                _cardTexts[i] = label;
                _cardImages[i] = btn.GetComponent<Image>();
                _cardImages[i].sprite = _emptySprite;
                _cardImages[i].preserveAspect = true;
                _cardImages[i].color = Color.white;
                _cardTexts[i].color = Color.white;
            }

            // Run + Restart
            _runButton = CreateButton(left.transform, "RunButton", "Run (Skip Room)", OnRunClicked, out _);
            _restartButton = CreateButton(left.transform, "RestartButton", "Restart", OnRestartClicked, out _);

            // Monster choice panel
            _monsterChoicePanel = CreatePanel(canvasGO.transform, "MonsterChoicePanel",
                new Vector2(0.25f, 0.35f), new Vector2(0.75f, 0.65f));
            var choiceLayout = _monsterChoicePanel.AddComponent<VerticalLayoutGroup>();
            choiceLayout.spacing = 10;
            choiceLayout.padding = new RectOffset(12, 12, 12, 12);
            choiceLayout.childForceExpandHeight = false;

            _choiceText = CreateText(_monsterChoicePanel.transform, "ChoiceText", "Choose combat mode:");
            _choiceText.alignment = TextAnchor.MiddleCenter;

            _barehandsButton = CreateButton(_monsterChoicePanel.transform, "Barehands", "Barehands", OnBarehandsChoice, out _);
            _weaponButton = CreateButton(_monsterChoicePanel.transform, "Weapon", "Use Weapon", OnWeaponChoice, out _);

            HideMonsterChoice();

            // Game over panel
            _gameOverPanel = CreatePanel(canvasGO.transform, "GameOverPanel", Vector2.zero, Vector2.one);
            var gameOverLayout = _gameOverPanel.AddComponent<VerticalLayoutGroup>();
            gameOverLayout.spacing = 12;
            gameOverLayout.padding = new RectOffset(40, 40, 40, 40);
            gameOverLayout.childAlignment = TextAnchor.MiddleCenter;
            gameOverLayout.childForceExpandHeight = false;
            gameOverLayout.childForceExpandWidth = true;

            var gameOverImage = _gameOverPanel.GetComponent<Image>();
            gameOverImage.color = new Color(0.05f, 0.05f, 0.05f, 0.92f);

            _gameOverText = CreateText(_gameOverPanel.transform, "GameOverText", "GAME OVER");
            _gameOverText.fontSize = 48;
            _gameOverText.alignment = TextAnchor.MiddleCenter;

            _gameOverSubText = CreateText(_gameOverPanel.transform, "GameOverSubText", "Your health hit zero.");
            _gameOverSubText.alignment = TextAnchor.MiddleCenter;

            _gameOverRestartButton = CreateButton(_gameOverPanel.transform, "GameOverRestart", "Restart Run", OnRestartClicked, out _);

            HideGameOver();
        }

        private void ShowMonsterChoice() => _monsterChoicePanel.SetActive(true);
        private void HideMonsterChoice() => _monsterChoicePanel.SetActive(false);
        private void ShowGameOver() => _gameOverPanel.SetActive(true);
        private void HideGameOver()
        {
            if (_gameOverPanel != null) _gameOverPanel.SetActive(false);
        }

        private static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);

            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var img = go.GetComponent<Image>();
            img.color = new Color(0.12f, 0.12f, 0.12f, 0.85f);

            return go;
        }

        private static Text CreateText(Transform parent, string name, string initial)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var text = go.AddComponent<Text>();
            var font = GetUIFont(20);
            if (font == null) Debug.LogError("UI Font not found. Text will not render.");
            text.font = font;
            text.fontSize = 20;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;


            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = 220;

            return text;
        }

        private static Button CreateButton(Transform parent, string name, string labelText, Action onClick, out Text label)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);

            var img = go.GetComponent<Image>();
            img.color = new Color(0.20f, 0.20f, 0.20f, 1f);

            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick());

            var labelGO = new GameObject("Label", typeof(RectTransform));
            labelGO.transform.SetParent(go.transform, false);

            label = labelGO.AddComponent<Text>();
            var font = GetUIFont(20);
            if (font == null) Debug.LogError("UI Font not found. Button labels will not render.");
            label.font = font;
            label.fontSize = 20;
            label.color = Color.white;
            label.alignment = TextAnchor.MiddleCenter;
            label.text = labelText;


            var labelRT = labelGO.GetComponent<RectTransform>();
            labelRT.anchorMin = Vector2.zero;
            labelRT.anchorMax = Vector2.one;
            labelRT.offsetMin = Vector2.zero;
            labelRT.offsetMax = Vector2.zero;

            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = 70;

            return btn;
        }

        private void PushLog(string line)
        {
            const int maxLines = 18;
            _logLines.Enqueue(line);
            while (_logLines.Count > maxLines) _logLines.Dequeue();

            _logText.text = string.Join("\n", _logLines);
        }
        private static Font GetUIFont(int size = 18)
        {
            // Try Unity built-in font (Unity 6+)
            var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f != null) return f;

            // Unity 2021/2022 built-in font
            f = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (f != null) return f;

            // Fallback: use an OS font (works on Windows/Mac)
            // Try a few common font names
            try
            {
                f = Font.CreateDynamicFontFromOSFont("Arial", size);
                if (f != null) return f;
            }
            catch { /* ignore */ }

            try
            {
                f = Font.CreateDynamicFontFromOSFont("Segoe UI", size);
                if (f != null) return f;
            }
            catch { /* ignore */ }

            try
            {
                f = Font.CreateDynamicFontFromOSFont("Helvetica", size);
                if (f != null) return f;
            }
            catch { /* ignore */ }

            return null; // if this happens, we’ll log it where it’s used
        }

        private void EnsureCardSprites()
        {
            if (_monsterSprite != null) return;

            _monsterSprite = CreateCardSprite(new Color(0.55f, 0.15f, 0.15f, 1f), new Color(0.30f, 0.08f, 0.08f, 1f));
            _potionSprite = CreateCardSprite(new Color(0.15f, 0.50f, 0.20f, 1f), new Color(0.08f, 0.30f, 0.10f, 1f));
            _weaponSprite = CreateCardSprite(new Color(0.18f, 0.30f, 0.55f, 1f), new Color(0.08f, 0.16f, 0.30f, 1f));
            _emptySprite = CreateCardSprite(new Color(0.18f, 0.18f, 0.18f, 1f), new Color(0.10f, 0.10f, 0.10f, 1f));
        }

        private Sprite GetSpriteForCard(Card card)
        {
            switch (card.Kind)
            {
                case CardKind.Monster:
                    return _monsterSprite;
                case CardKind.Potion:
                    return _potionSprite;
                case CardKind.Weapon:
                    return _weaponSprite;
                default:
                    return _emptySprite;
            }
        }

        private static Sprite CreateCardSprite(Color fill, Color border)
        {
            const int width = 64;
            const int height = 96;
            const int borderSize = 2;

            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool isBorder = x < borderSize || x >= width - borderSize || y < borderSize || y >= height - borderSize;
                    tex.SetPixel(x, y, isBorder ? border : fill);
                }
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Point;
            tex.Apply();

            return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
        }

    }


}
