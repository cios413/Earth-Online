using System;
using System.Collections.Generic;
using UnityEngine;

namespace EarthOL.BodyThrow
{
    /// <summary>Launches newly generated free-mode portraits into the AR world and owns them for the session.</summary>
    [DisallowMultipleComponent]
    public sealed class ShowcaseWorldPlacementController : MonoBehaviour
    {
        public sealed class Target
        {
            internal ShowcaseWorldPlacementController owner;
            internal int session;
            internal Pose localPose;
            internal float height;
            internal Texture2D frozenPhoto;
            internal Rect photoBounds;
            internal bool consumed;
            internal void ReleasePhoto() { if (frozenPhoto != null) DestroyOwned(frozenPhoto); frozenPhoto = null; }
            static void DestroyOwned(UnityEngine.Object value) { if (value == null) return; if (Application.isPlaying) UnityEngine.Object.Destroy(value); else UnityEngine.Object.DestroyImmediate(value); }
            public int PersonId { get; internal set; }
            public Pose WorldPose => owner != null && owner.m_WorldRoot != null
                ? owner.ToWorldPose(localPose) : default;
        }

        sealed class OwnedModel : IDisposable
        {
            public GameObject root;
            public Mesh mesh;
            public Texture2D texture;
            public Material material;
            public Mesh snapshotMesh;
            public Material snapshotMaterial;
            public Texture2D snapshotTexture;
            public void Dispose()
            {
                if (root != null) root.SetActive(false);
                DestroyOwned(root); DestroyOwned(mesh); DestroyOwned(texture); DestroyOwned(material);
                DestroyOwned(snapshotMesh); DestroyOwned(snapshotTexture); DestroyOwned(snapshotMaterial);
                root = null; mesh = null; texture = null; material = null;
                snapshotMesh = null; snapshotTexture = null; snapshotMaterial = null;
            }
        }

        sealed class Flight
        {
            public OwnedModel model;
            public Pose start, end;
            public Vector3 rise;
            public float startScale, endScale, duration, elapsed;
            public Transform thrownItem;
            public Transform frozenImage;
            public Rect photoBounds;
        }

        [SerializeField, Min(.1f)] float launchDepth = .65f;
        [SerializeField, Range(.1f, .7f)] float launchViewportHeight = .32f;
        [SerializeField, Min(.1f)] float flightSeconds = 1.15f;
        [SerializeField, Min(.05f)] float minimumArcHeight = .35f;
        Camera m_Camera;
        PersonTrackingManager m_Tracking;
        PersonDistanceEstimator m_Distance;
        PoseDetectionManager m_Detection;
        PersonShowcaseController m_Showcase;
        Transform m_WorldRoot;
        bool m_Active;
        int m_Session;
        readonly List<OwnedModel> m_Owned = new List<OwnedModel>();
        readonly List<GameObject> m_Models = new List<GameObject>();
        readonly List<Flight> m_Flights = new List<Flight>();

        public IReadOnlyList<GameObject> Models => m_Models;
        public int FlyingCount => m_Flights.Count;
        public float FlightSeconds => flightSeconds;

        public void Configure(Camera camera, PersonTrackingManager tracking, PersonDistanceEstimator distance,
            PersonShowcaseController showcase) => Configure(camera, tracking, null, distance, showcase);
        public void Configure(Camera camera, PersonTrackingManager tracking, PoseDetectionManager detection,
            PersonDistanceEstimator distance, PersonShowcaseController showcase)
        {
            m_Camera = camera; m_Tracking = tracking; m_Detection = detection; m_Distance = distance; m_Showcase = showcase;
            showcase.ConfigureWorldPlacement(this);
        }

        public void BeginSession(bool freeMode, int session)
        {
            Clear();
            m_Session = session;
            m_Active = freeMode;
        }

        public Target CaptureTarget(int personId)
        {
            if (!m_Active || m_Tracking == null || !TryLocate(m_Tracking.Find(personId), out var pose)) return null;
            var person = m_Tracking.Find(personId);
            if (person == null) return null;
            Texture2D frozenPhoto = null;
            Rect photoBounds = PersonShowcaseController.PhotoCropBounds(person);
            if (m_Detection != null) m_Detection.CapturePersonPhoto(photoBounds, out frozenPhoto, out _);
            EnsureWorldRoot();
            return new Target
            {
                owner = this, session = m_Session, PersonId = personId,
                localPose = ToLocalPose(pose), height = m_Distance.AssumedPersonHeight,
                frozenPhoto = frozenPhoto, photoBounds = photoBounds
            };
        }
        bool TryLocate(PersonPoseData person, out Pose pose)
        {
            pose = default;
            return m_Camera != null && m_Distance != null && person != null && person.IsValid &&
                person.trackingConfidence >= .2f && PersonWorldPositionCalculator.TryCalculate(m_Camera,
                    person.screenRect.center, m_Distance.Estimate(person, out _), out pose);
        }

