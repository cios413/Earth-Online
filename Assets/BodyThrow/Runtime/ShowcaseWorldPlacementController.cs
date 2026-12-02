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
            internal bool consumed;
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
            public void Dispose()
            {
                if (root != null) root.SetActive(false);
                DestroyOwned(root); DestroyOwned(mesh); DestroyOwned(texture); DestroyOwned(material);
                root = null; mesh = null; texture = null; material = null;
            }
        }

        sealed class Flight
        {
            public OwnedModel model;
            public Pose start, end;
            public Vector3 rise;
            public float startScale, endScale, duration, elapsed;
        }

        [SerializeField, Min(.1f)] float launchDepth = .65f;
        [SerializeField, Range(.1f, .7f)] float launchViewportHeight = .32f;
        [SerializeField, Min(.1f)] float flightSeconds = 1.15f;
        [SerializeField, Min(.05f)] float minimumArcHeight = .35f;
        Camera m_Camera;
        PersonTrackingManager m_Tracking;
        PersonDistanceEstimator m_Distance;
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
            PersonShowcaseController showcase)
        {
            m_Camera = camera; m_Tracking = tracking; m_Distance = distance; m_Showcase = showcase;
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
            EnsureWorldRoot();
            return new Target
            {
                owner = this, session = m_Session, PersonId = personId,
                localPose = ToLocalPose(pose), height = m_Distance.AssumedPersonHeight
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
                    duration = Mathf.Max(.1f, flightSeconds)
                };
                ApplyFlight(flight, 0f);
                m_Owned.Add(model); m_Models.Add(model.root); m_Flights.Add(flight);
                target.consumed = true;
                return true;
            }
            catch (Exception error)
            {
                model.Dispose();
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
                if (t >= 1f) m_Flights.RemoveAt(i);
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
