using System.Collections.Generic;
using UnityEngine;

namespace ScrapFactory
{
    public sealed class FactoryGame : MonoBehaviour
    {
        public enum RunState { Ready, Countdown, Playing, Finished }
        [System.Serializable]
        private struct MultiplierTier
        {
            [Min(1)] public int minimumCrates;
            [Min(1f)] public float multiplier;
        }

        [Header("References")]
        [SerializeField] private CartController cart;
        [SerializeField] private FallingCrate cratePrefab;
        [SerializeField] private FallingCrate[] crateVariants;
        [SerializeField] private FactoryHud hudPrefab;
        [SerializeField] private DemoRules rules;
        [SerializeField] private FallingBomb bombPrefab;

        [SerializeField] private FallingBonus[] bonusPrefabs;
        private readonly List<FallingBonus> bonuses = new();
        public float EffectRemaining { get; private set; }
        public float ShieldRemaining { get; private set; }
        public bool ShieldActive => ShieldRemaining > 0f;
        public float FallRate { get; private set; } = 1f;
        public string ActiveEffect => ShieldActive ? $"ЩИТ {ShieldRemaining:0.0}с" : EffectRemaining > 0 ? $"{(FallRate > 1 ? "УСКОРЕНИЕ" : "ЗАМЕДЛЕНИЕ")} {EffectRemaining:0.0}с" : "";

        [Header("Cargo")]
        [Tooltip("Spawn height above the factory base, in metres.")]
        [SerializeField, Min(0.1f)] private float dropHeight = 0.44f;
        [SerializeField, Min(0.2f)] private float spawnInterval = 3.05f;
        [SerializeField, Min(0.01f)] private float gravityScale = 0.042f;
        [SerializeField, Min(1)] private int crateValue = 100;
        [Tooltip("Remove crates that fall below this height in factory-local metres.")]
        [SerializeField] private float missHeight = 0.032f;

        [Header("Scoring")]
        [SerializeField] private MultiplierTier[] multiplierTiers =
        {
            new() { minimumCrates = 3, multiplier = 1.5f },
            new() { minimumCrates = 5, multiplier = 2f },
            new() { minimumCrates = 8, multiplier = 3f },
            new() { minimumCrates = 11, multiplier = 5f }
        };

        [Header("Sandbox")]
        [Tooltip("Shows the manual drop, auto drop and reset controls in the editor scene.")]
        [SerializeField] private bool sandboxControls;
        [SerializeField] private bool autoDropAtStart = true;

        private readonly List<FallingCrate> crates = new();
        private readonly HashSet<FallingCrate> heldCrates = new();
        private readonly HashSet<FallingCrate> transferringCrates = new();
        private FactoryHud hud;
        private float nextDrop;
        private float lastDeliveryTime;
        private readonly List<FallingBomb> bombs = new();
        private float countdownRemaining;
        private bool trackingAvailable = true;
        private Pose positionBeforeReposition;
        private float scaleBeforeReposition;
        private bool appFocused = true;
        private bool userPaused;
        private int totalDrops;
        private int nextBonusDrop, nextBombDrop;
        private float bombsAllowedAt;
        private int bankedCrates;
        private bool movedInTutorial;
        private bool switchedInTutorial;
        private bool collectedInTutorial;
        private int droppedBombs;
        private int lastPhase;
        private float notificationUntil;
        private string notification;
        private int unbankedValue;
        private bool physicsSuspended;
        private float pauseStarted;

