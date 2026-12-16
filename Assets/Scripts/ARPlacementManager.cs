using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ScrapFactory
{
    public sealed class ARPlacementManager : MonoBehaviour
    {
        [SerializeField] private Camera arCamera;
        [SerializeField] private ARPlaneManager planeManager;
        [SerializeField] private ARRaycastManager raycastManager;
        [SerializeField] private ARAnchorManager anchorManager;
        [SerializeField] private Transform placementMarker;
        [SerializeField] private GameObject factoryPrefab;
        [SerializeField] private Text placementHint;
        [Tooltip("Uniform tabletop scale. 0.32 gives a base about 25 cm wide.")]
        [SerializeField, Range(MinScale, MaxScale)] private float factoryScale = 0.32f;
        private const float MinScale = .20f, MaxScale = 1.20f, ScaleStep = .04f;
        private const string ScalePreference = "Factory.AR.Scale";
        private float PlacementScale => Mathf.Clamp(Mathf.Round(factoryScale * 100f) / 100f, MinScale, MaxScale);

        private readonly List<ARRaycastHit> hits = new();
        private static readonly float[] PlacementRayHeights = { .37f, .40f, .35f, .43f, .32f, .45f, .49f, .55f, .60f };
        private static readonly Vector2[] SidePlacementRays =
        {
            new(.35f, .43f), new(.65f, .43f), new(.35f, .50f), new(.65f, .50f),
            new(.35f, .58f), new(.65f, .58f)
        };
        private const float PlacementRefreshInterval = .075f;
        private const float AnchorTimeout = 8f;
        private const float FramingGracePeriod = .65f;
        private bool isPlacing;
        private int anchorRequest;
        private float anchorDeadline, nextPlacementRefresh, lastFactoryVisible;
        private bool hasPlaced;
        private bool MovingRun => activeFactory && !hasPlaced;
        private bool anchorFailed;
        private FactoryGame activeFactory;
        private ARAnchor activeAnchor;
        private ARSession session;
        private ARCameraManager cameraManager;
        private FactoryEntryInterface ui;
        private bool scanning;
        private bool practice;
        private bool helpOpen;
#if UNITY_ANDROID && !UNITY_EDITOR
        private bool cameraSettingsOpened;
#endif
        private float scanningBegan;
        private Transform preview;
        private float pinchStartDistance;
        private float scaleBeforeMove;
        private float pinchStartScale;
        private int pinchFirstId, pinchSecondId;

        private void Awake()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Screen.orientation = ScreenOrientation.Portrait;
#endif
            factoryScale = Mathf.Clamp(PlayerPrefs.GetFloat(ScalePreference, factoryScale), MinScale, MaxScale);
            session = FindFirstObjectByType<ARSession>();
            cameraManager = arCamera.GetComponent<ARCameraManager>();
            ui = new FactoryEntryInterface();
            gameObject.AddComponent<FactoryAccessibility>();
            placementHint.transform.parent.gameObject.SetActive(false);
            FactoryInterface.ApplySound();
            ShowMenu();
        }

        private void OnDestroy() => ui?.Dispose();
        private void OnDisable() => EndPinch();

        private void UpdatePinch()
        {
            TouchControl first = null, second = null;
            var touchscreen = Touchscreen.current;
            if (touchscreen != null)
                foreach (var touch in touchscreen.touches)
                {
                    if (!touch.press.isPressed) continue;
                    if (first == null) first = touch;
                    else if (second == null) second = touch;
                    else { EndPinch(); return; }
                }

            if (second == null) { EndPinch(); return; }
            Vector2 a = first.position.ReadValue(), b = second.position.ReadValue();
            float distance = Vector2.Distance(a, b);
            int firstId = first.touchId.ReadValue(), secondId = second.touchId.ReadValue();
            if (pinchStartDistance > 0 && pinchFirstId == firstId && pinchSecondId == secondId)
            {
                factoryScale = Mathf.Clamp(pinchStartScale * distance / pinchStartDistance, MinScale, MaxScale);
                return;
            }

            EndPinch();
            if (distance < 8f || !ui.CanStartPinch(a) || !ui.CanStartPinch(b)) return;
            pinchStartDistance = distance;
            pinchStartScale = factoryScale;
            pinchFirstId = firstId;
            pinchSecondId = secondId;
        }

        private void EndPinch()
        {
            if (pinchStartDistance == 0) return;
            pinchStartDistance = 0;
            SaveScale();
        }

        private void EnableAR(bool value)
        {
            if (session) session.enabled = value;
            if (cameraManager) cameraManager.enabled = value;
            planeManager.enabled = value;
            raycastManager.enabled = value;
            anchorManager.enabled = value;
        }

        private void ShowMenu()
        {
            CancelAnchorRequest();
            ClearPlacement();
            scanning = helpOpen = false;
            EnableAR(false);
            ui.Main(() => Play(false), () => Play(true));
        }

        private void Play(bool train)
        {
            practice = train;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera))
            {
                ui.Dialog("Фабрика на твоём столе", "Разреши доступ к камере, чтобы найти поверхность и поставить фабрику.",
                    "ПРОДОЛЖИТЬ", RequestCamera, ShowMenu);
                return;
            }
