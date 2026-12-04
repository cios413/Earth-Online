using System.Collections;
using EarthOL.Account;
using EarthOL.BodyThrow;
using EarthOL.Combat;
using EarthOL.Profile;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SpatialTracking;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Management;

namespace EarthOL.ARCore
{
    /// <summary>Person tracking, invisible body depth, throwing and camera deformation share one AR session.</summary>
    [DisallowMultipleComponent]
    public sealed class ARCoreMainSceneBootstrap : MonoBehaviour
    {
        public const string SceneName = "ARCoreMainScene";
        public const string DeformSceneName = SceneName;
        [Header("Person detection / tracking")]
        [SerializeField, Range(1f, 15f)] float personDetectionFps = 5f;
        [SerializeField, Range(5f, 30f)] float personFlowFps = 15f;
        [SerializeField, Range(.3f, 3f)] float personLostSeconds = 1f;
        [SerializeField, Range(2f, 120f)] float personReidentificationSeconds = 60f;
        [SerializeField] bool startPersonDetection = true;
        [Header("Account")]
        [SerializeField] bool enableAccountSystem = true;
        public Camera ARCamera { get; private set; }
        public PersonDeformationSurface PersonDeformer { get; private set; }
        public PersonTrackingManager PersonTracking { get; private set; }
        public PoseDetectionManager DetectionManager { get; private set; }
        public Cartoon2DCanvas CartoonCanvas { get; private set; }
        public PersonDistanceEstimator DistanceEstimator { get; private set; }
        public PersonClickController ClickController { get; private set; }
        public PersonShowcaseController ShowcaseController { get; private set; }
        public Person3DThrowController ThrowController { get; private set; }
        // Legacy editor-only API surface; the four active modes use ThrowController and PersonTracking.
        public BodyPoseTracker PoseTracker { get; private set; }
        public BodyProjectileSpawner Spawner { get; private set; }
        public GameMode CurrentMode { get; private set; }
        public AppMode SelectedAppMode { get; private set; }
        public bool SessionActive { get; private set; }
        public bool EntryRequested => m_EntryRequested;
        public bool IsInitializing { get; private set; }
        public bool RuntimeReady { get; private set; }
        public int SessionVersion { get; private set; }
        public PersonCombatController CombatController { get; private set; }
        public CombatRemainsController CombatRemains { get; private set; }
        public ShowcaseWorldPlacementController FreeShowcasePlacement { get; private set; }
        public FreeModeWheel FreeWheel { get; private set; }
        public GameScreenshotStore ScreenshotStore { get; private set; }
        public ProfileCenterController ProfileCenter { get; private set; }
        bool m_EntryRequested;
        ARCoreModeOverlay m_Overlay;
        ARSession m_Session;
        XRGeneralSettings m_XRSettings;
        bool m_StartedXR;

        private IEnumerator Start()
        {
            if (Application.isPlaying && enableAccountSystem)
            {
                var account = EarthOL.Account.AccountUIController.Create(() => SessionActive, ReturnToSelection);
                var ready = account.WaitUntilReadyAsync();
                while (!ready.IsCompleted) yield return null;
                if (ready.IsFaulted || ready.IsCanceled)
                {
                    Debug.LogException(ready.Exception);
                    yield break;
                }
            }
            m_Overlay = new GameObject("ARCore Mode Overlay").AddComponent<ARCoreModeOverlay>();
            m_Overlay.Configure(this);
            // 提前创建个人中心，让模式选择页的「个人主页」按钮可用（战斗/截图依赖稍后重新注入）
            ProfileCenter = CreateUi<ProfileCenterController>("UIPrefabs/ProfileCenter", "Profile Center");
            ProfileCenter.Configure(PlayerDataService.Instance, AuthenticationManager.Instance, null, null, null);
            ProfileCenter.Bind();
            while (!m_EntryRequested) yield return null;
            IsInitializing = true;
            BuildSharedRuntime();
            yield return InitializeXR();
            RuntimeReady = true;
            IsInitializing = false;
            BeginSession();
        }

