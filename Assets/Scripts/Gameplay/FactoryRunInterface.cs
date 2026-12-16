using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static ScrapFactory.FactoryInterface;

namespace ScrapFactory
{
    internal sealed class FactoryRunInterface : MonoBehaviour
    {
        private FactoryGame game;
        private FactoryInterface ui;
        private RectTransform hud, modal, countdown;
        private Text score, timer, cargo, collectText, countdownText, notice, shield, speed;
        private Text multiplier;
        private Button collect;
        private FactoryLanePad pad;
        private string visiblePage;
        private string menu;
        private bool tutorial;
        private int tutorialStep;
        private int deliveriesBeforeTutorialCollection;
        private int previousMisses;
        private float missUntil;
        private float nextCounterRefresh;

        internal void Bind(FactoryGame factory)
        {
            game = factory;
            ui = new FactoryInterface("Scrap Factory HUD", 20);
            hud = Box(ui.Safe, "Run HUD", 0, 0, 1, 1);
            score = Counter(Box(hud, "Score", .04f, .916f, .274f, .973f), null);
            timer = Counter(Box(hud, "Timer", .38f, .916f, .62f, .973f), null);
            Action(Box(hud, "Pause", .81f, .898f, .965f, .978f), "Ⅱ", game.TogglePause, size: 29, faceInset: .17f);
            var backing = Box(hud, "Run notice", .18f, .838f, .82f, .881f);
            Paint(backing, Dark);
            notice = Label(Box(backing, "Message", .04f, .07f, .96f, .93f), "", 19);
            shield = Chip(hud, "Shield", .31f, .69f, Cyan);
            speed = Chip(hud, "Clock", .23f, .77f, Ivory);

            var dock = Box(hud, "Controls", .04f, .072f, .96f, .218f);
            var trackArea = Box(dock, "Two-lane touchpad", 0, 0, .655f, 1);
            Paint(trackArea, Navy).raycastTarget = true;
            var farMarker = Lane(trackArea, true);
            var nearMarker = Lane(trackArea, false);
            pad = trackArea.gameObject.AddComponent<FactoryLanePad>();
            pad.Bind(game, farMarker, nearMarker);
            var cargoPanel = Box(dock, "Held cargo", .68f, .69f, 1, 1);
            Paint(cargoPanel, Navy);
            Label(Box(cargoPanel, "Cargo label", .025f, .1f, .32f, .9f), "ГРУЗ", 14);
            var countTile = Box(cargoPanel, "Count tile", .33f, .18f, .53f, .82f);
            Paint(countTile, Ivory);
            cargo = Label(Box(countTile, "Count", 0, 0, 1, 1), "", 22, color: Dark);
            var factorTile = Box(cargoPanel, "Multiplier tile", .60f, .18f, .95f, .82f);
            Paint(factorTile, Ivory);
            multiplier = Label(Box(factorTile, "Factor", 0, 0, 1, 1), "", 20, color: Dark);
            collect = Action(Box(dock, "Collect", .68f, 0, 1, .65f), "СОБРАТЬ", game.Assemble, true, size: 21, faceInset: .065f);
            collectText = ButtonText(collect);
            countdown = Box(ui.Safe, "Countdown", .35f, .43f, .65f, .60f);
            Paint(countdown, Navy);
            countdownText = Label(Box(countdown, "Seconds", 0, 0, 1, 1), "", 84);
        }

        internal void BeginTraining() => BeginRun(true, true);

        private void OnDestroy() => ui?.Dispose();

        internal void SetRepositioning(bool value) => ui.Root.gameObject.SetActive(!value);

        private static Text Counter(RectTransform rect, string caption)
        {
            var insert = ReadoutInset(rect, caption != null);
            if (caption != null) Label(Box(rect, caption, .05f, .03f, .95f, .33f), caption, 15);
            return Label(Box(insert, "Value", .09f, .12f, .91f, .88f), "", 31, color: Dark);
        }

        private static Text Chip(Transform parent, string name, float left, float right, Color tint)
        {
            var panel = Box(parent, name, left, .824f, right, .866f);
            if (name == "Clock")
            {
                panel.anchorMin -= new Vector2(0, .048f);
                panel.anchorMax -= new Vector2(0, .048f);
            }
            Paint(panel, Dark);
            return Label(Box(panel, "Effect", .02f, 0, .98f, 1), "", 19, color: tint);
        }