#endif
            StartScanning();
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void RequestCamera()
        {
            var callbacks = new UnityEngine.Android.PermissionCallbacks();
            callbacks.PermissionGranted += _ => { if (this) StartScanning(); };
            callbacks.PermissionDenied += _ => { if (this) ShowCameraDenied(); };
            UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Camera, callbacks);
        }

        private void ShowCameraDenied()
        {
            if (UnityEngine.Android.Permission.ShouldShowRequestPermissionRationale(UnityEngine.Android.Permission.Camera))
                ui.Dialog("Камера выключена", "Камера нужна для поиска поверхности. Можно повторить запрос или открыть настройки.",
                    "ПОВТОРИТЬ ЗАПРОС", RequestCamera, ShowMenu, "Открыть настройки", OpenCameraSettings);
            else
                ui.Dialog("Камера выключена", "Разреши доступ к камере в настройках телефона и вернись в игру.",
                    "ОТКРЫТЬ НАСТРОЙКИ", OpenCameraSettings, ShowMenu);
        }

        private void OpenCameraSettings()
        {
            using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
            using var uriClass = new AndroidJavaClass("android.net.Uri");
            using var uri = uriClass.CallStatic<AndroidJavaObject>("parse", "package:" + Application.identifier);
            using var intent = new AndroidJavaObject("android.content.Intent", "android.settings.APPLICATION_DETAILS_SETTINGS", uri);
            cameraSettingsOpened = true;
            activity.Call("startActivity", intent);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused || !cameraSettingsOpened) return;
            cameraSettingsOpened = false;
            if (UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera)) StartScanning();
            else ShowCameraDenied();
        }
