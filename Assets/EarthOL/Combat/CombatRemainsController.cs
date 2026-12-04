using System;
using System.Collections;
using System.Collections.Generic;
using EarthOL.BodyThrow;
using UnityEngine;

namespace EarthOL.Combat
{
    /// <summary>Owns frozen defeat captures and world models for one AR combat session, across target/detection resets.</summary>
    [DisallowMultipleComponent]
    public sealed class CombatRemainsController : MonoBehaviour
    {
        sealed class Capture : IDisposable
        {
            public int personId, token, session;
            public PersonPoseData person;
            public Rect bounds;
            public Pose pose;
            public float height;
            public Texture2D photo, sticker, shell;
            public bool queued;
            public void Dispose() { DestroyOwned(photo); DestroyOwned(sticker); DestroyOwned(shell); photo = sticker = shell = null; }
        }

        Camera m_Camera;
        PersonTrackingManager m_Tracking;
        PoseDetectionManager m_Detection;
        PersonDistanceEstimator m_Distance;
        PersonShowcaseController m_Showcase;
        Cartoon2DCanvas m_Cartoons;
        Transform m_WorldRoot;
        readonly Dictionary<int, Capture> m_Captures = new Dictionary<int, Capture>();
        readonly HashSet<int> m_Tokens = new HashSet<int>();
        readonly Queue<Capture> m_Queue = new Queue<Capture>();
        readonly List<GameObject> m_Models = new List<GameObject>();
        Coroutine m_Build;
        IEnumerator m_CurrentBuild;
        int m_Session;
        bool m_Active;

        public IReadOnlyList<GameObject> Models => m_Models;
        public int PendingCount => m_Captures.Count;

        public void Configure(Camera camera, PersonTrackingManager tracking, PoseDetectionManager detection,
            PersonDistanceEstimator distance, PersonShowcaseController showcase, Cartoon2DCanvas cartoons)
        {
            m_Camera = camera; m_Tracking = tracking; m_Detection = detection;
            m_Distance = distance; m_Showcase = showcase; m_Cartoons = cartoons;
        }

        public void BeginSession(bool combat, int session)
        {
            Clear();
            m_Active = combat;
            m_Session = session;
        }

        /// <summary>Called synchronously on the lethal hit, before the live sticker is activated.</summary>
        public bool CaptureDefeat(CombatRound round)
        {
            try { return TryCaptureDefeat(round); }
            catch (Exception error)
            {
                Debug.LogWarning("[CombatRemains] Defeat capture failed: " + error.Message);
                return false;
            }
        }

        bool TryCaptureDefeat(CombatRound round)
        {
            if (!m_Active || round == null || !round.Defeated || m_Tokens.Contains(round.Token) ||
                m_Tracking == null || m_Camera == null || m_Detection == null || m_Distance == null || m_Showcase == null) return false;
            var tracked = m_Tracking.Find(round.PersonId);
            if (tracked == null || !tracked.IsValid) return false;
            var person = PersonPoseData.FromDetection(tracked.ToBodyPoseResult(), tracked.timestamp);
            person.personId = tracked.personId;
            person.facing = tracked.facing;
            float distance = m_Distance.Estimate(person, out _);
            if (!m_Detection.CapturePersonPhoto(PersonShowcaseController.PhotoCropBounds(person), out var photo, out var bounds))
            {
                Debug.LogWarning("[CombatRemains] No camera photo available at defeat for person " + round.PersonId);
                return false;
            }
            try
            {
                if (!PersonWorldPositionCalculator.TryCalculate(m_Camera, bounds.center, distance, out var pose)) return false;
                m_Captures.Add(round.Token, new Capture
                {
                    personId = round.PersonId, token = round.Token, session = m_Session,
                    person = person, bounds = bounds, photo = photo, pose = pose,
                    height = m_Distance.AssumedPersonHeight * bounds.height / person.screenRect.height
                });
                photo = null;
                m_Tokens.Add(round.Token);
                return true;
            }
            finally { DestroyOwned(photo); }
        }

        public bool CaptureSticker(int personId, int session)
        {
            if (!m_Active || session != m_Session || m_Cartoons == null) return false;
            foreach (var capture in m_Captures.Values)
            {
                if (capture.personId != personId || capture.session != session || capture.queued) continue;
                try
                {
                    DestroyOwned(capture.sticker); DestroyOwned(capture.shell);
                    capture.sticker = m_Cartoons.CapturePersonSticker(personId, capture.bounds, capture.photo.width,
                        capture.photo.height, PersonStickerLayer.Artwork);
                    capture.shell = m_Cartoons.CapturePersonSticker(personId, capture.bounds, capture.photo.width,
                        capture.photo.height, PersonStickerLayer.Shell);
                    if (capture.sticker == null || capture.shell == null) return false;
                    capture.queued = true;
                    m_Queue.Enqueue(capture);
                    if (Application.isPlaying && m_Build == null) m_Build = StartCoroutine(BuildQueue());
                    return true;
                }
                catch (Exception error)
                {
                    Debug.LogWarning("[CombatRemains] Sticker capture failed: " + error.Message);
                    return false;
                }
            }
            return false;
        }