        /// <summary>Clones the displayed result before the presentation releases it. The destination freezes at launch.</summary>
        public bool TryLaunch(Target target, Mesh displayedMesh, Texture2D displayedPhoto, Quaternion displayedRotation)
        {
            if (!m_Active || target == null || target.owner != this || target.session != m_Session || target.consumed ||
                displayedMesh == null || displayedPhoto == null || displayedMesh.bounds.size.y <= .001f || m_Showcase == null)
                return false;
            var model = new OwnedModel();
            try
            {
                EnsureWorldRoot();
                Pose destination = target.localPose;
                if (m_Tracking != null && TryLocate(m_Tracking.Find(target.PersonId), out var latest))
                    destination = ToLocalPose(latest);
                model.mesh = Instantiate(displayedMesh);
                model.texture = Instantiate(displayedPhoto);
                model.material = m_Showcase.CreateWorldModelMaterial(model.texture);
                if (model.material == null) throw new InvalidOperationException("Showcase world material is unavailable.");
                if (!model.mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1) && model.material.HasProperty("_SolidContour"))
                    model.material.SetFloat("_SolidContour", 0f);
                model.root = new GameObject("Free Mouse Dried person " + target.PersonId);
                model.root.transform.SetParent(m_WorldRoot, false);
                var visual = new GameObject("Displayed portrait");
                visual.transform.SetParent(model.root.transform, false);
                visual.transform.localPosition = -model.mesh.bounds.center;
                visual.AddComponent<MeshFilter>().sharedMesh = model.mesh;
                var renderer = visual.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = model.mesh.subMeshCount > 1
                    ? new[] { model.material, model.material } : new[] { model.material };
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                model.snapshotTexture = MakeFrozenTexture(target.frozenPhoto != null ? target.frozenPhoto : displayedPhoto);
                model.snapshotMesh = new Mesh { name = "Frozen Person Snapshot" };
                model.snapshotMesh.vertices = new[]
                {
                    new Vector3(-.5f, 0f, 0f), new Vector3(.5f, 0f, 0f),
                    new Vector3(-.5f, 1f, 0f), new Vector3(.5f, 1f, 0f)
                };
                model.snapshotMesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
                model.snapshotMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
                model.snapshotMesh.RecalculateNormals();
                Shader snapshotShader = Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default");
                if (snapshotShader == null) throw new InvalidOperationException("Frozen snapshot shader is unavailable.");
                model.snapshotMaterial = new Material(snapshotShader) { name = "Frozen Person Image", mainTexture = model.snapshotTexture };
                if (model.snapshotMaterial.HasProperty("_Color")) model.snapshotMaterial.SetColor("_Color", new Color(.72f, .94f, 1f, 1f));
                var snapshotObject = new GameObject("Frozen Person Image");
                snapshotObject.transform.SetParent(model.root.transform, false);
                snapshotObject.transform.localPosition = new Vector3(0f, -target.height * .5f, -.025f);
                float snapshotWidth = target.height * target.frozenPhoto.width / Mathf.Max(1f, target.frozenPhoto.height);
                snapshotObject.transform.localScale = new Vector3(snapshotWidth, target.height, 1f);
                snapshotObject.AddComponent<MeshFilter>().sharedMesh = model.snapshotMesh;
                var snapshotRenderer = snapshotObject.AddComponent<MeshRenderer>();
                snapshotRenderer.sharedMaterial = model.snapshotMaterial;
                snapshotRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                snapshotRenderer.receiveShadows = false;
                snapshotObject.SetActive(false);

                float depth = Mathf.Max(launchDepth, m_Camera.nearClipPlane + .15f);
                Vector3 start = m_Camera.ViewportToWorldPoint(new Vector3(.5f, .45f, depth));
                float halfHeight = launchViewportHeight * .5f;
                float screenHeight = Vector3.Distance(
                    m_Camera.ViewportToWorldPoint(new Vector3(.5f, .45f - halfHeight, depth)),
                    m_Camera.ViewportToWorldPoint(new Vector3(.5f, .45f + halfHeight, depth)));
                float distance = Vector3.Distance(start, ToWorldPose(destination).position);
                var flight = new Flight
                {
                    model = model,
                    start = ToLocalPose(new Pose(start, m_Camera.transform.rotation * displayedRotation)),
                    end = destination,
                    rise = m_WorldRoot.InverseTransformVector(Vector3.up * Mathf.Clamp(distance * .18f, minimumArcHeight, 1.4f)),
                    startScale = screenHeight / displayedMesh.bounds.size.y,
                    endScale = target.height / displayedMesh.bounds.size.y,
                    duration = Mathf.Max(.1f, flightSeconds),
                    thrownItem = visual.transform,
                    frozenImage = snapshotObject.transform,
                    photoBounds = target.photoBounds
                };
                ApplyFlight(flight, 0f);
                m_Owned.Add(model); m_Models.Add(model.root); m_Flights.Add(flight);
                target.consumed = true;
                target.ReleasePhoto();
                return true;
            }
            catch (Exception error)
            {
                model.Dispose();
                target.ReleasePhoto();
                Debug.LogWarning("[ShowcasePlacement] Launch failed: " + error.Message);
                return false;
            }
        }

