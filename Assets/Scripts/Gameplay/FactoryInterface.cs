using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.UI;

namespace ScrapFactory
{
    internal sealed class FactoryInterface
    {
        internal static readonly Color Navy = new(0.13f, 0.24f, 0.39f);
        internal static readonly Color Dark = new(0.06f, 0.14f, 0.22f);
        internal static readonly Color Ivory = new(1f, 0.95f, 0.85f);
        internal static readonly Color Yellow = new(1f, 0.76f, 0.05f);
        internal static readonly Color Cyan = new(0.12f, 0.83f, 0.9f);
        private static readonly System.Collections.Generic.Dictionary<(Color, int), Sprite> surfaces = new();
        private static Font regular, heavy, black;
        private static Sprite switchTrack, roundKnob;
        internal static readonly System.Collections.Generic.List<RectTransform> ActiveCanvases = new();
        internal readonly RectTransform Root;
        internal readonly RectTransform Safe;

        internal FactoryInterface(string name, int order)
        {
            var canvas = new GameObject(name, typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<Canvas>().sortingOrder = order;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvas.GetComponent<Canvas>().pixelPerfect = true;
            scaler.referenceResolution = new Vector2(540, 960);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            Root = (RectTransform)canvas.transform;
            ActiveCanvases.Add(Root);
            Safe = Box(Root, "Safe area", 0, 0, 1, 1);
            Safe.gameObject.AddComponent<SafeAreaPanel>();
        }

        internal void Dispose()
        {
            ActiveCanvases.Remove(Root);
            if (Root) UnityEngine.Object.Destroy(Root.gameObject);
        }

        internal static RectTransform Box(Transform parent, string name, float l, float b, float r, float t)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(l, b);
            rect.anchorMax = new Vector2(r, t);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        internal static Image Paint(RectTransform rect, Color color, bool rounded = true, int radius = 23)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            if (rounded)
            {
                if (!surfaces.TryGetValue((color, radius), out var surface) || !surface)
                    surfaces[(color, radius)] = surface = MakeSurface(color, radius);
                image.color = Color.white;
                image.sprite = surface;
                image.type = Image.Type.Sliced;
            }
            return image;
        }

        private static Sprite MakeSurface(Color tint, int radius)
        {
            const int size = 96;

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(radius - Mathf.Min(x + .5f, size - x - .5f), 0);
                float dy = Mathf.Max(radius - Mathf.Min(y + .5f, size - y - .5f), 0);
                float edge = radius - Mathf.Sqrt(dx * dx + dy * dy);
                float height = y / (size - 1f);
                float depth = Mathf.Min(edge, Mathf.Min(Mathf.Min(x + .5f, size - .5f - x),
                    Mathf.Min(y + .5f, size - .5f - y)));
                bool recessed = tint == Dark || tint == Ivory;
                var face = Color.Lerp(tint * (tint == Yellow ? .94f : .74f),
                    Color.Lerp(tint, Color.white, tint == Yellow ? .22f : .14f),
                    .8f * height + .2f * (1f - x / (size - 1f)));
                var rim = Color.Lerp(tint * .44f, Color.Lerp(tint, Color.white, .50f), recessed ? 1f - height : height);
                face = Color.Lerp(rim, face, Mathf.SmoothStep(0, 1, (depth - 1f) / 4f));
                if (tint == Navy || tint == Dark || tint == Yellow)
                {
                    float diagonal = .55f * height + .45f * (1f - x / (size - 1f));
                    Color low = tint == Navy ? new Color32(24,47,72,255) : tint == Yellow ? new Color32(255,186,16,255) : new Color32(27,53,79,255);
                    Color high = tint == Navy ? new Color32(52,79,110,255) : tint == Yellow ? new Color32(255,218,84,255) : low;
                    Color border = tint == Yellow ? new Color32(255,227,124,255) : new Color32(80,107,141,255);
                    face = Color.Lerp(border, Color.Lerp(low, high, diagonal), Mathf.Clamp01(depth - 1));
                }
                face.a = tint.a * Mathf.Clamp01(edge + .5f);
                pixels[y * size + x] = face;
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f,
                100, 0, SpriteMeshType.FullRect, new Vector4(26, 26, 26, 26));
        }

