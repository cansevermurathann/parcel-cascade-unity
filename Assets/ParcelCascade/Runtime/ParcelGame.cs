using System.Collections;
using ParcelCascade.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ParcelCascade.Unity
{
    public sealed class ParcelGame : MonoBehaviour
    {
        private readonly Color ink = new Color32(20, 31, 59, 255);
        private readonly Color[] colors = { new Color32(78, 220, 189, 255), new Color32(255, 183, 102, 255),
            new Color32(173, 153, 255, 255), new Color32(255, 137, 172, 255), new Color32(144, 207, 255, 255) };
        private LevelCatalog catalog;
        private GameSession game;
        private int level;
        private bool busy, paused;
        private Font font;
        private Sprite rounded;
        private RectTransform safeRoot, board, goalTray;
        private Rect lastSafe;
        private Vector2 lastSize;
        private Text title, stats, message;
        private Text[] targets;
        private Button[] tiles;
        private GameObject overlay;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (FindFirstObjectByType<ParcelGame>() == null) new GameObject("Parcel Cascade").AddComponent<ParcelGame>();
        }

        private void Awake()
        {
            Application.targetFrameRate = 60;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            rounded = MakeRoundedSprite();
            catalog = Resources.Load<LevelCatalog>("LevelCatalog");
            if (catalog == null) catalog = ScriptableObject.CreateInstance<LevelCatalog>();
            if (!SessionSave.TryRead(catalog, out level, out game)) game = new GameSession(catalog.levels[0].Rules());
            BuildScreen();
            Refresh("Tap a connected group of 2+ matching parcels.");
            ShowOutcome();
        }

        private void BuildScreen()
        {
            var cameraObject = new GameObject("Background Camera", typeof(Camera));
            cameraObject.GetComponent<Camera>().backgroundColor = ink;
            cameraObject.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
            var canvasObject = new GameObject("Game UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720, 1280); scaler.matchWidthOrHeight = 0.5f;
            if (FindFirstObjectByType<EventSystem>() == null)
                new GameObject("Input", typeof(EventSystem), typeof(StandaloneInputModule));
            safeRoot = Rect("Safe Area", canvas.transform, Vector2.zero, Vector2.one);
            ApplySafeArea();
            TextAt("PARCEL / CASCADE", safeRoot, .07f, .91f, .93f, .97f, 42, Color.white, FontStyle.Bold);
            title = TextAt("", safeRoot, .07f, .855f, .93f, .91f, 25, colors[0]);
            stats = TextAt("", safeRoot, .07f, .795f, .93f, .85f, 24, Color.white);
            goalTray = Panel("Delivery Goals", safeRoot, .05f, .695f, .95f, .785f, new Color32(35, 49, 81, 255));
            BuildGoals();
            var frame = Rect("Board Frame", safeRoot, new Vector2(.055f, .24f), new Vector2(.945f, .68f));
            board = Rect("Parcel Board", frame, Vector2.zero, Vector2.one);
            var ratio = board.gameObject.AddComponent<AspectRatioFitter>();
            ratio.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            ratio.aspectRatio = (float)game.Rules.Width / game.Rules.Height;
            BuildTiles();
            message = TextAt("", safeRoot, .07f, .155f, .93f, .225f, 22, new Color32(206, 219, 240, 255));
            ButtonAt("HINT", safeRoot, .04f, .07f, .25f, .14f, () => StartCoroutine(ShowHint()));
            ButtonAt("UNDO", safeRoot, .27f, .07f, .48f, .14f, Undo);
            ButtonAt("RETRY", safeRoot, .50f, .07f, .71f, .14f, Restart);
            ButtonAt("PAUSE", safeRoot, .73f, .07f, .94f, .14f, () => { if (busy) return; paused = true; ShowModal("Route paused", "Your parcels are safe. Resume when ready.", "RESUME", Resume); });
            TextAt("Bigger groups earn more. Letters identify every color.", safeRoot, .07f, .015f, .93f, .06f, 16, new Color32(161, 179, 210, 255));
        }

        private void BuildGoals()
        {
            if (targets != null) foreach (var target in targets) Destroy(target.gameObject);
            targets = new Text[game.Rules.ColorCount];
            for (int c = 0; c < targets.Length; c++)
                targets[c] = TextAt("", goalTray, (float)c / targets.Length, 0, (float)(c + 1) / targets.Length, 1, 25, colors[c], FontStyle.Bold);
        }

        private void BuildTiles()
        {
            if (tiles != null) foreach (var tile in tiles) Destroy(tile.gameObject);
            tiles = new Button[game.Rules.Width * game.Rules.Height];
            for (int i = 0; i < tiles.Length; i++)
            {
                int index = i, x = i % game.Rules.Width, y = i / game.Rules.Width;
                tiles[i] = ButtonAt("", board, (float)x / game.Rules.Width, (float)y / game.Rules.Height,
                    (float)(x + 1) / game.Rules.Width, (float)(y + 1) / game.Rules.Height, () => Tap(index));
                var rect = (RectTransform)tiles[i].transform;
                rect.offsetMin = new Vector2(4, 4); rect.offsetMax = new Vector2(-4, -4);
                tiles[i].GetComponentInChildren<Text>().fontSize = 30;
            }
        }

        private void Tap(int index)
        {
            if (busy || paused || game.Status != SessionStatus.Playing) return;
            var result = game.Tap(index);
            if (!result.Accepted) { message.text = "Find at least two neighboring parcels with the same letter."; return; }
            // Persist accepted model state before the first animation frame can yield.
            bool saved = SessionSave.Write(level, game);
            StartCoroutine(AnimateMove(result, saved));
        }

        private IEnumerator AnimateMove(MoveResult result, bool saved)
        {
            busy = true;
            for (float t = 0; t < .16f; t += Time.unscaledDeltaTime)
            {
                foreach (int cell in result.Cleared) tiles[cell].transform.localScale = Vector3.one * Mathf.Lerp(1, .15f, t / .16f);
                yield return null;
            }
            foreach (var tile in tiles) tile.transform.localScale = Vector3.one;
            Refresh(result.Shuffled ? "No pairs left: board reshuffled, no move charged." : "Delivered " + result.Cleared.Length + " parcels. Nice route!");
            if (!saved) message.text += " Save unavailable; this session remains playable.";
            busy = false;
            ShowOutcome();
        }

        private void ShowOutcome()
        {
            if (game.Status == SessionStatus.Won)
                ShowModal("Route complete!", "All deliveries made. Score: " + game.Score, level + 1 < catalog.levels.Length ? "NEXT ROUTE" : "PLAY AGAIN", NextLevel);
            else if (game.Status == SessionStatus.Lost)
                ShowModal("One more route?", "Out of moves. Try larger groups and watch your delivery goals.", "TRY AGAIN", Restart);
        }

        private IEnumerator ShowHint()
        {
            if (busy || paused || game.Status != SessionStatus.Playing) yield break;
            busy = true;
            int[] hint = game.Hint();
            if (hint.Length == 0) { busy = false; yield break; }
            var preview = game.Preview(hint[0]);
            message.text = "Group " + preview.ParcelCount + ": +" + preview.ScoreGain + " points, " +
                preview.UsefulDeliveries + " toward goal " + (char)('A' + preview.Color) + ".";
            if (preview.StatusAfter == SessionStatus.Won) message.text += " Completes this route!";
            else if (preview.StatusAfter == SessionStatus.Lost) message.text += " Last move: goals remain.";
            else message.text += " " + preview.MovesLeftAfter + " moves after this.";
            for (float t = 0; t < .65f; t += Time.unscaledDeltaTime)
            {
                foreach (int i in hint) tiles[i].transform.localScale = Vector3.one * (1 + .07f * Mathf.Sin(t * 18));
                yield return null;
            }
            foreach (int i in hint) tiles[i].transform.localScale = Vector3.one;
            busy = false;
        }

        private void Refresh(string status)
        {
            title.text = "ROUTE " + (level + 1).ToString("00") + "  /  " + catalog.levels[level].title;
            stats.text = "MOVES  " + game.MovesLeft + "                          SCORE  " + game.Score;
            for (int c = 0; c < targets.Length; c++) targets[c].text = ((char)('A' + c)) + "  " + (game.Remaining(c) == 0 ? "DONE" : game.Remaining(c).ToString());
            for (int i = 0; i < tiles.Length; i++)
            {
                int color = game.Cell(i);
                tiles[i].GetComponent<Image>().color = colors[color];
                tiles[i].GetComponentInChildren<Text>().text = ((char)('A' + color)).ToString();
            }
            message.text = status;
        }

        private void Resume() { paused = false; if (overlay != null) Destroy(overlay); }
        private void Undo()
        {
            if (busy || paused) return;
            if (!game.TryUndo()) { message.text = "No delivery to undo yet."; return; }
            Resume();
            Refresh("Last delivery undone. Same board, same refill: try a different route.");
            if (!SessionSave.Write(level, game)) message.text += " Save unavailable.";
        }
        private void Restart()
        {
            if (busy) return;
            Resume(); game = new GameSession(catalog.levels[level].Rules());
            board.GetComponent<AspectRatioFitter>().aspectRatio = (float)game.Rules.Width / game.Rules.Height;
            BuildGoals(); BuildTiles(); Refresh("New attempt. The same seed makes every route reproducible."); SessionSave.Write(level, game);
        }
        private void NextLevel()
        {
            level = (level + 1) % catalog.levels.Length;
            Restart();
        }
        private void ShowModal(string heading, string body, string action, UnityEngine.Events.UnityAction callback)
        {
            if (overlay != null) Destroy(overlay);
            var dim = Panel("Modal", safeRoot, 0, 0, 1, 1, new Color(0, 0, 0, .82f)); overlay = dim.gameObject;
            var card = Panel("Card", dim, .07f, .31f, .93f, .69f, new Color32(35, 49, 81, 255));
            TextAt(heading, card, .06f, .67f, .94f, .9f, 36, Color.white, FontStyle.Bold);
            TextAt(body, card, .08f, .43f, .92f, .65f, 23, Color.white);
            ButtonAt(action, card, .12f, .22f, .88f, .4f, callback);
            if (game.Status != SessionStatus.Playing && game.CanUndo)
                ButtonAt("UNDO LAST DELIVERY", card, .12f, .04f, .88f, .2f, Undo);
        }

        private void Update()
        {
            if (lastSafe != Screen.safeArea || lastSize != new Vector2(Screen.width, Screen.height)) ApplySafeArea();
        }
        private void ApplySafeArea()
        {
            lastSafe = Screen.safeArea; lastSize = new Vector2(Screen.width, Screen.height);
            if (Screen.width < 1 || Screen.height < 1) return;
            safeRoot.anchorMin = new Vector2(lastSafe.xMin / Screen.width, lastSafe.yMin / Screen.height);
            safeRoot.anchorMax = new Vector2(lastSafe.xMax / Screen.width, lastSafe.yMax / Screen.height);
        }
        private void OnApplicationPause(bool value) { if (value && game != null) SessionSave.Write(level, game); }
        private void OnApplicationQuit() { if (game != null) SessionSave.Write(level, game); }

        private RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false); rect.anchorMin = min; rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero; return rect;
        }
        private RectTransform Panel(string name, Transform parent, float x0, float y0, float x1, float y1, Color color)
        {
            var rect = Rect(name, parent, new Vector2(x0, y0), new Vector2(x1, y1));
            var image = rect.gameObject.AddComponent<Image>(); image.sprite = rounded; image.type = Image.Type.Sliced; image.color = color;
            return rect;
        }
        private Text TextAt(string value, Transform parent, float x0, float y0, float x1, float y1, int size, Color color, FontStyle style = FontStyle.Normal)
        {
            var rect = Rect("Text", parent, new Vector2(x0, y0), new Vector2(x1, y1));
            var text = rect.gameObject.AddComponent<Text>(); text.font = font; text.text = value;
            text.fontSize = size; text.fontStyle = style; text.color = color; text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false; text.horizontalOverflow = HorizontalWrapMode.Wrap;
            return text;
        }
        private Button ButtonAt(string label, Transform parent, float x0, float y0, float x1, float y1, UnityEngine.Events.UnityAction action)
        {
            var rect = Panel(label, parent, x0, y0, x1, y1, colors[0]);
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = rect.GetComponent<Image>();
            button.onClick.AddListener(action);
            var tint = button.colors; tint.highlightedColor = new Color(.9f, .95f, 1); tint.pressedColor = new Color(.7f, .8f, .9f); button.colors = tint;
            TextAt(label, rect, .02f, .05f, .98f, .95f, 22, ink, FontStyle.Bold);
            return button;
        }
        private Sprite MakeRoundedSprite()
        {
            const int size = 32; const float radius = 8;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(radius - x - .5f, x + .5f - (size - radius));
                float dy = Mathf.Max(radius - y - .5f, y + .5f - (size - radius));
                float alpha = 1 - Mathf.Clamp01(Mathf.Sqrt(Mathf.Max(0, dx) * Mathf.Max(0, dx) + Mathf.Max(0, dy) * Mathf.Max(0, dy)) - radius + 1);
                texture.SetPixel(x, y, new Color(1, 1, 1, alpha));
            }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(8, 8, 8, 8));
        }
    }
}