        IEnumerator BuildQueue()
        {
            // Keep dictionary enumeration/canvas callbacks separate from completion and removal.
            yield return null;
            while (m_Queue.Count > 0)
            {
                var capture = m_Queue.Dequeue();
                bool placed = false;
                var build = m_CurrentBuild = m_Showcase.BuildWorldModel(capture.photo, capture.sticker, capture.shell,
                    capture.person, capture.bounds, capture.height, model => { PlaceModel(capture, model); placed = true; });
                bool failed = false;
                try
                {
                    while (true)
                    {
                        bool next;
                        try { next = build.MoveNext(); }
                        catch (Exception error)
                        {
                            failed = true;
                            Debug.LogWarning("[CombatRemains] Model build failed: " + error);
                            break;
                        }
                        if (!next) break;
                        yield return null;
                    }
                }
                finally
                {
                    (build as IDisposable)?.Dispose();
                    m_CurrentBuild = null;
                    m_Captures.Remove(capture.token);
                    capture.Dispose();
                }
                if (!failed && !placed) Debug.LogWarning("[CombatRemains] No matching person silhouette for person " + capture.personId);
            }
            m_Build = null;
        }

        void PlaceModel(Capture capture, ShowcaseWorldModel layers)
        {
            if (!m_Active || capture.session != m_Session) throw new InvalidOperationException("Combat capture belongs to an ended session.");
            if (m_WorldRoot == null)
            {
                m_WorldRoot = new GameObject("Combat Mouse Dried Remains").transform;
                // A sibling of the AR camera follows XR-origin adjustments, but never device motion.
                m_WorldRoot.SetParent(m_Camera.transform.parent, false);
            }
            Material shellMaterial;
            try { shellMaterial = m_Showcase.CreateWorldShellMaterial(layers.ShellTexture); }
            catch { throw; }
            var model = new GameObject("Defeated person " + capture.personId + " round " + capture.token);
            var assets = model.AddComponent<CombatRemainsAssets>();
            assets.Initialize(layers, null, shellMaterial);
            model.transform.SetParent(m_WorldRoot, false);
            model.transform.SetPositionAndRotation(capture.pose.position, capture.pose.rotation);
            model.transform.localScale = Vector3.one * .5f;

            // 只留皮肤（ShellMesh），去掉人形（BodyMesh），缩小放在墓碑旁
            var skin = new GameObject("Skin");
            skin.transform.SetParent(model.transform, false);
            skin.transform.localPosition = new Vector3(.55f, 0f, 0f);
            skin.AddComponent<MeshFilter>().sharedMesh = layers.ShellMesh;
            var skinRenderer = skin.AddComponent<MeshRenderer>();
            skinRenderer.sharedMaterials = new[] { shellMaterial, shellMaterial };
            skinRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            skinRenderer.receiveShadows = false;

            // 世界空间墓碑（留在原地，不跟屏幕走）
            var graveMesh = EarthOL.BodyThrow.CartoonGravestone.BuildWorldMesh(
                capture.personId ^ capture.token, .55f, 1.0f, out var graveColor);
            var gravestone = new GameObject("World Gravestone");
            gravestone.transform.SetParent(model.transform, false);
            gravestone.transform.localPosition = new Vector3(0f, 0f, .02f);
            gravestone.AddComponent<MeshFilter>().sharedMesh = graveMesh;
            var graveRenderer = gravestone.AddComponent<MeshRenderer>();
            Shader graveShader = Shader.Find("Unlit/Color");
            if (graveShader == null) graveShader = Shader.Find("Sprites/Default");
            if (graveShader == null) graveShader = shellMaterial.shader;
            var graveMaterial = new Material(graveShader);
            if (graveMaterial.HasProperty("_Color")) graveMaterial.SetColor("_Color", graveColor);
            if (graveMaterial.HasProperty("_MainTex")) graveMaterial.mainTexture = Texture2D.whiteTexture;
            graveRenderer.sharedMaterial = graveMaterial;
            graveRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            graveRenderer.receiveShadows = false;
            assets.SetGravestone(graveMesh, graveMaterial);

            m_Models.Add(model);
        }

        /// <summary>只清除墓碑和尸体（世界模型），不影响会话/识别。</summary>
        public void ClearGravestones()
        {
            foreach (var model in m_Models)
            {
                if (model == null) continue;
                model.GetComponent<CombatRemainsAssets>()?.Release();
                DestroyOwned(model);
            }
            m_Models.Clear();
        }

        public void Clear()
        {
            m_Active = false;
            StopAllCoroutines();
            (m_CurrentBuild as IDisposable)?.Dispose();
            m_CurrentBuild = null;
            m_Build = null;
            foreach (var capture in m_Captures.Values) capture.Dispose();
            m_Captures.Clear(); m_Tokens.Clear(); m_Queue.Clear();
            foreach (var model in m_Models)
                if (model != null) model.GetComponent<CombatRemainsAssets>()?.Release();
            if (m_WorldRoot != null) DestroyOwned(m_WorldRoot.gameObject);
            m_WorldRoot = null;
            m_Models.Clear();
        }

        void OnDisable() => Clear();
        void OnDestroy() => Clear();

        static void DestroyOwned(UnityEngine.Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }
    }
}