        private static RectTransform Lane(RectTransform parent, bool far)
        {
            var lane = Box(parent, far ? "Far" : "Near", .035f, far ? .53f : .04f,
                .965f, far ? .96f : .47f);
            Paint(lane, far ? new Color(.09f, .23f, .29f) : Dark);
            Label(Box(lane, "Track name", .06f, .48f, .59f, .95f), far ? "ДАЛЬНИЙ" : "БЛИЖНИЙ", 18).alignment = TextAnchor.MiddleLeft;
            Paint(Box(lane, "Rail", .10f, .245f, .90f, .32f), far ? Cyan : Yellow, radius: 3);
            var marker = Box(lane, "Cart marker", .5f, .2825f, .5f, .2825f);
            marker.sizeDelta = new Vector2(24, 24);
            Paint(marker, far ? Cyan : Yellow);
            return marker;
        }

        private void LateUpdate()
        {
            if (!game) return;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) Back();
            var state = game.State;
            bool running = state == FactoryGame.RunState.Countdown || state == FactoryGame.RunState.Playing;
            int seconds = Mathf.CeilToInt(game.Remaining);
            if (running && Time.unscaledTime >= nextCounterRefresh)
            {
                nextCounterRefresh = Time.unscaledTime + .10f;
                countdownText.text = Mathf.CeilToInt(game.CountdownRemaining).ToString();
                score.text = game.Score.ToString("N0");
                timer.text = game.IsPractice ? "∞" : $"{seconds / 60:00}:{seconds % 60:00}";
                cargo.text = game.StackCount.ToString();
                multiplier.text = $"×{game.Multiplier:0.##}".Replace('.', ',');
                collectText.text = game.StackCount > 0 ? $"СОБРАТЬ\n+{game.DeliveryValue:N0}" : "СОБРАТЬ";
                shield.text = $"ЩИТ · {game.ShieldRemaining:0.0} с";
                speed.text = $"{(game.FallRate > 1 ? "УСКОРЕНИЕ" : "ЗАМЕДЛЕНИЕ")} · {game.EffectRemaining:0.0} с";
            }
            collect.interactable = game.IsPlaying && game.StackCount > 0;
            shield.transform.parent.gameObject.SetActive(game.ShieldActive);
            speed.transform.parent.gameObject.SetActive(game.EffectRemaining > 0);
            speed.color = game.FallRate > 1 ? new Color(.52f, 1, .65f) : new Color(1, .64f, .6f);

            if (game.MissedCrates > previousMisses) missUntil = Time.time + 1.4f;
            previousMisses = game.MissedCrates;
            if (tutorial && game.IsPlaying)
            {
                int previousStep = tutorialStep;
                if (tutorialStep == 0 && Mathf.Abs(game.Cart.LocalPosition.x) > .045f) tutorialStep++;
                else if (tutorialStep == 1 && game.Cart.BackTrackSelected)
                {
                    deliveriesBeforeTutorialCollection = game.BankedCrates;
                    tutorialStep++;
                }
                else if (tutorialStep == 2 && game.BankedCrates > deliveriesBeforeTutorialCollection) tutorialStep++;
                if (tutorialStep != previousStep) FactoryAudio.Play("N04A");
            }
            notice.text = tutorial ? TutorialMessage() :
                game.ShowLastDelivery ? $"+{game.LastDelivery:N0} очков" :
                !game.IsPractice && running && seconds <= 5 ? "Успей сдать груз!" :
                !string.IsNullOrEmpty(game.CurrentNotice) ? game.CurrentNotice :
                Time.time < missUntil ? "Ящик потерян" :
                game.IsPractice ? "ОБУЧЕНИЕ" : $"ФАЗА {game.Phase} / 3";
            var noticePanel = (RectTransform)notice.transform.parent;
            bool showingEffects = game.ShieldActive || game.EffectRemaining > 0;
            float noticeBottom = game.EffectRemaining > 0 ? .724f : showingEffects ? .772f : .835f;
            float noticeTop = noticeBottom + .046f;
            noticePanel.anchorMin = tutorial ? new Vector2(.06f, .227f) : new Vector2(.17f, noticeBottom);
            noticePanel.anchorMax = tutorial ? new Vector2(.94f, .290f) : new Vector2(.83f, noticeTop);
            pad.Refresh();