        // One set of components for both application modes. The startup menu creates no detector.
        void BuildSharedRuntime()
        {
            BuildARCamera();
            BuildPersonSystems();
            PersonDeformer = gameObject.AddComponent<PersonDeformationSurface>();
            PersonDeformer.Configure(ARCamera, PersonTracking, DistanceEstimator, DetectionManager);
            var swipeDeform = gameObject.AddComponent<SwipeDeformController>();
            swipeDeform.Configure(PersonDeformer);
            ShowcaseController.SetDeformationSource(PersonDeformer);
            ShowcaseController.CollectionChanged += OnShowcaseCollectionChanged;
            PersonDeformer.enabled = false;
            CombatController = gameObject.AddComponent<PersonCombatController>();
            CombatController.Configure(ARCamera, PersonTracking, PersonDeformer, ThrowController, swipeDeform);
            CombatRemains = gameObject.AddComponent<CombatRemainsController>();
            CombatRemains.Configure(ARCamera, PersonTracking, DetectionManager, DistanceEstimator, ShowcaseController, CartoonCanvas);
            FreeShowcasePlacement = gameObject.AddComponent<ShowcaseWorldPlacementController>();
            FreeShowcasePlacement.Configure(ARCamera, PersonTracking, DetectionManager, DistanceEstimator, ShowcaseController);
            m_Overlay.WireSettlement();
            CartoonCanvas.PersonStickerDisplayed += OnPersonStickerDisplayed;
            CartoonCanvas.Cleared += () => { if (CombatRemains != null) CombatRemains.ClearGravestones(); };
            CombatController.Defeated += OnPersonDefeated;
            CombatController.RoundRestarted += OnRoundRestarted;
            CombatController.ContinueOtherPersons += OnContinueOtherPersons;
            FreeWheel = gameObject.AddComponent<FreeModeWheel>();
            FreeWheel.Configure(this);
            ThrowController.InteractionConfirmed += OnPersonImpact;
            ScreenshotStore = gameObject.AddComponent<GameScreenshotStore>();
            var combatSnapshots = GetComponent<EarthOL.Combat.CombatSnapshotCapture>();
            if (combatSnapshots != null) combatSnapshots.GameScreenshots = ScreenshotStore;
            var preview = CreateUi<ScreenshotPreviewController>("UIPrefabs/ScreenshotPreview", "Screenshot Preview");
            preview.Configure(ScreenshotStore);
            preview.Bind();

            ProfileCenter.Configure(PlayerDataService.Instance, AuthenticationManager.Instance,
                CombatController, ScreenshotStore, preview);
            var light = new GameObject("ARCore Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
        }

        /// <summary>优先从可编辑预制体实例化 UI；预制体缺失时回退为代码构建（Bind 内部会兜底 BuildUi）。</summary>
        static T CreateUi<T>(string prefabResourcePath, string fallbackName) where T : Component
        {
            var prefab = Resources.Load<GameObject>(prefabResourcePath);
            return prefab != null
                ? Instantiate(prefab).GetComponent<T>()
                : new GameObject(fallbackName).AddComponent<T>();
        }

        public void EnterApp(AppMode mode)
        {
            if (SessionActive || IsInitializing || m_EntryRequested && !RuntimeReady) return;
            SelectedAppMode = mode;
            m_EntryRequested = true;
            if (RuntimeReady) BeginSession();
        }

        void BeginSession()
        {
            SessionVersion++;
            SessionActive = true;
            CombatController.BeginSession(SelectedAppMode == AppMode.Combat, SessionVersion);
            CombatRemains.BeginSession(SelectedAppMode == AppMode.Combat, SessionVersion);
            FreeShowcasePlacement.BeginSession(SelectedAppMode == AppMode.Free, SessionVersion);
            if (SelectedAppMode == AppMode.Combat) ThrowController.SelectProjectile(0);
            CartoonCanvas.DrawPersonMarkers = false;
            CartoonCanvas.SetGravestoneControlsVisible(SelectedAppMode == AppMode.Combat);
            m_Overlay.SelectFeature(GameMode.Deform);
            FreeWheel.SetExpanded(false);
            ShowcaseController.SetInteractionEnabled(SelectedAppMode == AppMode.Combat || CurrentMode == GameMode.Showcase);
            ThrowController.SyncShowcaseEntries(ShowcaseController.Entries);
            if (startPersonDetection) DetectionManager.StartDetectionScheduled();
        }

        public void ReturnToSelection()
        {
            if (!RuntimeReady || IsInitializing) return;
            SessionActive = false;
            m_EntryRequested = false;
            CartoonCanvas?.SetGravestoneControlsVisible(false);
            CartoonCanvas?.ClearGravestones();
            SessionVersion++;
            DetectionManager.StopDetection();
            PersonTracking.ClearPeople();
            CombatController.EndSession();
            CombatRemains.Clear();
            FreeShowcasePlacement.Clear();
            ClickController.enabled = false;
            ShowcaseController.SetInteractionEnabled(false);
            ThrowController.SetInteractionEnabled(false);
            PersonDeformer.enabled = false;
        }

        private void BuildARCamera()
        {
            var sessionObject = new GameObject("AR Session");
            m_Session = sessionObject.AddComponent<ARSession>();
            sessionObject.AddComponent<ARInputManager>();
            var originObject = new GameObject("XR Origin (ARCore)");
            var origin = originObject.AddComponent<XROrigin>();
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(originObject.transform, false);
            var cameraObject = new GameObject("AR Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(offset.transform, false);
            ARCamera = cameraObject.AddComponent<Camera>();
            ARCamera.nearClipPlane = 0.01f;
            ARCamera.farClipPlane = 30f;
            ARCamera.clearFlags = CameraClearFlags.SolidColor;
            ARCamera.backgroundColor = new Color(0.07f, 0.09f, 0.13f);
            // Avoid allocating HDR/MSAA camera buffers on low-memory Android GPUs.
            ARCamera.allowHDR = false;
            ARCamera.allowMSAA = false;
            Application.targetFrameRate = 30;
            Debug.Log("[ARCore] Graphics API=" + SystemInfo.graphicsDeviceType +
                      ", GPU=" + SystemInfo.graphicsDeviceName);
            cameraObject.AddComponent<AudioListener>();
            cameraObject.AddComponent<ARCameraManager>();
            cameraObject.AddComponent<ARCameraBackground>();
            var poseDriver = cameraObject.AddComponent<TrackedPoseDriver>();
            poseDriver.SetPoseSource(TrackedPoseDriver.DeviceType.GenericXRDevice, TrackedPoseDriver.TrackedPose.Center);
            poseDriver.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            poseDriver.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            origin.Camera = ARCamera;
            origin.CameraFloorOffsetObject = offset;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
            origin.CameraYOffset = 0f;
#if UNITY_EDITOR
            if (Application.isEditor)
            {
                m_Session.enabled = false;
                cameraObject.GetComponent<ARCameraManager>().enabled = false;
                cameraObject.GetComponent<ARCameraBackground>().enabled = false;
                poseDriver.enabled = false;
            }
#endif
        }

        private void BuildPersonSystems()
        {
            PersonTracking = gameObject.AddComponent<PersonTrackingManager>();
            PersonTracking.LostPersonSeconds = personLostSeconds;
            PersonTracking.ReidentificationSeconds = personReidentificationSeconds;
            DetectionManager = gameObject.AddComponent<PoseDetectionManager>();
            DetectionManager.Configure(ARCamera, PersonTracking);
            bool lowMemoryMobile = Application.isMobilePlatform &&
                (SystemInfo.processorType.IndexOf("mt6893", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                 SystemInfo.graphicsDeviceName.IndexOf("Mali", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                 SystemInfo.systemMemorySize <= 6000);
            DetectionManager.DetectionFramesPerSecond = lowMemoryMobile ? Mathf.Min(personDetectionFps, 3.5f) : personDetectionFps;
            DetectionManager.FlowFramesPerSecond = lowMemoryMobile ? Mathf.Min(personFlowFps, 10f) : personFlowFps;
            DetectionManager.CaptureMaxSide = lowMemoryMobile ? 224 : 320;
            DetectionManager.AdaptiveMobileBudget = true;
            // The application entry owns startup; the detector itself is unchanged.
            DetectionManager.AutoStart = false;
            var profiler = gameObject.AddComponent<PersonDetectionProfiler>();
            profiler.Configure(DetectionManager);
            if (lowMemoryMobile)
            {
                Application.targetFrameRate = 24;
                DetectionManager.DetectionFramesPerSecond = Mathf.Min(personDetectionFps, 2.5f);
                DetectionManager.FlowFramesPerSecond = Mathf.Min(personFlowFps, 8f);
                profiler.RecordDevelopmentProfile = false;
                Debug.Log("[PersonPerf] Mali/low-memory profile: 24fps, capture=256px, detection<=2.5Hz, flow<=8Hz, profiler off.");
            }
            CartoonCanvas = gameObject.AddComponent<Cartoon2DCanvas>();
            CartoonCanvas.Configure(ARCamera, PersonTracking);
            DistanceEstimator = gameObject.AddComponent<PersonDistanceEstimator>();
            DistanceEstimator.Configure(ARCamera);
            ClickController = gameObject.AddComponent<PersonClickController>();
            ClickController.Configure(ARCamera, PersonTracking, CartoonCanvas);
            ShowcaseController = gameObject.AddComponent<PersonShowcaseController>();
            ShowcaseController.Configure(ARCamera, PersonTracking, DetectionManager);
            ThrowController = gameObject.AddComponent<Person3DThrowController>();
            ThrowController.Configure(ARCamera, PersonTracking, Resources.Load<BodyProjectileCatalog>("Throwables/Catalog"));
            DetectionManager.DetectionStopping += ResetFeatureEffects;
        }

        public void SetMode(GameMode mode)
        {
            FreeWheel?.ResetInteraction();
            CombatController?.OnFeatureChanged(mode);
            ClickController?.ResetInput();
            bool deform = mode == GameMode.Deform;
            CurrentMode = mode;
            if (ClickController != null) ClickController.enabled = mode == GameMode.Sticker;
            if (ShowcaseController != null) ShowcaseController.SetInteractionEnabled(SelectedAppMode == AppMode.Combat || mode == GameMode.Showcase);
            if (ThrowController != null)
            {
                ThrowController.SetInteractionEnabled(true);
                ThrowController.ReadPointerInput = false;
            }
            if (PersonDeformer != null)
            {
                PersonDeformer.enabled = true;
                CombatController?.RefreshInputPolicy();
                if (!deform) PersonDeformer.ResetEffects();
            }
        }

        void OnPersonImpact(PersonInteractionHit hit)
        {
            if (SessionActive && !ShowcaseController.IsPresenting)
                PersonDeformer.PlayLocalImpact(hit.personId, hit.viewportPoint);
        }

        void OnPersonDefeated(CombatRound round)
        {
            if (SessionActive && SelectedAppMode == AppMode.Combat) CombatRemains.CaptureDefeat(round);
            if (SessionActive && SelectedAppMode == AppMode.Combat && PersonTracking.Find(round.PersonId) != null &&
                !CartoonCanvas.IsPersonActivated(round.PersonId))
                CartoonCanvas.ActivatePerson(round.PersonId, PersonStickerSkinCatalog.DefaultSkinId);
            CartoonCanvas.ShowGravestone(round.PersonId);
            if (CartoonCanvas.IsPersonStickerVisible(round.PersonId)) OnPersonStickerDisplayed(round.PersonId);
        }

        void OnPersonStickerDisplayed(int personId)
        {
            if (SessionActive && SelectedAppMode == AppMode.Combat)
            {
                CombatRemains.CaptureSticker(personId, SessionVersion);
                CombatController.CaptureDefeatedPersonSticker(personId,SessionVersion);
            }
        }

        void OnRoundRestarted(int personId) => CartoonCanvas.DeactivatePerson(personId);

        void OnContinueOtherPersons()
        {
            if (!SessionActive || SelectedAppMode != AppMode.Combat) return;
            StartCoroutine(RestartDetection());
        }

        /// <summary>回到“显示所有人物框、点击选择目标”的状态，并重启识别。</summary>
        public void RestartToSelection()
        {
            if (!RuntimeReady || !SessionActive) return;
            CombatController?.ResetRounds();
            StartCoroutine(RestartDetection());
        }

        IEnumerator RestartDetection()
        {
            // Defer one frame so the heavy model reload does not stall the OnGUI button callback.
            yield return null;
            DetectionManager.StopDetection();
            DetectionManager.StartDetectionScheduled();
        }
        void OnShowcaseCollectionChanged()
        {
            ThrowController.SyncShowcaseEntries(ShowcaseController.Entries);
            FreeWheel.ResetInteraction();
            FreeWheel.RefreshThumbnails();
        }

        void ResetFeatureEffects()
        {
            m_Overlay?.CloseStickerSkinPicker();
            FreeWheel?.ResetInteraction();
            CombatController?.PauseTracking();
            PersonDeformer?.ResetEffects();
            ClickController?.ResetInput();
            CartoonCanvas?.ClearSelection();
            ShowcaseController?.ResetForDetectionStop();
            ThrowController?.ClearEffects();
            if (ThrowController != null) ThrowController.ReadPointerInput = false;
            if (PersonDeformer != null) CombatController?.RefreshInputPolicy();
        }

        private IEnumerator InitializeXR()
        {
#if UNITY_EDITOR
            if (Application.isEditor) yield break;
#endif
            m_XRSettings = XRGeneralSettings.Instance;
            if (m_XRSettings == null || m_XRSettings.Manager == null) yield break;
            if (!m_XRSettings.Manager.isInitializationComplete) yield return m_XRSettings.Manager.InitializeLoader();
            if (m_XRSettings.Manager.activeLoader == null)
            {
                Debug.LogWarning("[ARCore] ARCore Loader 初始化失败。");
                yield break;
            }
            m_XRSettings.Manager.StartSubsystems();
            m_StartedXR = true;
        }

        private void OnDestroy()
        {
            if (CartoonCanvas != null) CartoonCanvas.PersonStickerDisplayed -= OnPersonStickerDisplayed;
            if (CombatController != null)
            {
                CombatController.Defeated -= OnPersonDefeated;
                CombatController.RoundRestarted -= OnRoundRestarted;
                CombatController.ContinueOtherPersons -= OnContinueOtherPersons;
            }
            if (ShowcaseController != null)
            {
                ShowcaseController.CollectionChanged -= OnShowcaseCollectionChanged;
            }
            if (ThrowController != null) ThrowController.InteractionConfirmed -= OnPersonImpact;
            if (DetectionManager != null) DetectionManager.DetectionStopping -= ResetFeatureEffects;
            if (m_StartedXR && m_XRSettings != null && m_XRSettings.Manager != null)
            {
                m_XRSettings.Manager.StopSubsystems();
                m_XRSettings.Manager.DeinitializeLoader();
                m_StartedXR = false;
            }
        }
    }
}