        public RunState State { get; private set; } = RunState.Ready;
        public bool IsPractice { get; private set; }
        public bool IsPaused => !trackingAvailable || !appFocused || userPaused;
        public bool IsPlaying => State == RunState.Playing && !IsPaused;
        public bool CanResume => trackingAvailable && appFocused;
        public bool ResumePending { get; private set; }
        internal bool StartInTraining { get; set; }
        public bool NewRecord { get; private set; }
        public string CurrentNotice => Time.time < notificationUntil ? notification : "";
        public event System.Action RepositionRequested;
        public event System.Action MenuRequested;
        public void RequestReposition() => RepositionRequested?.Invoke();
        public void RequestMenu() => MenuRequested?.Invoke();
        public bool IsHeldCargo(FallingCrate crate)
        {
            UpdateStack();
            return heldCrates.Contains(crate);
        }
        public float Remaining { get; private set; }
        public float CountdownRemaining => countdownRemaining;
        public int BestScore { get; private set; }
        public int BankedCrates => bankedCrates;
        public int MissedCrates { get; private set; }
        public int UnbankedValue => unbankedValue;
        public int RemainingCrates { get; private set; }
        public int Phase => IsPractice ? 1 : Mathf.Clamp(1 + Mathf.FloorToInt((1f - Remaining / Duration) * 3f), 1, 3);
        private float Duration => rules ? Mathf.Max(10f, rules.duration) : 90f;
        public string PauseReason => !trackingAvailable ? "Верни камеру к фабрике" : "Игра на паузе";
        public string TutorialHint => Time.time < notificationUntil ? notification :
            !movedInTutorial ? "Веди пальцем влево и вправо — двигай тележку" :
            !switchedInTutorial ? "Свайп вверх — задний трек, вниз — передний" :
            !collectedInTutorial ? "Лови ящики и нажми «СОБРАТЬ».\nТри ящика дают множитель ×1,5" :
            "Большая стопка — больше очков.\nСдавай груз, пока он не упал!";

        public CartController Cart => cart;
        public bool SandboxControls => sandboxControls;
        public bool AutoDrop { get; private set; }
        public int Score { get; private set; }
        public int StackCount => heldCrates.Count;
        public int StackValue { get; private set; }
        public int LastDelivery { get; private set; }
        public bool ShowLastDelivery => LastDelivery > 0 && Time.time - lastDeliveryTime < 2f;
        public float Multiplier { get; private set; } = 1f;
        public int DeliveryValue => Mathf.RoundToInt(StackValue * Multiplier);

        private int lastAudioSecond = -1;
        private float lastAudioMultiplier = 1f;
        private int cargoSoundVariant;

        private void Start()
        {
            FactoryAudio.Bind(this);
            cart.MoveCargo += MoveHeldCargo;
            BestScore = PlayerPrefs.GetInt("ScrapFactory.Demo.Best", 0);
            AutoDrop = autoDropAtStart;
            ClearRun();
            if (sandboxControls)
            {
                hud = Instantiate(hudPrefab);
                hud.Bind(this);
            }
            else
            {
                var interfaceView = gameObject.AddComponent<FactoryRunInterface>();
                interfaceView.Bind(this);
                if (StartInTraining) interfaceView.BeginTraining();
            }
        }

        private void Update()
        {
            cart.enabled = IsPlaying;
            if (IsPaused) return;
            if (State == RunState.Countdown)
            {
                TickAudio(countdownRemaining);
                countdownRemaining -= Time.deltaTime;
                if (countdownRemaining <= 0f)
                {
                    State = RunState.Playing;
                    nextDrop = Time.time + WaveInterval;
                    FactoryAudio.Play("N05B");
                    Debug.Log("Scrap Factory: run started.");
                }
            }
            else if (State == RunState.Playing)
            {
                if (EffectRemaining > 0f) { EffectRemaining = Mathf.Max(0, EffectRemaining - Time.deltaTime); if (EffectRemaining == 0) { SetFallRate(1f); FactoryAudio.Play("23A", .35f); } }
                if (ShieldActive)
                {
                    ShieldRemaining = Mathf.Max(0, ShieldRemaining - Time.deltaTime);
                    if (!ShieldActive) FactoryAudio.Play("23A", .35f);
                }
                movedInTutorial |= Mathf.Abs(cart.LocalPosition.x) > .045f;
                switchedInTutorial |= cart.BackTrackSelected;
                if (!IsPractice)
                {
                    Remaining = Mathf.Max(0f, Remaining - Time.deltaTime);
                    if (Phase != lastPhase)
                    {
                        lastPhase = Phase;
                        bool bombPhase = Phase == 3 && rules && rules.bombsEnabled && bombPrefab;
                        if (bombPhase)
                        {
                            bombsAllowedAt = Time.time + 4f;
                            nextBombDrop = totalDrops;
                        }
                        FactoryAudio.Play(bombPhase ? "17B" : "06B");
                        Notify(bombPhase
                            ? "Осторожно! Скоро появятся бомбы.\nБомбу нельзя ловить!" : $"Фаза {Phase}: темп растёт", 4f);
                    }
                    if (Remaining <= 5f) TickAudio(Remaining);
                    if (Remaining <= 0f) FinishRun();
                }
            }
        }