            string page = menu ?? (running && game.IsPaused && !game.CanResume ? "tracking" :
                (state == FactoryGame.RunState.Ready ? "ready" :
                 state == FactoryGame.RunState.Finished ? "result" :
                 tutorial && tutorialStep == 3 ? "tutorialDone" :
                 game.IsPaused ? (game.ResumePending ? "recovered" : "pause") :
                 ""));
            bool unobstructed = page.Length == 0;
            hud.gameObject.SetActive(running && unobstructed);
            countdown.gameObject.SetActive(state == FactoryGame.RunState.Countdown && unobstructed);
            if (visiblePage != page) Show(page);
        }

        private string TutorialMessage() => tutorialStep switch
        {
            0 => "1 / 3  Веди палец вдоль полосы",
            1 => "2 / 3  Переключись на дальнюю полосу",
            _ => "3 / 3  Поймай ящик и нажми «СОБРАТЬ»"
        };

        private void BeginRun(bool practice, bool guided = false)
        {
            tutorial = guided;
            tutorialStep = 0;
            deliveriesBeforeTutorialCollection = 0;
            menu = null;
            missUntil = 0;
            nextCounterRefresh = 0;
            previousMisses = 0;
            if (practice) game.StartPractice();
            else game.StartRun();
        }

        private void Back()
        {
            if (menu != null) { menu = null; return; }
            if (game.State == FactoryGame.RunState.Ready || game.State == FactoryGame.RunState.Finished)
            {
                game.RequestMenu();
                return;
            }
            if (!game.CanResume || (tutorial && tutorialStep == 3)) menu = "home";
            else game.TogglePause();
        }

        private static void ResultStat(RectTransform card, int column, string title, int value)
        {
            float left = .075f + column * .293f;
            var stat = Box(card, title, left, .495f, left + .263f, .652f);
            Paint(stat, Dark, radius: 14);
            Label(Box(stat, "Caption", .035f, .60f, .965f, .96f), title, 16, false);
            Label(Box(stat, "Value", .035f, .06f, .965f, .64f), value.ToString("N0"), 28);
        }

