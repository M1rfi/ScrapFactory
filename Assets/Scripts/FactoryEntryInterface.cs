using System;
using UnityEngine;
using UnityEngine.UI;
using static ScrapFactory.FactoryInterface;

namespace ScrapFactory
{
    internal sealed class FactoryEntryInterface
    {
        internal const float PlacementCardTop = .325f;
        private readonly FactoryInterface ui;
        private RectTransform page;
        private RectTransform placementCard, placementBack, placementHelp;
        private Text title, detail;
        private Button place, helpButton, smaller, larger;
        private Text sizeLabel;
        private Action decreaseSize, increaseSize;
        private Action placementAction;
        private Action backAction;
        private string placementKey;

        internal FactoryEntryInterface()
        {
            ui = new FactoryInterface("Scrap Factory Menus", 10);
        }

        internal void Dispose() => ui.Dispose();

        private RectTransform Page(string name, bool opaque = true)
        {
            if (page)
            {
                page.parent.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(page.parent.gameObject);
            }
            placementKey = null;
            backAction = null;
            if (opaque)
            {
                page = ui.Overlay(name);
                var backgroundRect = Box(page.parent, "Menu background", 0, 0, 1, 1);
                backgroundRect.SetSiblingIndex(page.GetSiblingIndex());
                var background = backgroundRect.gameObject.AddComponent<MenuBackdrop>();
                bool home = name == "Main menu";
                background.texture = Resources.Load<Texture2D>(home ? "FactoryUI/CartoonWorkshop" : "FactoryUI/CartoonDepot");
                background.color = home ? Color.white : new Color(.55f, .58f, .62f);
                background.raycastTarget = false;
                if (!background.texture) background.color = Dark;
                return page;
            }
            var shell = Box(ui.Root, name, 0, 0, 1, 1);
            page = Box(shell, "Safe area", 0, 0, 1, 1);
            page.gameObject.AddComponent<SafeAreaPanel>();
            return page;
        }

        internal void Hide()
        {
            if (page) page.parent.gameObject.SetActive(false);
            placementKey = null;
            placementAction = null;
            backAction = null;
        }

        internal void Back() => backAction?.Invoke();

        internal void Main(Action play, Action practice)
        {
            ShowStartPanel(play, practice, false);
        }

        private void ShowStartPanel(Action play, Action practice, bool chooseMode)
        {
            var main = Page(chooseMode ? "Play menu" : "Main menu");
            if (!chooseMode)
            {
                var logoArea = Box(main, "Logo area", .116f, .607f, .884f, .807f);
                var artwork = Resources.Load<Texture2D>("FactoryUI/ScrapFactoryLogo");
                if (artwork)
                {
                    var logoRect = Box(logoArea, "Scrap Factory logo", 0, 0, 1, 1);
                    var logo = logoRect.gameObject.AddComponent<RawImage>();
                    logo.texture = artwork;
                    logo.raycastTarget = false;
                    var fit = logoRect.gameObject.AddComponent<AspectRatioFitter>();
                    fit.aspectRatio = (float)artwork.width / artwork.height;
                    fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                }
                else
                    Label(logoArea, "SCRAP FACTORY", 32);
            }
            main = Box(main, "Front panel", .055f, chooseMode ? .30f : .174f, .945f, chooseMode ? .70f : .508f);
            Paint(main, Navy);
            if (chooseMode)
                Label(Box(main, "Title", .04f, .785f, .96f, .96f), "Scrap Factory", 31);
            void Home() => Main(play, practice);
            void Choose() => ShowStartPanel(play, practice, true);
            void Exit()
            {
                var card = Card(Page("Выйти из игры?"));
                backAction = Home;
                LayoutDialog(card, "Выйти из игры?", "", ("Назад", Home), ("ВЫЙТИ", Application.Quit));
            }
            if (chooseMode)
            {
                backAction = Home;
                Action(Box(main, "Start run", .10f, .545f, .90f, .735f), "НАЧАТЬ ЗАБЕГ", play, true);
                Action(Box(main, "Rules", .10f, .32f, .90f, .51f), "Как играть", () => Rules(Choose, practice));
                Action(Box(main, "Back", .10f, .095f, .90f, .285f), "Назад", Home);
                return;
            }
            backAction = Exit;
            Action(Box(main, "Primary action", .10f, .651f, .90f, .909f), "ИГРАТЬ", Choose, true, 29);
            Action(Box(main, "Secondary action", .10f, .347f, .90f, .605f), "Настройки", () =>
            {
                Settings(Page("Settings"), Home);
                backAction = Home;
            }, size: 21);
            Action(Box(main, "Last action", .10f, .043f, .90f, .301f), "Выход", Exit, size: 21);
        }