        private void TickAudio(float seconds)
        {
            int second = Mathf.CeilToInt(seconds);
            if (second == lastAudioSecond || second <= 0) return;
            lastAudioSecond = second;
            FactoryAudio.Play("07A", .32f);
        }

        private void FixedUpdate()
        {
            if (!IsPlaying) return;
            RemoveMissedCrates();

            for (int i = bombs.Count - 1; i >= 0; i--)
                if (!bombs[i] || transform.InverseTransformPoint(bombs[i].transform.position).y < missHeight)
                {
                    if (bombs[i]) Destroy(bombs[i].gameObject);
                    bombs.RemoveAt(i);
                }

            for (int i = bonuses.Count - 1; i >= 0; i--) if (!bonuses[i] || transform.InverseTransformPoint(bonuses[i].transform.position).y < missHeight) { if (bonuses[i]) Destroy(bonuses[i].gameObject); bonuses.RemoveAt(i); }
            UpdateStack();
            if (Multiplier > lastAudioMultiplier) FactoryAudio.Play("N10A", .44f);
            lastAudioMultiplier = Multiplier;
            foreach (var crate in crates) if (crate) crate.SetProtected(ShieldActive && heldCrates.Contains(crate));
            if (AutoDrop && Time.time >= nextDrop)
            {
                SpawnNextItem();
                nextDrop = Time.time + WaveInterval / FallRate;
            }
        }

        private void RemoveMissedCrates()
        {
            for (int i = crates.Count - 1; i >= 0; i--)
            {
                FallingCrate crate = crates[i];
                if (crate && transform.InverseTransformPoint(crate.Position).y >= missHeight) continue;
                if (crate)
                {
                    MissedCrates++;
                    FactoryAudio.Play("N07B", .28f);
                }
                RemoveCrateAt(i);
            }
        }

        private void SpawnNextItem()
        {
            float x = Random.Range(-cart.Travel, cart.Travel);
            bool back = Random.value < .5f;
            bool bombDue = !IsPractice && Phase == 3 && rules && rules.bombsEnabled && bombPrefab
                && Time.time >= bombsAllowedAt && totalDrops >= nextBombDrop;
            bool bonusDue = totalDrops >= nextBonusDrop && bonusPrefabs != null && bonusPrefabs.Length == 3;

            if (bombDue)
            {
                if (!DropBomb(x, back)) return;
                nextBombDrop = totalDrops + Mathf.Max(4, rules.dropsBetweenBombs);
            }
            else if (bonusDue)
            {
                if (!TryDropBonus((BonusKind)Random.Range(0, 3), x, back)) return;
                nextBonusDrop += 7;
            }
            else
            {
                bool useCartPosition = IsPractice || totalDrops < 3;
                if (!Drop(useCartPosition ? cart.LocalPosition.x : x,
                    useCartPosition ? cart.BackTrackSelected : back, dropHeight)) return;
            }
            totalDrops++;
        }

        private float WaveInterval => spawnInterval * PhaseFactor(rules ? rules.intervalFactors : Vector3.one);

        private float PhaseFactor(Vector3 values) => IsPractice ? 1f :
            Mathf.Max(.1f, Phase == 1 ? values.x : Phase == 2 ? values.y : values.z);

        public void StartRun()
        {
            ClearRun();
            IsPractice = false;
            AutoDrop = true;
            countdownRemaining = rules ? rules.countdown : 3f;
            State = countdownRemaining > 0f ? RunState.Countdown : RunState.Playing;
        }

        public void StartPractice()
        {
            ClearRun();
            IsPractice = true;
            AutoDrop = !sandboxControls;
            State = RunState.Playing;
        }