        internal static Text Label(RectTransform rect, string value, int size = 24,
            bool bold = true, Color? color = null)
        {
            if (!regular) regular = Resources.Load<Font>("FactoryUI/RubikRegular");
            if (!heavy) heavy = Resources.Load<Font>("FactoryUI/RubikBold");
            if (!black) black = Resources.Load<Font>("FactoryUI/RubikBlack");
            var text = rect.gameObject.AddComponent<Text>();
            bool useBold = bold || AccessibilitySettings.isBoldTextEnabled;
            int preferredSize = Mathf.RoundToInt(size * Mathf.Clamp(AccessibilitySettings.fontScale, 1f, 1.35f));
            text.font = useBold ? (size >= 23 ? black : heavy) : regular;
            text.text = value;
            text.fontSize = preferredSize;
            text.fontStyle = FontStyle.Normal;
            text.color = color ?? Ivory;
            text.alignment = TextAnchor.MiddleCenter;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 11;
            text.resizeTextMaxSize = preferredSize;
            text.raycastTarget = false;
            return text;
        }

        internal static void RecordBadge(RectTransform panel, float bottom, float top, string value)
        {
            var badge = Box(panel, "Record badge", .29f, bottom, .71f, top);
            Paint(badge, Ivory, radius: 12);
            Label(Box(badge, "Record", .06f, .06f, .94f, .94f), value, 16, color: Dark);
        }

        internal static RectTransform ReadoutInset(RectTransform frame, bool hasCaption = false)
        {
            Paint(frame, Navy);
            var inset = Box(frame, "Ivory inset", .07f, hasCaption ? .34f : .12f, .93f, .90f);
            Paint(inset, Ivory);
            return inset;
        }