        private void Rules(Action back, Action practice)
        {
            var card = Guide("Как играть", back, 3, 126, out var content);
            GuideRow(content, 0, 3, "move", "1. Двигай тележку", "Веди пальцем вдоль полосы.", true);
            GuideRow(content, 1, 3, "lane", "2. Меняй путь", "Коснись соседней полосы или переведи на неё палец.", true);
            GuideRow(content, 2, 3, "collect", "3. Сдавай груз", "Лови ящики и жми «Собрать». Высокая стопка даёт больше очков.", true);
            Action(Box(card, "Practice", .09f, .085f, .91f, .162f), "ПОПРОБОВАТЬ", practice, true);
            Action(Box(card, "Items", .09f, .012f, .91f, .082f), "Предметы и бонусы", () => Items(back, practice));
        }

        private void Items(Action back, Action practice)
        {
            void ReturnToRules() => Rules(back, practice);
            var card = Guide("Предметы и бонусы", ReturnToRules, 5, 75, out var content);
            GuideRow(content, 0, 5, "crate", "Ящик", "100 очков до множителя");
            GuideRow(content, 1, 5, "grenade", "Граната", "Разбрасывает груз");
            GuideRow(content, 2, 5, "speed", "Зелёные часы", "Ускоряют падение и выдачу на 5 с");
            GuideRow(content, 3, 5, "slow", "Красные часы", "Замедляют падение и выдачу на 5 с");
            GuideRow(content, 4, 5, "shield", "Щит", "Защищает груз от взрыва на 4 с");
            Action(Box(card, "Done", .09f, .061f, .91f, .154f), "ПОНЯТНО", ReturnToRules, true);
        }

        private RectTransform Guide(string heading, Action back, int rows, float rowHeight, out RectTransform content)
        {
            var card = Box(Page(heading), "Guide panel", .065f, .065f, .935f, .935f);
            Paint(card, Navy);
            backAction = back;
            Action(Box(card, "Back", .06f, .892f, .27f, .991f), "Назад", back, size: 15);
            Label(Box(card, "Title", .29f, .892f, .954f, .991f), heading, 23)
                .alignment = TextAnchor.MiddleLeft;
            var viewport = Box(card, "Guide viewport", .06f, .174f, .94f, .883f);
            Paint(viewport, new Color(0, 0, 0, .001f), false).raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Box(viewport, "Guide content", 0, 1, 1, 1);
            content.pivot = new Vector2(.5f, 1);
            viewport.gameObject.AddComponent<GuideContentHeight>().Bind(content, rows * rowHeight);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            return card;
        }

        private static void GuideRow(RectTransform content, int index, int count, string asset,
            string heading, string body, bool controls = false)
        {
            float top = 1f - (float)index / count;
            var row = Box(content, heading, 0, top - .93f / count, 1, top);
            Paint(row, Dark, radius: 14);
            var imageBox = controls
                ? Box(row, "HUD image", .065f, .05f, .935f, .54f)
                : Box(row, "Model image", .02f, .08f, .24f, .92f);
            var art = Box(imageBox, "Illustration", 0, 0, 1, 1);
            var image = art.gameObject.AddComponent<RawImage>();
            image.texture = Resources.Load<Texture2D>($"FactoryUI/PortraitGuide/{asset}");
            image.raycastTarget = false;
            if (image.texture)
            {
                var aspect = art.gameObject.AddComponent<AspectRatioFitter>();
                aspect.aspectRatio = (float)image.texture.width / image.texture.height;
                aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            }
            float left = controls ? .065f : .27f;
            Label(Box(row, "Heading", left, controls ? .73f : .54f, .95f, .96f), heading, 20)
                .alignment = TextAnchor.MiddleLeft;
            Label(Box(row, "Description", left, controls ? .55f : .12f, .95f, controls ? .75f : .54f), body, 16, false)
                .alignment = TextAnchor.MiddleLeft;
        }

        internal void Dialog(string heading, string message, string primary, Action action, Action back = null,
            string extra = null, Action extraAction = null)
        {
            var card = Card(Page(heading));
            backAction = back;
            var actions = new System.Collections.Generic.List<(string, Action)> { (primary, action) };
            if (extra != null) actions.Add((extra, extraAction));
            if (back != null) actions.Add(("Назад", back));
            LayoutDialog(card, heading, message, actions.ToArray());
        }