        void EnsureWorldRoot()
        {
            if (m_WorldRoot != null) return;
            m_WorldRoot = new GameObject("Free Showcase World Models").transform;
            // XR origin adjustments affect the flight and landed models; device motion never reparents them.
            m_WorldRoot.SetParent(m_Camera.transform.parent, false);
        }

        Pose ToLocalPose(Pose pose) => new Pose(m_WorldRoot.InverseTransformPoint(pose.position),
            Quaternion.Inverse(m_WorldRoot.rotation) * pose.rotation);
        Pose ToWorldPose(Pose pose) => new Pose(m_WorldRoot.TransformPoint(pose.position),
            m_WorldRoot.rotation * pose.rotation);

        void FreezeAtImpact(Flight flight)
        {
            if (m_Detection == null || flight.model == null || flight.model.snapshotMaterial == null ||
                !m_Detection.CapturePersonPhoto(flight.photoBounds, out var hitPhoto, out _)) return;
            Texture2D frozenTexture = null;
            try
            {
                frozenTexture = MakeFrozenTexture(hitPhoto);
                DestroyOwned(flight.model.snapshotTexture);
                flight.model.snapshotTexture = frozenTexture;
                flight.model.snapshotMaterial.mainTexture = frozenTexture;
                frozenTexture = null;
            }
            finally
            {
                DestroyOwned(hitPhoto);
                DestroyOwned(frozenTexture);
            }
        }

        static Texture2D MakeFrozenTexture(Texture2D source)
        {
            var result = Instantiate(source);
            result.name = "Frozen Person Frame";
            var pixels = result.GetPixels32();
            for (int y = 0; y < result.height; y++)
            for (int x = 0; x < result.width; x++)
            {
                int index = y * result.width + x;
                Color color = pixels[index];
                float frost = Mathf.Clamp01(.20f + Mathf.PerlinNoise(x * .035f, y * .035f) * .23f);
                color = Color.Lerp(color, new Color(.57f, .86f, 1f, color.a), frost);
                if ((x + y * 3) % 97 < 2 || (x - y + result.width) % 131 < 2)
                    color = Color.Lerp(color, new Color(.88f, .98f, 1f, color.a), .8f);
                pixels[index] = color;
            }
            result.SetPixels32(pixels);
            result.Apply(false, false);
            return result;
        }
        static void ApplyFlight(Flight flight, float t)
        {
            var model = flight.model.root.transform;
            model.localPosition = Vector3.Lerp(flight.start.position, flight.end.position, t) + flight.rise * (4f * t * (1f - t));
            model.localRotation = Quaternion.Slerp(flight.start.rotation, flight.end.rotation, t);
            model.localScale = Vector3.one * (.8f * Mathf.Lerp(flight.startScale, flight.endScale, t));
        }

        void Update() => Advance(Time.unscaledDeltaTime);

        public void Advance(float seconds)
        {
            if (!m_Active) return;
            for (int i = m_Flights.Count - 1; i >= 0; i--)
            {
                var flight = m_Flights[i];
                if (flight.model.root == null) { m_Flights.RemoveAt(i); continue; }
                flight.elapsed += Mathf.Max(0f, seconds);
                float t = Mathf.Clamp01(flight.elapsed / flight.duration);
                ApplyFlight(flight, t);
                if (t >= 1f)
                {
                    FreezeAtImpact(flight);
                    if (flight.thrownItem != null) flight.thrownItem.gameObject.SetActive(false);
                    if (flight.frozenImage != null) flight.frozenImage.gameObject.SetActive(true);
                    m_Flights.RemoveAt(i);
                }
            }
        }

        public void Clear()
        {
            m_Active = false;
            m_Flights.Clear();
            foreach (var model in m_Owned) model.Dispose();
            m_Owned.Clear(); m_Models.Clear();
            if (m_WorldRoot != null) DestroyOwned(m_WorldRoot.gameObject);
            m_WorldRoot = null;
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
