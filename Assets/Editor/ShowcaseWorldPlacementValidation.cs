using System;
using System.Reflection;
using EarthOL.BodyThrow;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EarthOL.EditorTools
{
    public static class ShowcaseWorldPlacementValidation
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [MenuItem("Tools/Earth OL/Validate free showcase world placement")]
        public static void Validate()
        {
            var root = new GameObject("Free showcase placement validation");
            Mesh sourceMesh = null;
            Texture2D sourcePhoto = null;
            try
            {
                var cameraObject = new GameObject("AR camera"); cameraObject.transform.SetParent(root.transform, false);
                var camera = cameraObject.AddComponent<Camera>(); camera.enabled = false;
                camera.pixelRect = new Rect(0, 0, 1080, 1920); camera.aspect = 1080f / 1920;
                camera.nearClipPlane = .01f; camera.fieldOfView = 60f;
                var tracking = root.AddComponent<PersonTrackingManager>();
                var distance = root.AddComponent<PersonDistanceEstimator>(); distance.Configure(camera);
                var showcase = root.AddComponent<PersonShowcaseController>(); showcase.Configure(camera, tracking, null);
                var placement = root.AddComponent<ShowcaseWorldPlacementController>();
                placement.Configure(camera, tracking, distance, showcase);
                placement.BeginSession(true, 11);
                int personId = Seed(tracking);
                var target = placement.CaptureTarget(personId);
                Check(target != null, "Free mode captures a specific tracked person's placement target");

                sourcePhoto = new Texture2D(32, 64, TextureFormat.RGBA32, false);
                var pixels = new Color32[32 * 64]; var mask = new byte[pixels.Length];
                for (int y = 0; y < 64; y++) for (int x = 0; x < 32; x++)
                {
                    int i = y * 32 + x; pixels[i] = new Color32((byte)(x * 7), (byte)(y * 3), 120, 255);
                    if (x > 4 && x < 27 && y > 3 && y < 60) mask[i] = 255;
                }
                sourcePhoto.SetPixels32(pixels); sourcePhoto.Apply();
                sourceMesh = PersonPhotoSilhouetteBuilder.BuildFromMask(sourcePhoto, mask, 1.45f);
                var entry = CreateEntry(sourceMesh, sourcePhoto);
                PrepareGeneratedPreview(showcase, entry, target, sourceMesh, sourcePhoto);
                var displayedMesh = (Mesh)Get(showcase, "m_ModelMesh");
                var displayedPhoto = (Texture2D)Get(showcase, "m_Photo");
                tracking.UpdateDetections(new[] { PersonSystemValidation.FullPose(.5f, .025f) }, Time.realtimeSinceStartup + .1f);
                Pose destination = placement.CaptureTarget(personId).WorldPose;
                showcase.ExitPresentation();
                Check(!showcase.IsPresenting && placement.Models.Count == 1 && placement.FlyingCount == 1,
                    "The real presentation exit starts one world flight for the newly generated model");
                Check(displayedMesh == null && displayedPhoto == null, "Presentation assets are released after the launch copy is made");
                var model = placement.Models[0];
                var mesh = model.GetComponentInChildren<MeshFilter>().sharedMesh;
                var renderer = model.GetComponentInChildren<Renderer>();
                var material = renderer.sharedMaterial; var photo = material.mainTexture;
                Check(mesh != sourceMesh && photo != sourcePhoto && mesh.vertexCount == sourceMesh.vertexCount,
                    "Flight owns an independent copy of the exact displayed mesh and photo");
                Vector3 start = model.transform.position;
                Check(Near(start, camera.ViewportToWorldPoint(new Vector3(.5f, .45f, .65f))), "The model launches visibly in front of the current camera");
                float startScale = model.transform.localScale.x;
                showcase.ExitPresentation();
                Check(placement.Models.Count == 1 && !placement.TryLaunch(target, sourceMesh, sourcePhoto, Quaternion.identity),
                    "Repeated exit and repeated target tickets cannot duplicate a launch");
                placement.Advance(placement.FlightSeconds * .5f);
                Vector3 midpoint = model.transform.position;
                Vector3 straightMidpoint = (start + destination.position) * .5f;
                Check(Mathf.Abs(midpoint.x - straightMidpoint.x) < .001f && midpoint.y > straightMidpoint.y + .3f,
                    "Halfway through flight the model follows a raised parabolic arc");
                camera.transform.SetPositionAndRotation(new Vector3(.7f, .25f, -.4f), Quaternion.Euler(0, 25, 0));
                placement.Advance(0f);
                Check(Near(model.transform.position, midpoint), "Moving the phone does not drag the in-flight model");
                tracking.ClearPeople(); showcase.ResetForDetectionStop();
                placement.Advance(placement.FlightSeconds);
                Check(placement.FlyingCount == 0 && Near(model.transform.position, destination.position),
                    "Flight lands exactly at the original person's latest position captured at exit, despite tracking loss");
                Check(Mathf.Abs(model.transform.localScale.x * mesh.bounds.size.y - 1.36f) < .001f && model.transform.localScale.x > startScale,
                    "The model grows smoothly to 80% of the assumed 1.7m person height");
                Vector3 landed = model.transform.position;
                camera.transform.position += Vector3.right;
                placement.Advance(10f);
                Check(Near(model.transform.position, landed), "The landed portrait remains fixed in space");

                personId = Seed(tracking);
                var fallback = placement.CaptureTarget(personId); Pose fallbackPose = fallback.WorldPose;
                tracking.ClearPeople();
                camera.transform.position += Vector3.forward;
                PrepareGeneratedPreview(showcase, entry, fallback, sourceMesh, sourcePhoto);
                showcase.ExitPresentation(); placement.Advance(placement.FlightSeconds);
                Check(placement.Models.Count == 2 && Near(placement.Models[1].transform.position, fallbackPose.position) &&
                    Near(model.transform.position, landed), "A second portrait lands at its recorded position when its person is no longer visible");
                root.transform.position += new Vector3(1, 0, 2);
                Check(Near(model.transform.position, landed + new Vector3(1, 0, 2)), "World models follow XR-origin adjustment together");

                Check(showcase.BeginShowcase(entry), "An existing collection entry can still open in the showcase");
                showcase.ExitPresentation();
                Check(placement.Models.Count == 2 && placement.FlyingCount == 0,
                    "Reopening an existing collection entry does not create another world portrait");
                personId = Seed(tracking);
                PrepareGeneratedPreview(showcase, entry, placement.CaptureTarget(personId), sourceMesh, sourcePhoto);
                showcase.ResetForDetectionStop(); showcase.ExitPresentation();
                Check(placement.Models.Count == 2, "Cancelling or stopping detection while showcasing does not trigger a launch");
                PrepareGeneratedPreview(showcase, entry, placement.CaptureTarget(personId), sourceMesh, sourcePhoto);
                Set(showcase, "m_CurrentEntry", null); showcase.ExitPresentation();
                Check(placement.Models.Count == 2, "Discarding the generated entry prevents placement on exit");

                var stale = placement.CaptureTarget(personId);
                placement.BeginSession(false, 12);
                Check(placement.Models.Count == 0 && placement.FlyingCount == 0 && mesh == null && material == null && photo == null,
                    "Session exit releases landed meshes, materials and textures");
                Check(placement.CaptureTarget(personId) == null && !placement.TryLaunch(stale, sourceMesh, sourcePhoto, Quaternion.identity),
                    "Combat mode cannot capture or launch free showcase models");
                placement.BeginSession(true, 13);
                Check(!placement.TryLaunch(stale, sourceMesh, sourcePhoto, Quaternion.identity), "Old-session targets cannot launch in a new session");
                var a = placement.CaptureTarget(personId); var b = placement.CaptureTarget(personId);
                Check(placement.TryLaunch(a, sourceMesh, sourcePhoto, Quaternion.identity) && placement.TryLaunch(b, sourceMesh, sourcePhoto, Quaternion.identity),
                    "Separate generations can fly concurrently without replacing one another");
                var flyingMesh = placement.Models[0].GetComponentInChildren<MeshFilter>().sharedMesh;
                placement.Advance(.15f); placement.Clear();
                Check(flyingMesh == null && placement.FlyingCount == 0 && placement.Models.Count == 0 && sourceMesh != null && sourcePhoto != null,
                    "Clearing during flight releases world copies and preserves collection source assets");
                Debug.Log("[ShowcaseWorldPlacementValidation] ALL PASS: actual exit, parabola, latest/fallback target, camera independence, multiple models, mode isolation and resource cleanup");
            }
            finally
            {
                Object.DestroyImmediate(root);
                if (sourceMesh != null) Object.DestroyImmediate(sourceMesh);
                if (sourcePhoto != null) Object.DestroyImmediate(sourcePhoto);
            }
        }

        public static void ValidateRegressions()
        {
            CombatRemainsShellValidation.ValidateOriginalShowcase();
            CombatRemainsValidation.Validate();
        }

        static void PrepareGeneratedPreview(PersonShowcaseController showcase, ShowcaseEntry entry,
            ShowcaseWorldPlacementController.Target target, Mesh mesh, Texture2D photo)
        {
            Set(showcase, "m_ModelMesh", Object.Instantiate(mesh));
            Set(showcase, "m_Photo", Object.Instantiate(photo));
            typeof(PersonShowcaseController).GetMethod("CreateModelObject", Private).Invoke(showcase, null);
            Set(showcase, "m_CurrentEntry", entry); Set(showcase, "m_WorldPlacementTarget", target);
            Set(showcase, "m_ModelCreated", true); Set(showcase, "m_Presenting", true);
            ((GameObject)Get(showcase, "m_ModelRoot")).transform.localRotation = Quaternion.Euler(0, 25, 0);
        }

        static ShowcaseEntry CreateEntry(Mesh mesh, Texture2D photo)
        {
            var entry = (ShowcaseEntry)Activator.CreateInstance(typeof(ShowcaseEntry), BindingFlags.Instance | BindingFlags.NonPublic,
                null, new object[] { "free_placement_validation" }, null);
            typeof(ShowcaseEntry).GetProperty("ModelMesh").SetValue(entry, mesh);
            typeof(ShowcaseEntry).GetProperty("Preview").SetValue(entry, photo);
            return entry;
        }

        static int Seed(PersonTrackingManager tracking)
        {
            tracking.UpdateDetections(new[] { PersonSystemValidation.FullPose() }, Time.realtimeSinceStartup);
            return tracking.Persons[0].personId;
        }
        static bool Near(Vector3 a, Vector3 b) => Vector3.Distance(a, b) < .001f;
        static object Get(object target, string field) => target.GetType().GetField(field, Private).GetValue(target);
        static void Set(object target, string field, object value) => target.GetType().GetField(field, Private).SetValue(target, value);
        static void Check(bool condition, string message)
        { if (!condition) throw new InvalidOperationException("[ShowcaseWorldPlacementValidation] FAIL: " + message); }
    }
}