        public void FinishRun()
        {
            if ((State != RunState.Playing && State != RunState.Countdown) || IsPractice) return;
            RemoveMissedCrates();
            UpdateStack();
            RemainingCrates = crates.Count;
            unbankedValue = DeliveryValue;
            State = RunState.Finished;
            NewRecord = Score > BestScore;
            FactoryAudio.Play(NewRecord ? "P08A" : "24A");
            if (NewRecord)
            {
                BestScore = Score;
                PlayerPrefs.SetInt("ScrapFactory.Demo.Best", BestScore);
                PlayerPrefs.Save();
            }
            ClearCargo();
            UpdateStack();
            Debug.Log($"Scrap Factory: run finished, score={Score}, crates={bankedCrates}, missed={MissedCrates}.");
        }

        public void TogglePause()
        {
            if (!CanResume) return;
            if (State == RunState.Playing || State == RunState.Countdown) userPaused = !userPaused;
            if (!userPaused) ResumePending = false;
            SyncSuspension();
        }

        public void SetTrackingAvailable(bool available)
        {
            if (trackingAvailable == available) return;
            trackingAvailable = available;
            if (State == RunState.Playing || State == RunState.Countdown)
                FactoryAudio.Play(available ? "05A" : "N03B");
            if (!available) RequireResume();
            SyncSuspension();
        }

        internal void BeginReposition()
        {
            scaleBeforeReposition = transform.lossyScale.y;
            positionBeforeReposition = new Pose(transform.position, transform.rotation);
            SetTrackingAvailable(false);
            GetComponent<FactoryRunInterface>().SetRepositioning(true);
            foreach (var crate in crates) if (crate) HideRepositionItem(crate);
            foreach (var bomb in bombs) if (bomb) HideRepositionItem(bomb);
            foreach (var bonus in bonuses) if (bonus) HideRepositionItem(bonus);
            gameObject.SetActive(false);
        }

        private static void HideRepositionItem(Component item)
        {
            var body = item.GetComponent<Rigidbody>();
            Vector3 position = body.position;
            Quaternion rotation = body.rotation;
            item.gameObject.SetActive(false);
            item.transform.SetPositionAndRotation(position, rotation);
        }

        internal void EndReposition()
        {
            Quaternion rotation = transform.rotation * Quaternion.Inverse(positionBeforeReposition.rotation);
            float ratio = transform.lossyScale.y / scaleBeforeReposition;
            Vector3 translation = transform.position - rotation * positionBeforeReposition.position * ratio;
            Vector3 cartPosition = cart.transform.parent.TransformPoint(cart.LocalPosition);
            Quaternion cartRotation = cart.transform.parent.rotation;
            cart.transform.SetPositionAndRotation(cartPosition, cartRotation);
            foreach (var crate in crates) if (crate) crate.Reposition(rotation, translation, ratio);
            foreach (var bomb in bombs) if (bomb) bomb.Reposition(rotation, translation, ratio);
            foreach (var bonus in bonuses) if (bonus) bonus.Reposition(rotation, translation, ratio);
            gameObject.SetActive(true);
            cart.Body.position = cartPosition;
            cart.Body.rotation = cartRotation;
            Physics.SyncTransforms();
            ResumePending = true;
            GetComponent<FactoryRunInterface>().SetRepositioning(false);
        }

        internal static void RepositionItem(Rigidbody body, Quaternion rotation, Vector3 translation, float ratio, ref float gravity,
            ref Vector3 savedVelocity, ref Vector3 savedSpin)
        {

            Vector3 position = rotation * body.transform.position * ratio + translation;
            body.transform.localScale *= ratio;
            gravity *= ratio;
            Quaternion orientation = rotation * body.transform.rotation;
            body.transform.SetPositionAndRotation(position, orientation);
            body.gameObject.SetActive(true);
            body.position = position;
            body.rotation = orientation;
            savedVelocity = rotation * savedVelocity * ratio;
            savedSpin = rotation * savedSpin;
        }

        private void OnApplicationPause(bool paused)
        {
            appFocused = !paused;
            if (paused) RequireResume();
            SyncSuspension();
        }

