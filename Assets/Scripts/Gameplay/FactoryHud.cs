using UnityEngine;
using UnityEngine.UI;

namespace ScrapFactory
{
    public sealed class FactoryHud : MonoBehaviour
    {
        [SerializeField] private FactoryInput controls;
        [SerializeField] private Button drop;
        [SerializeField] private Button autoDrop;
        [SerializeField] private Button reset;
        [SerializeField] private Text controlsHint;
        private FactoryGame game;
        [SerializeField] private Text score;
        [SerializeField] private Text stack;
        [SerializeField] private Text multiplier;
        [SerializeField] private Text recentDelivery;
        [SerializeField] private Button assemble;
        [SerializeField] private Text assembleLabel;
        [SerializeField] private GameObject sandboxPanel;
        [SerializeField] private Text autoDropLabel;
        [SerializeField] private Text timer;
        [SerializeField] private Text phase;
        [SerializeField] private GameObject modal;
        [SerializeField] private Text modalTitle;
        [SerializeField] private Text modalDetail;
        [SerializeField] private Button primary;
        [SerializeField] private Text primaryLabel;
        [SerializeField] private Button practice;
        [SerializeField] private Button pause;
        [SerializeField] private Button reposition;
        [SerializeField] private GameObject countdownPanel;
        [SerializeField] private Text countdownLabel;

        private void Awake()
        {
            var scaler = GetComponent<CanvasScaler>();
            scaler.matchWidthOrHeight = Screen.height >= Screen.width ? 0f : 1f;
        }

        public void Bind(FactoryGame factory)
        {
            game = factory;
            controls.Bind(factory);
            assemble.onClick.AddListener(game.Assemble);
            drop.onClick.AddListener(game.DropOverCart);
            autoDrop.onClick.AddListener(game.ToggleAutoDrop);
            reset.onClick.AddListener(game.ResetRun);
            primary.onClick.AddListener(() => { if (game.IsPaused) game.TogglePause(); else game.StartRun(); });
            practice.onClick.AddListener(game.StartPractice);
            pause.onClick.AddListener(game.TogglePause);
            reposition.onClick.AddListener(game.RequestReposition);
            sandboxPanel.SetActive(game.SandboxControls);
            controlsHint.text = game.SandboxControls
                ? "← → / A D — движение   •   ↑ ↓ / W S — трек\nПробел — собрать   •   Мышь — как палец"
                : "Веди пальцем влево и вправо\nСвайп вверх / вниз — сменить трек";
        }

        private void LateUpdate()
        {
            if (!game)
                return;

            score.text = game.Score.ToString("N0");
            stack.text = game.StackCount.ToString();
            multiplier.text = $"×{game.Multiplier:0.##}";
            recentDelivery.text = game.ShowLastDelivery ? $"+{game.LastDelivery:N0} очков" : "";
            assemble.interactable = game.IsPlaying && game.StackCount > 0;
            assembleLabel.text = game.StackCount > 0 ? $"СОБРАТЬ  +{game.DeliveryValue:N0}" : "СОБРАТЬ";
            sandboxPanel.SetActive(game.SandboxControls && game.IsPractice && game.IsPlaying);
            if (game.SandboxControls)
                autoDropLabel.text = game.AutoDrop ? "АВТО ВКЛ [T]" : "АВТО ВЫКЛ [T]";
            controlsHint.text = game.IsPractice
                ? "← → / A D — движение   •   ↑ ↓ / W S — трек\nПробел — собрать   •   Мышь — как палец"
                : game.TutorialHint;
            int seconds = Mathf.CeilToInt(game.Remaining);
            timer.text = game.IsPractice ? "∞" : $"{seconds / 60:00}:{seconds % 60:00}";
            phase.text = game.ActiveEffect != "" ? game.ActiveEffect : game.IsPractice ? "ПЕСОЧНИЦА" : $"ФАЗА {game.Phase} / 3";
            pause.gameObject.SetActive(game.State == FactoryGame.RunState.Playing && !game.IsPaused);
            bool ready = game.State == FactoryGame.RunState.Ready;
            bool finished = game.State == FactoryGame.RunState.Finished;
            bool paused = game.IsPaused && !ready && !finished;
            modal.SetActive(ready || finished || paused);
            countdownPanel.SetActive(game.State == FactoryGame.RunState.Countdown && !paused);
            countdownLabel.text = Mathf.CeilToInt(game.CountdownRemaining).ToString();
            primary.interactable = !paused || game.CanResume;
            primaryLabel.text = paused ? "ПРОДОЛЖИТЬ" : finished ? "ЕЩЁ РАЗ" : "НАЧАТЬ";
            practice.gameObject.SetActive(game.SandboxControls && !paused);
            reposition.gameObject.SetActive(!game.SandboxControls && (finished || paused));
            modalTitle.text = paused ? game.PauseReason : finished ? "ЗАБЕГ ЗАВЕРШЁН" : "SCRAP FACTORY";
            modalDetail.text = paused ? "Таймер, тележка и груз остановлены.\nПродолжим с того же места." : finished
                ? $"{game.Score:N0} ОЧКОВ\nРекорд: {game.BestScore:N0}\nСдано ящиков: {game.BankedCrates}   Потеряно: {game.MissedCrates}\nНе сдано до сигнала: {game.UnbankedValue:N0} очков"
                : $"Лови ящики на двух треках.\nБольшая стопка повышает множитель.\nНажми «СОБРАТЬ» до конца времени!\nРекорд: {game.BestScore:N0}";
        }
    }
}