        internal static Button Action(RectTransform rect, string value, System.Action action,
            bool primary = false, int size = 18, bool quiet = false, float faceInset = .10f)
        {
            Paint(rect, new Color(0, 0, 0, .001f), false).raycastTarget = true;
            var face = Box(rect, "Face", 0, faceInset, 1, 1 - faceInset);
            var image = Paint(face, primary ? Yellow : Dark, radius: 11);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(.85f, .92f, 1f);
            colors.selectedColor = new Color(.72f, .89f, 1f);
            colors.pressedColor = new Color(.76f, .8f, .86f);
            colors.disabledColor = new Color(.55f, .59f, .63f);
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                if (rect.name != "Collect")
                {
                    bool back = rect.name == "Back" || rect.name == "Done" ||
                        value.Contains("Назад") || value == "ОТМЕНА";
                    FactoryAudio.Play(back ? "P01A" : (rect.name == "Pause" || rect.name == "Settings" || rect.name == "Sound" ? "01B" : "01A"));
                }
                action();
            });
            Label(Box(face, "Label", .055f, .02f, .945f, .98f), value, primary ? Mathf.Max(size, 21) : size, !quiet,
                primary ? Dark : Ivory);
            return button;
        }

        internal RectTransform Overlay(string name, float shade = .57f)
        {
            var layer = Box(Root, name, 0, 0, 1, 1);
            Paint(layer, new Color(.03f, .08f, .15f, shade), false).raycastTarget = true;
            var safe = Box(layer, "Safe area", 0, 0, 1, 1);
            safe.gameObject.AddComponent<SafeAreaPanel>();
            return safe;
        }

        internal static RectTransform Card(Transform layer)
        {
            var card = Box(layer, "Panel", .065f, .24f, .935f, .76f);
            Paint(card, Navy);
            return card;
        }

        internal static void LayoutDialog(RectTransform card, string heading, string message,
            params (string label, System.Action action)[] actions)
        {
            var header = Label(Box(card, "Title", 0, 1, 1, 1), heading, 32);
            var body = Label(Box(card, "Detail", 0, 1, 1, 1), message, 20, false);
            var buttons = new RectTransform[actions.Length];
            for (int i = 0; i < actions.Length; i++)
            {
                buttons[i] = Box(card, actions[i].label, 0, 1, 1, 1);
                Action(buttons[i], actions[i].label, actions[i].action, i == 0);
            }
            card.gameObject.AddComponent<FactoryDialogLayout>().Bind(card, header, body, buttons);
        }

        internal static Text ButtonText(Button button) => button.GetComponentInChildren<Text>();

        internal static void Settings(Transform layer, System.Action back)
        {
            var card = Card(layer);
            Label(Box(card, "Title", .08f, .80f, .92f, .96f), "Настройки", 29);
            SwitchRow("Sound", "Звук", .64f, .79f, "Factory.Sound");
            var volume = Box(card, "Volume", .09f, .42f, .91f, .63f);
            Label(Box(volume, "Volume label", 0, .51f, .74f, .98f), "Громкость", 21)
                .alignment = TextAnchor.MiddleLeft;
            var percent = Label(Box(volume, "Volume percent", .74f, .51f, 1, .98f), "", 16);
            percent.alignment = TextAnchor.MiddleRight;
            var sliderRect = Box(volume, "Volume slider", 0, .02f, 1, .55f);
            Paint(sliderRect, new Color(0, 0, 0, .001f), false).raycastTarget = true;
            var rail = Box(sliderRect, "Rail", 0, .5f, 1, .5f);
            rail.offsetMin = new Vector2(11, -4);
            rail.offsetMax = new Vector2(-11, 4);
            Paint(rail, new Color32(79, 103, 128, 255), false);
            var fill = Box(rail, "Volume fill", 0, 0, 1, 1);
            Paint(fill, Yellow, false);
            var travel = Box(sliderRect, "Thumb travel", 0, 0, 1, 1);
            travel.offsetMin = new Vector2(11, 0);
            travel.offsetMax = new Vector2(-11, 0);
            var handle = Box(travel, "Thumb position", .5f, 0, .5f, 1);
            var thumb = Box(handle, "Slider thumb", .5f, .5f, .5f, .5f);
            thumb.sizeDelta = new Vector2(22, 22);
            var slider = sliderRect.gameObject.AddComponent<Slider>();
            slider.targetGraphic = FlatPill(thumb, Ivory, true);
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.SetValueWithoutNotify(PlayerPrefs.GetFloat("Factory.Volume", 1));
            slider.onValueChanged.AddListener(value =>
            {
                PlayerPrefs.SetFloat("Factory.Volume", value);
                percent.text = $"{Mathf.RoundToInt(value * 100)}%";
                ApplySound();
            });
            percent.text = $"{Mathf.RoundToInt(slider.value * 100)}%";
            SwitchRow("Vibration", "Вибрация", .25f, .40f, "Factory.Haptics");
            foreach (float y in new[] { .635f, .415f, .245f })
            {
                var divider = Box(card, "Divider", .09f, y, .91f, y);
                divider.sizeDelta = new Vector2(0, 1);
                Paint(divider, new Color32(79, 103, 128, 255), false);
            }
            Action(Box(card, "Done", .17f, .065f, .83f, .224f), "ГОТОВО",
                () => { PlayerPrefs.Save(); back(); }, true);
            ApplySound();

            void SwitchRow(string name, string caption, float bottom, float top, string key)
            {
                var row = Box(card, name, .09f, bottom, .91f, top);
                var hit = Paint(row, new Color(0, 0, 0, .001f), false);
                hit.raycastTarget = true;
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = hit;
                Label(Box(row, "Label", 0, 0, .74f, 1), caption, 21).alignment = TextAnchor.MiddleLeft;
                var trackRect = Box(row, "Switch", 1, .5f, 1, .5f);
                trackRect.offsetMin = new Vector2(-52, -14);
                trackRect.offsetMax = new Vector2(0, 14);
                var track = FlatPill(trackRect, Color.white);
                var knob = Box(trackRect, "Thumb", 0, .5f, 0, .5f);
                knob.sizeDelta = new Vector2(20, 20);
                FlatPill(knob, Ivory, true);
                void RefreshSwitch()
                {
                    bool on = PlayerPrefs.GetInt(key, 1) == 1;
                    track.color = on ? Yellow : new Color32(103, 128, 154, 255);
                    knob.anchoredPosition = new Vector2(on ? 38 : 14, 0);
                }
                button.onClick.AddListener(() =>
                {
                    FactoryAudio.Play("01B");
                    Toggle(key);
                    ApplySound();
                    RefreshSwitch();
                });
                RefreshSwitch();
            }
        }

        private static Image FlatPill(RectTransform rect, Color color, bool circle = false)
        {
            var image = Paint(rect, color, false);
            ref Sprite sprite = ref (circle ? ref roundKnob : ref switchTrack);
            if (!sprite)
            {
                const int height = 28;
                int width = circle ? height : 52;
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                texture.wrapMode = TextureWrapMode.Clamp;
                var pixels = new Color[width * height];
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Abs(x + .5f - width * .5f) - (width - height) * .5f);
                    float dy = y + .5f - height * .5f;
                    pixels[y * width + x] = new Color(1, 1, 1,
                        Mathf.Clamp01(height * .5f + .25f - Mathf.Sqrt(dx * dx + dy * dy)));
                }
                texture.SetPixels(pixels);
                texture.Apply(false, true);
                sprite = Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * .5f);
            }
            image.sprite = sprite;
            return image;
        }

        private static void Toggle(string key)
        {
            PlayerPrefs.SetInt(key, 1 - PlayerPrefs.GetInt(key, 1));
            PlayerPrefs.Save();
        }

        internal static bool Haptics => PlayerPrefs.GetInt("Factory.Haptics", 1) == 1;
        internal static void ApplySound() => AudioListener.volume =
            PlayerPrefs.GetInt("Factory.Sound", 1) == 1 ? PlayerPrefs.GetFloat("Factory.Volume", 1) : 0;
    }

    internal sealed class FactoryDialogLayout : MonoBehaviour
    {
        private RectTransform card, parent;
        private Text header, body;
        private RectTransform[] buttons;
        private Vector2 previousSize;

        internal void Bind(RectTransform target, Text title, Text detail, RectTransform[] actions)
        {
            card = target;
            parent = (RectTransform)card.parent;
            header = title;
            body = detail;
            buttons = actions;
            card.anchorMin = new Vector2(card.anchorMin.x, .5f);
            card.anchorMax = new Vector2(card.anchorMax.x, .5f);
            Refresh();
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            Vector2 size = parent.rect.size;
            if (previousSize == size || size.x <= 0 || size.y <= 0) return;
            previousSize = size;
            float inset = Mathf.Min(24f, card.rect.width * .07f);
            bool compact = header.text == "Пауза";
            float gap = compact ? 4f : Mathf.Min(10f, size.y * .014f);
            float buttonHeight = compact ? Mathf.Clamp(size.y * .057f, 34f, 54f) : Mathf.Clamp(size.y * .076f, 34f, 72f);
            if (compact) card.anchoredPosition = new Vector2(0, -size.y * .055f);
            float width = card.rect.width - 2 * inset;
            float PreferredHeight(Text text)
            {
                var settings = text.GetGenerationSettings(new Vector2(width, 0));
                settings.resizeTextForBestFit = false;
                return Mathf.Ceil(text.cachedTextGeneratorForLayout.GetPreferredHeight(text.text, settings) / text.pixelsPerUnit) + 4;
            }
            float buttonGap = header.text is "Завершить забег?" or "Завершить обучение?" ? 4f : gap;
            float actionsHeight = buttons.Length * buttonHeight + (buttons.Length - 1) * buttonGap + gap;
            float textHeight = size.y * .94f - 2 * inset - actionsHeight - gap;
            float titleHeight = Mathf.Min(PreferredHeight(header), textHeight * .45f);
            float bodyHeight = string.IsNullOrEmpty(body.text) ? 0f :
                Mathf.Max(0f, Mathf.Min(PreferredHeight(body), textHeight - titleHeight - gap));
            float total = 2 * inset + titleHeight + actionsHeight + (bodyHeight > 0f ? bodyHeight + gap : 0f);
            card.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, total);
            float y = inset;
            void Row(RectTransform row, float height, float after)
            {
                row.offsetMin = new Vector2(inset, -y - height);
                row.offsetMax = new Vector2(-inset, -y);
                y += height + after;
            }
            Row(header.rectTransform, titleHeight, gap);
            body.gameObject.SetActive(bodyHeight > 0f);
            if (bodyHeight > 0f) Row(body.rectTransform, bodyHeight, gap);
            foreach (var button in buttons) Row(button, buttonHeight, buttonGap);
        }
    }

    internal sealed class FactoryAccessibility : MonoBehaviour
    {
        private AccessibilityHierarchy hierarchy;
        private readonly Dictionary<RectTransform, AccessibilityNode> nodes = new();
        private readonly List<RectTransform> elements = new();
        private readonly List<RectTransform> detached = new();
        private readonly HashSet<RectTransform> visible = new();
        private readonly Vector3[] corners = new Vector3[4];
        private float nextRefresh;

        private void LateUpdate()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .25f;
            if (!AssistiveSupport.isScreenReaderEnabled)
            {
                if (hierarchy != null) OnDisable();
                return;
            }
            if (hierarchy == null)
            {
                hierarchy = new AccessibilityHierarchy();
                AssistiveSupport.activeHierarchy = hierarchy;
            }

            visible.Clear();
            bool changed = false;
            foreach (var root in FactoryInterface.ActiveCanvases)
            {
                if (!root || !root.gameObject.activeInHierarchy) continue;
                elements.Clear();
                root.GetComponentsInChildren(false, elements);
                foreach (var element in elements)
                {
                    if (element.TryGetComponent(out Button button))
                        changed |= AddButton(element, button);
                    else if (element.TryGetComponent(out Slider slider))
                        changed |= AddSlider(element, slider);
                    else if (element.TryGetComponent(out Text text) && !string.IsNullOrWhiteSpace(text.text)
                        && !element.GetComponentInParent<Selectable>())
                        changed |= AddText(element, text);
                }
            }
            detached.Clear();
            foreach (var element in nodes.Keys)
                if (!visible.Contains(element)) detached.Add(element);
            foreach (var element in detached)
            {
                hierarchy.RemoveNode(nodes[element], true);
                nodes.Remove(element);
                changed = true;
            }
            if (changed) AssistiveSupport.notificationDispatcher?.SendLayoutChanged();
        }

        private bool AddButton(RectTransform element, Button button)
        {
            string label = element.name switch
            {
                "Pause" => "Пауза",
                "Smaller" => "Уменьшить фабрику",
                "Larger" => "Увеличить фабрику",
                _ => FactoryInterface.ButtonText(button)?.text
            };
            if (string.IsNullOrWhiteSpace(label)) return false;
            string preference = element.name switch
            {
                "Sound" => "Factory.Sound",
                "Vibration" => "Factory.Haptics",
                _ => null
            };
            var node = FindOrAdd(element, label, preference == null ? AccessibilityRole.Button : AccessibilityRole.Toggle,
                out bool added);
            var state = button.IsInteractable() ? AccessibilityState.None : AccessibilityState.Disabled;
            if (preference != null)
            {
                bool enabled = PlayerPrefs.GetInt(preference, 1) == 1;
                string value = enabled ? "Включено" : "Выключено";
                if (node.value != value) node.value = value;
                if (enabled) state |= AccessibilityState.Selected;
            }
            if (node.state != state) node.state = state;
            if (added)
                node.invoked += () =>
                {
                    if (!button || !button.isActiveAndEnabled || !button.IsInteractable()) return false;
                    button.onClick.Invoke();
                    return true;
                };
            return added;
        }

        private bool AddSlider(RectTransform element, Slider slider)
        {
            var node = FindOrAdd(element, "Громкость", AccessibilityRole.Slider, out bool added);
            string value = $"{Mathf.RoundToInt(slider.normalizedValue * 100)}%";
            if (node.value != value) node.value = value;
            if (added)
            {
                node.incremented += () => { if (slider && slider.isActiveAndEnabled) slider.normalizedValue += .1f; };
                node.decremented += () => { if (slider && slider.isActiveAndEnabled) slider.normalizedValue -= .1f; };
            }
            return added;
        }

        private bool AddText(RectTransform element, Text text)
        {
            string label = text.text;
            if (element.parent.parent && element.parent.parent.name == "Timer") label = $"Время · {label}";
            if (element.parent.parent && element.parent.parent.name == "Score") label = $"Счёт · {label}";
            FindOrAdd(element, label, element.name == "Title" ? AccessibilityRole.Header : AccessibilityRole.StaticText,
                out bool added);
            return added;
        }

        private AccessibilityNode FindOrAdd(RectTransform element, string label, AccessibilityRole role, out bool added)
        {
            visible.Add(element);
            added = !nodes.TryGetValue(element, out var node);
            if (added)
            {
                node = hierarchy.AddNode(label);
                node.role = role;
                node.frameGetter = () =>
                {
                    if (!element) return Rect.zero;
                    element.GetWorldCorners(corners);
                    return Rect.MinMaxRect(corners[0].x, Screen.height - corners[2].y,
                        corners[2].x, Screen.height - corners[0].y);
                };
                nodes.Add(element, node);
            }
            else if (node.label != label) node.label = label;
            return node;
        }

        private void OnDisable()
        {
            if (hierarchy != null && AssistiveSupport.activeHierarchy == hierarchy)
                AssistiveSupport.activeHierarchy = null;
            hierarchy = null;
            nodes.Clear();
        }
    }
}