        internal void Placement(string key, string heading, string message, string actionText,
            Action action, Action back, Action help, float scale, Action decrease, Action increase)
        {
            decreaseSize = decrease;
            increaseSize = increase;
            if (placementKey == key)
            {
                placementAction = action;
                RefreshSize(scale);
                return;
            }
            if (key == "preview") FactoryAudio.Play("03A");
            if (key == "failed" || key == "camera" || key == "unsupported") FactoryAudio.Play("04A");
            if (placementKey == null)
            {
                var placement = Page("AR placement", false);
                placementBack = Box(placement, "Back", .05f, .895f, .34f, .98f);
                Action(placementBack, "‹ Назад", back);
                placementHelp = Box(placement, "Help", .66f, .895f, .95f, .98f);
                helpButton = Action(placementHelp, "Помощь", help, size: 19);
                var card = placementCard = Box(placement, "Placement panel", .055f, .035f, .945f, PlacementCardTop);
                Paint(card, Navy);
                title = Label(Box(card, "Title", .05f, .795f, .95f, .962f), "", 28);
                detail = Label(Box(card, "Guidance", .065f, .57f, .935f, .79f), "", 19, false);
                var sizeRow = Box(card, "Factory size", .075f, .31f, .925f, .56f);
                Paint(sizeRow, Dark);
                smaller = Action(Box(sizeRow, "Smaller", 0, 0, .24f, 1), "−", () => decreaseSize?.Invoke(), size: 28);
                larger = Action(Box(sizeRow, "Larger", .76f, 0, 1, 1), "+", () => increaseSize?.Invoke(), size: 28);
                sizeLabel = Label(Box(sizeRow, "Size value", .25f, 0, .75f, 1), "", 18);
                place = Action(Box(card, "Place", .075f, .035f, .925f, .285f), "", () => placementAction?.Invoke(), true);
            }
            placementKey = key;
            backAction = back;
            placementAction = action;
            title.text = actionText == "ПОСТАВИТЬ ЗДЕСЬ" ? "Здесь будет фабрика" : heading;
            detail.text = message;
            ButtonText(place).text = actionText;
            place.interactable = action != null;
            place.targetGraphic.color = action != null ? Color.white : new Color(.45f, .48f, .52f);
            ButtonText(place).color = action != null ? Dark : Ivory;
            helpButton.interactable = key != "anchoring";
            RefreshSize(scale);
        }

        internal bool CanStartPinch(Vector2 position) =>
            placementKey != null && Screen.safeArea.Contains(position)
            && !RectTransformUtility.RectangleContainsScreenPoint(placementCard, position)
            && !RectTransformUtility.RectangleContainsScreenPoint(placementBack, position)
            && !RectTransformUtility.RectangleContainsScreenPoint(placementHelp, position);

        private void RefreshSize(float scale)
        {
            bool enabled = placementKey == "search" || placementKey == "preview" || placementKey == "surface" ||
                placementKey == "framing" || placementKey == "failed";
            sizeLabel.text = $"ШИРИНА ≈ {Mathf.RoundToInt(scale * 80f)} см";
            smaller.interactable = enabled && decreaseSize != null;
            larger.interactable = enabled && increaseSize != null;
        }
    }

    internal sealed class GuideContentHeight : MonoBehaviour
    {
        private RectTransform content;
        private float minimum;

        internal void Bind(RectTransform guideContent, float minimumHeight)
        {
            content = guideContent;
            minimum = minimumHeight;
            OnRectTransformDimensionsChange();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!content) return;
            float height = Mathf.Max(minimum, ((RectTransform)transform).rect.height);
            if (!Mathf.Approximately(content.sizeDelta.y, height))
                content.sizeDelta = new Vector2(0, height);
        }
    }

    internal sealed class MenuBackdrop : RawImage
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            Rect rect = GetPixelAdjustedRect();
            mesh.Clear();
            if (rect.width <= 0f || rect.height <= 0f) return;


            float textureAspect = texture ? (float)texture.width / texture.height : 1f;
            Rect uv = CoverUv(rect.width / rect.height, textureAspect);
            mesh.AddVert(new Vector3(rect.xMin, rect.yMin), color, new Vector2(uv.xMin, uv.yMin));
            mesh.AddVert(new Vector3(rect.xMin, rect.yMax), color, new Vector2(uv.xMin, uv.yMax));
            mesh.AddVert(new Vector3(rect.xMax, rect.yMax), color, new Vector2(uv.xMax, uv.yMax));
            mesh.AddVert(new Vector3(rect.xMax, rect.yMin), color, new Vector2(uv.xMax, uv.yMin));
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(2, 3, 0);
        }

        internal static Rect CoverUv(float screenAspect, float textureAspect)
        {
            float width = Mathf.Min(1f, screenAspect / textureAspect);
            float height = Mathf.Min(1f, textureAspect / screenAspect);
            return new Rect((1f - width) * .5f, (1f - height) * .5f, width, height);
        }
    }
}