        private void RequireResume()
        {
            if (sandboxControls || userPaused || (State != RunState.Playing && State != RunState.Countdown)) return;
            userPaused = true;
            ResumePending = true;
        }
        private void SyncSuspension()
        {
            if (IsPaused && !physicsSuspended) pauseStarted = Time.time;
            if (!IsPaused && physicsSuspended)
            {
                float delay = Time.time - pauseStarted;
                nextDrop += delay; notificationUntil += delay; lastDeliveryTime += delay; bombsAllowedAt += delay;
            }
            physicsSuspended = IsPaused;
            cart.enabled = IsPlaying;
            foreach (var crate in crates) if (crate) crate.Suspend(IsPaused);
            foreach (var bomb in bombs) if (bomb) bomb.Suspend(IsPaused);
            foreach (var bonus in bonuses) if (bonus) bonus.Suspend(IsPaused);
        }

        private void Notify(string message, float duration) { notification = message; notificationUntil = Time.time + duration; }


        private float DropGravity(bool back) =>
            gravityScale * PhaseFactor(rules ? rules.gravityFactors : Vector3.one)
            * transform.lossyScale.y * (back ? .81f : 1f);

        private bool DropBomb(float x, bool back)
        {
            Vector3 position = cart.TrackCentre(back); position.x = x; position.y = dropHeight;
            if (!DropPointClear(position)) return false;
            var bomb = Instantiate(bombPrefab, transform.TransformPoint(position), transform.rotation);
            bomb.transform.localScale = Vector3.Scale(bombPrefab.transform.localScale, transform.lossyScale);
            bomb.Launch(this, DropGravity(back));
            bombs.Add(bomb);
            FactoryAudio.Play("P05C");
            droppedBombs++;
            Notify(back ? "Бомба на дальнем пути" : "Бомба на ближнем пути", 2f);
            return true;
        }

        public void DropBonus(BonusKind kind, float x, bool back) => TryDropBonus(kind, x, back);

        private bool TryDropBonus(BonusKind kind, float x, bool back)
        {
            int index = (int)kind;
            if (!IsPlaying || bonusPrefabs == null || index < 0 || index >= bonusPrefabs.Length || !bonusPrefabs[index])
                return false;
            var p = cart.TrackCentre(back); p.x = Mathf.Clamp(x,-cart.Travel,cart.Travel); p.y = dropHeight;
            if (!DropPointClear(p)) return false;
            var prefab = bonusPrefabs[index]; var bonus = Instantiate(prefab, transform.TransformPoint(p), transform.rotation);
            bonus.transform.localScale = Vector3.Scale(prefab.transform.localScale,transform.lossyScale);
            bonus.Launch(this, kind, DropGravity(back));
            bonuses.Add(bonus);
            if (Time.time >= bombsAllowedAt)
            {
                string item = kind == BonusKind.Shield ? "Щит" :
                    kind == BonusKind.Speed ? "Ускорение" : "Замедление";
                Notify(item + (back ? " на дальнем пути" : " на ближнем пути"), 2f);
            }
            return true;
        }
        public void ApplyBonus(BonusKind kind)
        {
            if (!IsPlaying) return;
            if (kind == BonusKind.Shield) { ShieldRemaining = 4f; Notify("Щит: груз защищён",4f); }
            else { EffectRemaining = 5f; SetFallRate(kind == BonusKind.Speed ? 1.5f : .6f); Notify(kind == BonusKind.Speed ? "Ускорение времени" : "Замедление времени", 3f); }
            FactoryAudio.Play(kind == BonusKind.Shield ? "22A" : kind == BonusKind.Speed ? "20A" : "21A");
            Debug.Log("Bonus collected: " + kind);
        }
        private void SetFallRate(float value)
        {
            float ratio = value / FallRate;
            FallRate = value;
            foreach (var crate in crates) if (crate) crate.ScaleVelocity(ratio);
            foreach (var bomb in bombs) if (bomb) bomb.ScaleVelocity(ratio);
            foreach (var bonus in bonuses) if (bonus) bonus.ScaleVelocity(ratio);
        }
        public void Explode(Vector3 position)
        {
            if (!IsPlaying) return;
            if (ShieldActive) { FactoryAudio.Play("N14A"); Notify("Щит поглотил взрыв", 2f); return; }
#if UNITY_ANDROID && !UNITY_EDITOR
            if (FactoryInterface.Haptics) Handheld.Vibrate();
#endif
            UpdateStack();
            FactoryAudio.Play("P06A", .72f);
            if (heldCrates.Count > 0) FactoryAudio.Play("P07B", .35f);
            foreach (var crate in heldCrates)
            {
                if (!crate) continue;
                Vector3 local = transform.InverseTransformPoint(crate.Position);

                Vector3 direction = new Vector3(local.x >= 0 ? 1f : -1f, .4f, local.z >= 0 ? 1.3f : -1.3f).normalized;
                crate.Scatter(transform.TransformDirection(direction) * (.7f * transform.lossyScale.x));
            }
            transferringCrates.Clear();
            Notify("Взрыв! Груз разлетелся.\nУже собранные очки сохранены", 3f);
            UpdateStack();
        }