        private void Show(string page)
        {
            visiblePage = page;
            if (modal)
            {
                modal.parent.gameObject.SetActive(false);
                Destroy(modal.parent.gameObject);
            }
            if (page == "") return;
            modal = ui.Overlay(page, page == "ready" ? .10f : .75f);
            if (page == "settings") { Settings(modal, () => menu = null); return; }
            var card = Card(modal);
            string title;
            string message;
            (string, System.Action)[] actions;
            switch (page)
            {
                case "ready":
                    card.anchorMin = new Vector2(.055f, .025f);
                    card.anchorMax = new Vector2(.945f, .47f);
                    Label(Box(card, "Title", .05f, .763f, .95f, .929f), "Фабрика готова", 26);
                    Label(Box(card, "Detail", .08f, .625f, .92f, .77f), "Лови груз и сдавай его до сигнала.", 17, false);
                    RecordBadge(card, .505f, .622f, $"Рекорд · {game.BestScore:N0}");
                    Action(Box(card, "Start", .10f, .335f, .90f, .485f), "НАЧАТЬ", () => BeginRun(false), true);
                    Action(Box(card, "Reposition", .10f, .183f, .90f, .329f), "Переставить фабрику", game.RequestReposition);
                    Action(Box(card, "Menu", .10f, .037f, .90f, .177f), "В главное меню", game.RequestMenu);
                    return;
                case "result":
                    bool hasCargo = game.UnbankedValue > 0;
                    card.anchorMin = new Vector2(.08f, hasCargo ? .22f : .25f);
                    card.anchorMax = new Vector2(.92f, hasCargo ? .78f : .75f);
                    Label(Box(card, "Title", .05f, .82f, .95f, .98f), game.NewRecord ? "Новый рекорд!" : "Смена завершена", 33);
                    var total = Box(card, "Score insert", .075f, .67f, .925f, .81f);
                    Paint(total, Ivory);
                    Label(Box(total, "Points", .03f, 0, .97f, 1), game.Score.ToString("N0"), 53, color: Dark);
                    ResultStat(card, 0, "Сдано", game.BankedCrates);
                    ResultStat(card, 1, "Потеряно", game.MissedCrates);
                    ResultStat(card, 2, "Осталось", game.RemainingCrates);
                    RecordBadge(card, .415f, .485f, $"Рекорд · {game.BestScore:N0}");
                    if (hasCargo)
                        Label(Box(card, "Summary", .05f, .347f, .95f, .405f),
                            $"Несданный груз · {game.UnbankedValue:N0} очков", 15, false);
                    Action(Box(card, "Retry", .075f, hasCargo ? .235f : .266f, .925f, hasCargo ? .337f : .381f),
                        "ЕЩЁ РАЗ", () => BeginRun(false), true);
                    Action(Box(card, "Reposition", .075f, hasCargo ? .127f : .144f, .925f, hasCargo ? .229f : .260f),
                        "Переставить фабрику", game.RequestReposition);
                    Action(Box(card, "Home", .075f, .022f, .925f, hasCargo ? .121f : .138f), "В главное меню", () => game.RequestMenu());
                    return;
                case "tracking":
                    title = "Верни камеру к фабрике";
                    message = "Игра на паузе. Наведи телефон на место, где стоит фабрика.";
                    actions = new[] { ("Переставить фабрику", (System.Action)(() => menu = "reposition")),
                        (game.IsPractice ? "Завершить обучение" : "Завершить забег", () => menu = "exit"),
                        ("В главное меню", () => menu = "home") };
                    break;
                case "reposition":
                    title = "Переставить фабрику?";
                    message = "Продолжишь с того же места в смене после установки.";
                    actions = new[] { ("ОТМЕНА", (System.Action)(() => menu = null)),
                        ("Переставить", () =>
                        {
                            menu = null;
                            game.RequestReposition();
                        }) };
                    break;
                case "home":
                    title = "В главное меню?";
                    message = game.IsPractice ? "Обучение завершится." :
                        "Забег завершится. Лучший результат сохранится.";
                    actions = new[] { ("ОТМЕНА", (System.Action)(() => menu = null)),
                        ("В главное меню", () => { game.FinishRun(); game.RequestMenu(); }) };
                    break;
                case "exit":
                    title = game.IsPractice ? "Завершить обучение?" : "Завершить забег?";
                    message = game.IsPractice ? "Ты вернёшься в главное меню." :
                        "Сданные очки попадут в результат. Несданный груз очков не принесёт.";
                    actions = new[] { ("ОТМЕНА", (System.Action)(() => menu = null)),
                        ("Завершить", () => { menu = null; if (game.IsPractice) game.RequestMenu(); else game.FinishRun(); }) };
                    break;
                case "tutorialDone":
                    title = "Всё получилось!";
                    message = "Ты передвинул тележку, сменил путь и сдал груз.";
                    actions = new[] { ("НАЧАТЬ ЗАБЕГ", (System.Action)(() => BeginRun(false))),
                        ("В главное меню", game.RequestMenu) };
                    break;
                case "recovered":
                    title = "Продолжим?";
                    message = "Фабрика снова в кадре. Время и груз сохранены.";
                    actions = new[] { ("ПРОДОЛЖИТЬ", (System.Action)game.TogglePause) };
                    break;
                default:
                    title = "Пауза";
                    message = "Таймер, груз и бонусы остановлены.";
                    actions = new[] { ("ПРОДОЛЖИТЬ", (System.Action)game.TogglePause), ("Настройки", () => menu = "settings"),
                        ("Переставить фабрику", () => menu = "reposition"),
                        (game.IsPractice ? "Завершить обучение" : "Завершить забег", () => menu = "exit") };
                    break;
            }
            LayoutDialog(card, title, message, actions);
            if (page == "tutorialDone" && !game.IsPaused) game.TogglePause();
        }
    }
}