#endif

        private void StartScanning()
        {
            scanning = true;
            helpOpen = false;
            scanningBegan = Time.unscaledTime;
            nextPlacementRefresh = 0f;
            EnableAR(true);
        }

        private void ShowHelp()
        {
            helpOpen = true;
            SetPreview(false, default);
            ui.Dialog("Помощь с размещением", "Найди свободный участок стола. Включи свет, если в комнате темно. Плавно подвигай телефоном, затем отодвинь его так, чтобы фабрика целиком вошла в кадр.",
                "ПРОДОЛЖИТЬ ПОИСК", StartScanning, BackFromPlacement);
        }

        private void Update()
        {
            if (!hasPlaced && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                ui.Back();
                return;
            }
            if (hasPlaced && activeFactory)
                UpdateFactoryTracking();
            if (isPlacing && Time.unscaledTime >= anchorDeadline)
            {
                CancelAnchorRequest();
                anchorFailed = true;
            }
            if (!scanning || helpOpen || hasPlaced || isPlacing || ARSession.state != ARSessionState.SessionTracking)
                EndPinch();
            if (!scanning || helpOpen || hasPlaced || isPlacing) return;
            if (ARSession.state == ARSessionState.SessionTracking) UpdatePinch();

            if (ARSession.state != ARSessionState.SessionTracking)
            {
                SetPreview(false, default);
                if (ARSession.state == ARSessionState.Unsupported)
                    Status("unsupported", "AR недоступна", "На этом устройстве не удалось запустить AR.", "В ГЛАВНОЕ МЕНЮ", ShowMenu);
                else if (ARSession.state == ARSessionState.NeedsInstall || ARSession.state == ARSessionState.Installing)
                    Status("install", "Подготовим AR", "Установи или обнови сервис дополненной реальности.", "ПРОВЕРИТЬ СНОВА", RestartAR);
                else if (session && session.subsystem != null &&
                    session.subsystem.notTrackingReason == NotTrackingReason.InsufficientLight)
                    Status("light", "Нужно больше света", "Наведи камеру на хорошо освещённый стол.", "ПРОДОЛЖАЕМ ПОИСК…");
                else if (Time.unscaledTime - scanningBegan > 12)
                    Status("camera", "Камера недоступна", "Не удалось начать отслеживание. Проверь камеру и попробуй снова.", "ПОВТОРИТЬ", RestartAR);
                else
                    Status("initializing", "Запускаем AR", "Подготавливаем камеру и поиск поверхностей.", "ПОДГОТОВКА…");
                return;
            }

            if (Time.unscaledTime < nextPlacementRefresh) return;
            nextPlacementRefresh = Time.unscaledTime + PlacementRefreshInterval;
            if (!FindPlacementCandidate(out Pose pose, out bool fits, out bool fitsOnSurface))
            {
                SetPreview(false, default);
                Status("search", "Найди поверхность", "Наведи камеру на стол и плавно подвигай телефоном.", "ИДЁТ ПОИСК…");
                return;
            }
            SetPreview(fits || pinchStartDistance > 0, pose);
            if (!fits)
            {
                if (!fitsOnSurface)
                    Status("surface", "Нужно больше места", "Наведи камеру ближе к центру поверхности или уменьши фабрику.", "МАЛО МЕСТА");
                else
                    Status("framing", "Чуть дальше от стола", "Сведи два пальца или отодвинь телефон.", "НЕ ВХОДИТ В КАДР");
                return;
            }
            if (anchorFailed)
                Status("failed", "Не удалось закрепить", "Проверь место на столе и попробуй ещё раз.", "ПОПРОБОВАТЬ ЕЩЁ", ConfirmPlacement);
            else
                Status("preview", "Поверхность найдена", MovingRun ? "Смена продолжится после установки." :
                    "Разведи или сведи два пальца, чтобы изменить размер.", "ПОСТАВИТЬ ЗДЕСЬ", ConfirmPlacement);
        }

        private void UpdateFactoryTracking()
        {
            bool tracking = ARSession.state == ARSessionState.SessionTracking
                && activeAnchor && activeAnchor.trackingState == TrackingState.Tracking;
            bool visible = false;
            if (tracking)
            {
                Vector3 centre = activeFactory.transform.TransformPoint(new Vector3(0, .28f, 0));
                Vector3 viewport = arCamera.WorldToViewportPoint(centre);
                visible = viewport.z > 0f && viewport.x >= .04f && viewport.x <= .96f
                    && viewport.y >= .04f && viewport.y <= .96f;
                if (visible) lastFactoryVisible = Time.unscaledTime;
            }
            bool grace = activeFactory.CanResume && Time.unscaledTime - lastFactoryVisible < FramingGracePeriod;
            activeFactory.SetTrackingAvailable(tracking && (visible || grace));
        }

        private void RestartAR()
        {
            EnableAR(false);
            StartScanning();
        }

        private void Status(string key, string title, string detail, string caption, System.Action action = null) =>
            ui.Placement(key, title, detail, caption, action, BackFromPlacement, ShowHelp, PlacementScale,
                PlacementScale > MinScale + .001f ? () => ChangeScale(-ScaleStep) : null,
                PlacementScale < MaxScale - .001f ? () => ChangeScale(ScaleStep) : null);

        private void ChangeScale(float delta)
        {
            if (isPlacing || hasPlaced || !scanning) return;
            factoryScale = Mathf.Clamp(PlacementScale + delta, MinScale, MaxScale);
            SaveScale();
        }

        private void SaveScale(bool commitMove = false)
        {
            if (MovingRun && !commitMove) return;
            PlayerPrefs.SetFloat(ScalePreference, PlacementScale);
            PlayerPrefs.Save();
        }

        private void ConfirmPlacement()
        {
            if (pinchStartDistance == 0 && !hasPlaced && !isPlacing && scanning && ARSession.state == ARSessionState.SessionTracking &&
                FindPlacementCandidate(out Pose pose, out bool fits, out _) && fits)
                PlaceFactory(pose);
        }


        private bool TryGetPlacementPose(out Pose pose)
        {
            var ray = arCamera.ViewportPointToRay(new Vector2(.5f, .36f));
            if (raycastManager.Raycast(ray, hits, TrackableType.PlaneWithinPolygon))
                foreach (ARRaycastHit hit in hits)
                    if (GetPlacementPlane(hit))
                    {
                        pose = new Pose(hit.pose.position, PlacementRotation());
                        return true;
                    }
            pose = default;
            return false;
        }

        private ARPlane GetPlacementPlane(ARRaycastHit hit)
        {
            var plane = planeManager.GetPlane(hit.trackableId);
            return plane && plane.alignment == PlaneAlignment.HorizontalUp
                && plane.trackingState == TrackingState.Tracking && !plane.subsumedBy ? plane : null;
        }

        private Quaternion PlacementRotation()
        {
            Vector3 forward = Vector3.ProjectOnPlane(arCamera.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.001f)
                forward = Vector3.ProjectOnPlane(arCamera.transform.up, Vector3.up);
            return Quaternion.LookRotation(forward, Vector3.up);
        }

        private bool FindPlacementCandidate(out Pose pose, out bool fits, out bool fitsOnSurface)
        {
            bool foundSurface = false;
            bool supported = false;
            Pose best = default;
            Quaternion rotation = PlacementRotation();
            bool CheckRay(Vector2 viewport)
            {
                var ray = arCamera.ViewportPointToRay(viewport);
                if (!raycastManager.Raycast(ray, hits, TrackableType.PlaneWithinPolygon))
                    return false;
                foreach (ARRaycastHit hit in hits)
                {
                    var plane = GetPlacementPlane(hit);
                    if (!plane) continue;
                    var candidate = new Pose(hit.pose.position, rotation);
                    if (!foundSurface) best = candidate;
                    foundSurface = true;
                    if (!FitsOnSurface(candidate, plane)) continue;
                    if (!supported) best = candidate;
                    supported = true;
                    if (!FitsOnScreen(candidate)) continue;
                    best = candidate;
                    return true;
                }
                return false;
            }

            fits = false;
            foreach (float height in PlacementRayHeights)
                if (fits = CheckRay(new Vector2(.5f, height))) break;
            if (!fits)
                foreach (Vector2 viewport in SidePlacementRays)
                    if (fits = CheckRay(viewport)) break;
            pose = best;
            fitsOnSurface = supported;
            return foundSurface;
        }

        private bool FitsOnSurface(Pose pose, ARPlane plane)
        {
            var boundary = plane.boundary;
            if (boundary.Length < 3) return false;
            Vector3 scale = factoryPrefab.transform.localScale * PlacementScale;
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                Vector3 corner = Vector3.Scale(new Vector3(x * .41f, 0, z * .39f), scale);
                Vector3 local = plane.transform.InverseTransformPoint(pose.position + pose.rotation * corner);
                if (!ContainsPlanePoint(boundary, new Vector2(local.x, local.z))) return false;
            }
            return true;
        }

        internal static bool ContainsPlanePoint(Unity.Collections.NativeArray<Vector2> boundary, Vector2 point)
        {
            bool inside = false;
            for (int i = 0, j = boundary.Length - 1; i < boundary.Length; j = i++)
            {
                Vector2 a = boundary[i], b = boundary[j];
                if ((a.y > point.y) != (b.y > point.y) &&
                    point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        private bool FitsOnScreen(Pose pose)
        {
            Rect safeArea = Screen.safeArea;
            float minimumY = Mathf.Max(.245f,
                (safeArea.yMin + safeArea.height * FactoryEntryInterface.PlacementCardTop) / Screen.height + .015f);
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
            for (int y = 0; y <= 1; y++)
            {
                Vector3 corner = pose.position + pose.rotation * (new Vector3(x * 0.41f, y * 0.63f, z * 0.39f) * PlacementScale);
                Vector3 viewport = arCamera.WorldToViewportPoint(corner);
                if (viewport.z <= 0f || viewport.x < 0.06f || viewport.x > 0.94f || viewport.y < minimumY || viewport.y > 0.90f)
                    return false;
            }
            return true;
        }

        private async void PlaceFactory(Pose pose)
        {
            int request = ++anchorRequest;
            anchorDeadline = Time.unscaledTime + AnchorTimeout;
            isPlacing = true;
            SetPreview(false, default);
            Status("anchoring", "Закрепляем фабрику", "Подержи телефон спокойно пару секунд.", "ЗАКРЕПЛЕНИЕ…");
            try
            {
                var result = await anchorManager.TryAddAnchorAsync(pose);
                if (!this || request != anchorRequest)
                {
                    if (result.value) Destroy(result.value.gameObject);
                    return;
                }

                anchorFailed = !result.status.IsSuccess() || result.value == null;
                if (anchorFailed)
                    return;

                if (MovingRun)
                {
                    var previousAnchor = activeAnchor;
                    activeFactory.transform.SetParent(result.value.transform, false);
                    activeFactory.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    activeAnchor = result.value;
                    activeFactory.transform.localScale = factoryPrefab.transform.localScale * PlacementScale;
                    activeFactory.EndReposition();
                    SaveScale(true);
                    if (previousAnchor) Destroy(previousAnchor.gameObject);
                }
                else
                {
                    GameObject factory = Instantiate(factoryPrefab, result.value.transform, false);
                    factory.transform.localScale *= PlacementScale;
                    activeAnchor = result.value;
                    activeFactory = factory.GetComponent<FactoryGame>();
                    activeFactory.RepositionRequested += ResetPlacement;
                    activeFactory.MenuRequested += ShowMenu;
                    if (practice) activeFactory.StartInTraining = true;
                }
                CompletePlacement();
                FactoryAudio.Play("N02B");
            }
            catch (System.Exception exception)
            {
                if (this && request == anchorRequest)
                {
                    anchorFailed = true;
                    Debug.LogWarning($"AR placement failed: {exception.Message}");
                }
            }
            finally
            {
                if (this && request == anchorRequest) isPlacing = false;
            }
        }

        private void CancelAnchorRequest()
        {
            if (!isPlacing) return;
            anchorRequest++;
            isPlacing = false;
            nextPlacementRefresh = 0f;
        }

        private void ResetPlacement()
        {
            if (activeFactory && (activeFactory.State == FactoryGame.RunState.Playing ||
                activeFactory.State == FactoryGame.RunState.Countdown))
            {
                scaleBeforeMove = PlacementScale;
                activeFactory.BeginReposition();
                activeFactory.transform.SetParent(null, true);
                hasPlaced = false;
                anchorFailed = false;
            }
            else
                ClearPlacement();
            StartScanning();
        }

        private void BackFromPlacement()
        {
            if (!MovingRun)
            {
                ShowMenu();
                return;
            }
            CancelAnchorRequest();
            if (!activeAnchor)
            {
                helpOpen = true;
                SetPreview(false, default);
                ui.Dialog("Прежнее место потеряно", "Чтобы продолжить смену, поставь фабрику на новую поверхность.",
                    "ПРОДОЛЖИТЬ ПОИСК", StartScanning, StartScanning);
                return;
            }
            EndPinch();
            factoryScale = scaleBeforeMove;
            activeFactory.transform.SetParent(activeAnchor.transform, false);
            activeFactory.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            activeFactory.EndReposition();
            CompletePlacement();
        }

        private void CompletePlacement()
        {
            lastFactoryVisible = Time.unscaledTime;
            hasPlaced = true;
            SetPreview(false, default);
            ui.Hide();
            raycastManager.enabled = false;
            planeManager.enabled = false;
            UpdateFactoryTracking();
        }

        private void ClearPlacement()
        {
            if (activeFactory)
            {
                activeFactory.gameObject.SetActive(false);
                Destroy(activeFactory.gameObject);
            }
            if (activeAnchor) Destroy(activeAnchor.gameObject);
            activeFactory = null; activeAnchor = null;
            hasPlaced = false; anchorFailed = false;
            SetPreview(false, default);
        }

        private void SetPreview(bool visible, Pose pose)
        {
            placementMarker.gameObject.SetActive(visible);
            if (!visible)
            {
                if (preview) preview.gameObject.SetActive(false);
                return;
            }
            if (!preview)
            {
                preview = new GameObject("Factory placement preview").transform;
                preview.SetParent(transform, false);
                CopyPreviewMeshes(factoryPrefab.transform, preview);
            }
            placementMarker.SetPositionAndRotation(pose.position, pose.rotation);
            preview.localScale = factoryPrefab.transform.localScale * PlacementScale;
            preview.SetPositionAndRotation(pose.position, pose.rotation);
            preview.gameObject.SetActive(true);
        }

        private static void CopyPreviewMeshes(Transform source, Transform target)
        {
            if (source.TryGetComponent(out MeshFilter filter) && source.TryGetComponent(out MeshRenderer renderer) &&
                renderer.enabled && filter.sharedMesh)
            {
                target.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                target.gameObject.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            }
            foreach (Transform child in source)
            {
                if (!child.gameObject.activeSelf) continue;
                var copy = new GameObject(child.name).transform;
                copy.SetParent(target, false);
                copy.SetLocalPositionAndRotation(child.localPosition, child.localRotation);
                copy.localScale = child.localScale;
                CopyPreviewMeshes(child, copy);
            }
        }
    }
}