        private void MoveHeldCargo(Vector3 delta, bool changingTrack)
        {
            if (!IsPlaying || crates.Count == 0) return;
            UpdateStack();
            if (changingTrack) transferringCrates.UnionWith(heldCrates);
            foreach (var crate in heldCrates)
            {
                if (changingTrack) crate.Carry(delta);
                else
                {
                    crate.FollowCart(delta);
                    crate.ReleaseCarry();
                }
            }
            if (!changingTrack) transferringCrates.Clear();
        }

        private void UpdateStack()
        {
            heldCrates.Clear();
            StackValue = 0;
            foreach (var crate in transferringCrates)
                if (heldCrates.Add(crate)) StackValue += crate.Value;
            int previousCount;
            do
            {
                previousCount = heldCrates.Count;
                foreach (FallingCrate crate in crates)
                {
                    if (crate.IsSupportedBy(cart.Body, heldCrates) && heldCrates.Add(crate))
                        StackValue += crate.Value;
                }
            } while (heldCrates.Count > previousCount);

            Multiplier = 1f;
            foreach (MultiplierTier tier in multiplierTiers)
            {
                if (StackCount >= tier.minimumCrates)
                    Multiplier = Mathf.Max(Multiplier, tier.multiplier);
            }
        }

        public void Assemble()
        {
            if (!IsPlaying) return;
            UpdateStack();
            if (StackCount == 0)
                return;

            FactoryAudio.Play("P04C");
            LastDelivery = DeliveryValue;
            lastDeliveryTime = Time.time;
            Score += LastDelivery;
            bankedCrates += StackCount;
            collectedInTutorial = true;
            for (int i = crates.Count - 1; i >= 0; i--)
            {
                if (heldCrates.Contains(crates[i]))
                    RemoveCrateAt(i);
            }

            UpdateStack();
        }

        public void DropOverCart()
        {
            if (!sandboxControls || !IsPractice || !IsPlaying)
                return;

            Drop(cart.LocalPosition.x, cart.BackTrackSelected, cart.LocalPosition.y + 0.12f);
        }

        public void ToggleAutoDrop()
        {
            if (!sandboxControls || !IsPractice)
                return;

            AutoDrop = !AutoDrop;
            nextDrop = Time.time + spawnInterval;
        }

        public void ResetRun()
        {
            if (sandboxControls) StartPractice();
            else { ClearRun(); State = RunState.Ready; }
        }

        private void ClearRun()
        {
            lastAudioSecond = -1;
            lastAudioMultiplier = 1f;
            EffectRemaining = ShieldRemaining = 0; FallRate = 1f;
            userPaused = false;
            ResumePending = false;
            NewRecord = false;
            physicsSuspended = IsPaused;
            ClearCargo();
            UpdateStack();
            cart.ResetCart();
            Score = 0;
            LastDelivery = 0;
            Remaining = Duration;
            bankedCrates = totalDrops = MissedCrates = droppedBombs = unbankedValue = RemainingCrates = 0;
            nextBonusDrop = 7;
            nextBombDrop = int.MaxValue;
            bombsAllowedAt = 0f;
            lastPhase = 1;
            notificationUntil = 0;
            movedInTutorial = switchedInTutorial = collectedInTutorial = false;
            nextDrop = Time.time + spawnInterval;
        }

        private void ClearCargo()
        {
            for (int i = crates.Count - 1; i >= 0; i--)
                RemoveCrateAt(i);
            foreach (var bomb in bombs) if (bomb) { bomb.gameObject.SetActive(false); Destroy(bomb.gameObject); }
            bombs.Clear();
            foreach (var bonus in bonuses) if (bonus) { bonus.gameObject.SetActive(false); Destroy(bonus.gameObject); } bonuses.Clear();
        }

        private bool Drop(float x, bool back, float startingHeight)
        {
            Vector3 point = cart.TrackCentre(back);
            point.x = x;
            point.y = startingHeight;
            FallingCrate selectedPrefab = cratePrefab;
            if (crateVariants != null && crateVariants.Length > 0)
            {
                var candidate = crateVariants[Random.Range(0, crateVariants.Length)];
                if (candidate) selectedPrefab = candidate;
            }
            if (!DropPointClear(point)) return false;
            FallingCrate newCrate = Instantiate(selectedPrefab, transform.TransformPoint(point), transform.rotation);

            newCrate.transform.localScale = Vector3.Scale(selectedPrefab.transform.localScale, transform.lossyScale);
            newCrate.Launch(back, DropGravity(back), crateValue, this);
            crates.Add(newCrate);
            FactoryAudio.Play("P02A", .24f);
            return true;
        }

        private bool DropPointClear(Vector3 point)
        {

            Vector3 halfSize = Vector3.Scale(new Vector3(.035f, .034f, .030f), transform.lossyScale);
            return !Physics.CheckBox(transform.TransformPoint(point), halfSize, transform.rotation,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
        }

        internal void PlayCargoContact(FallingCrate crate, bool stacked)
        {
            bool alternate = (cargoSoundVariant++ & 1) != 0;
            bool heavy = crate.Size.x * crate.Size.z > .003f;
            string id = stacked ? (alternate ? "12B" : "12A")
                : heavy ? (alternate ? "11B" : "11A") : (alternate ? "10B" : "10A");
            FactoryAudio.Play(id, stacked ? .32f : .48f);
        }

        private void RemoveCrateAt(int index)
        {
            FallingCrate crate = crates[index];
            crates.RemoveAt(index);
            if (!crate)
                return;

            transferringCrates.Remove(crate);
            crate.gameObject.SetActive(false);
            Destroy(crate.gameObject);
        }

        private void OnDestroy()
        {
            if (cart) cart.MoveCargo -= MoveHeldCargo;
            if (hud)
                Destroy(hud.gameObject);

            foreach (FallingCrate crate in crates)
            {
                if (crate)
                    Destroy(crate.gameObject);
            }
            foreach (var bomb in bombs) if (bomb) Destroy(bomb.gameObject);
            foreach (var bonus in bonuses) if (bonus) Destroy(bonus.gameObject);
        }

        private void OnDrawGizmosSelected()
        {
            if (!cart)
                return;

            DrawTrack(false, Color.yellow);
            DrawTrack(true, Color.cyan);
        }

        private void DrawTrack(bool back, Color color)
        {
            Vector3 point = cart.TrackCentre(back);
            Vector3 left = point + Vector3.left * cart.Travel;
            Vector3 right = point + Vector3.right * cart.Travel;
            Vector3 height = Vector3.up * (dropHeight - point.y);
            Gizmos.color = color;
            Gizmos.DrawLine(transform.TransformPoint(left), transform.TransformPoint(right));
            Gizmos.DrawLine(transform.TransformPoint(left + height), transform.TransformPoint(right + height));
            Gizmos.DrawLine(transform.TransformPoint(left), transform.TransformPoint(left + height));
            Gizmos.DrawLine(transform.TransformPoint(right), transform.TransformPoint(right + height));
        }
    }
}
