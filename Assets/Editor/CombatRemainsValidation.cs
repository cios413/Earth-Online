using System;
using System.Reflection;
using EarthOL.BodyThrow;
using EarthOL.Combat;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using Object = UnityEngine.Object;

namespace EarthOL.EditorTools
{
    public static class CombatRemainsValidation
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [MenuItem("Tools/Earth OL/Validate combat remains")]
        public static void Validate()
        {
            CombatRemainsShellValidation.Validate();
            ValidateComposition();
            var root = new GameObject("Combat remains validation");
            Cartoon2DCanvas cartoons = null;
            Texture2D sticker = null, second = null;
            try
            {
                var cameraObject = new GameObject("Validation camera");
                cameraObject.transform.SetParent(root.transform, false);
                var camera = cameraObject.AddComponent<Camera>();
                camera.pixelRect = new Rect(0, 0, Screen.width, Screen.height);
                camera.fieldOfView = 60f;
                var tracking = root.AddComponent<PersonTrackingManager>();
                tracking.UpdateDetections(new[] { PersonSystemValidation.FullPose(.27f), PersonSystemValidation.FullPose(.73f) }, 1f);
                int left = tracking.Pick(new Vector2(.27f, .5f)).personId;
                int right = tracking.Pick(new Vector2(.73f, .5f)).personId;
                cartoons = root.AddComponent<Cartoon2DCanvas>();
                cartoons.Configure(camera, tracking);
                cartoons.ActivatePerson(left);
                cartoons.ActivatePerson(right);
                Canvas.ForceUpdateCanvases();
                cartoons.Refresh();
                var crop = new Rect(.02f, .01f, .49f, .98f);
                var rigs = (System.Collections.IDictionary)typeof(Cartoon2DCanvas).GetField("m_Rigs", Private).GetValue(cartoons);
                var rig = (Cartoon2DRig)rigs[left];
                var marker = new GameObject("Capture orientation marker", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                marker.transform.SetParent(rig.transform, false);
                var markerRect = (RectTransform)marker.transform;
                markerRect.position = camera.ViewportToScreenPoint(new Vector3(.08f, .86f, 0));
                markerRect.sizeDelta = Vector2.one * 20f / marker.GetComponent<Image>().canvas.scaleFactor;
                marker.GetComponent<Image>().color = Color.magenta;
                sticker = cartoons.CapturePersonSticker(left, crop, 256, 384);
                Check(sticker != null, "Captures a selected person's artwork");
                int visible = 0;
                foreach (var pixel in sticker.GetPixels32()) if (pixel.a > 10) visible++;
                Check(visible > 200, "Actual UI meshes/materials produce a nonempty transparent sticker crop");
                Color markerPixel = sticker.GetPixelBilinear((.08f - crop.x) / crop.width, (.86f - crop.y) / crop.height);
                Check(markerPixel.r > .9f && markerPixel.b > .9f && markerPixel.g < .1f && markerPixel.a > .95f,
                    "Sticker pixels preserve camera crop coordinates, vertical orientation and colour");
                ((Cartoon2DRig)rigs[right]).gameObject.SetActive(false);
                second = cartoons.CapturePersonSticker(left, crop, 256, 384);
                var firstPixels = sticker.GetPixels32();
                var secondPixels = second.GetPixels32();
                for (int i = 0; i < firstPixels.Length; i++)
                    Check(firstPixels[i].Equals(secondPixels[i]), "Other people's artwork never enters the selected crop");
                Debug.Log("[CombatRemainsValidation] Isolated artwork GPU capture PASS (" + visible + " visible pixels)");

                var distance = root.AddComponent<PersonDistanceEstimator>();
                distance.Configure(camera);
                var person = tracking.Find(left);
                float estimate = distance.Estimate(person, out _);
                float expected = Mathf.Clamp(1.7f / (2f * Mathf.Tan(30f * Mathf.Deg2Rad) * person.screenRect.height), .4f, 8f);
                Check(Mathf.Abs(estimate - expected) < .001f, "1.7m pinhole depth uses the displayed projection and detected height");
                Check(PersonWorldPositionCalculator.TryCalculate(camera, person.screenRect.center, estimate, out var pose), "Projects defeat frame to world");
                var showcase = root.AddComponent<PersonShowcaseController>();
                var remains = root.AddComponent<CombatRemainsController>();
                remains.Configure(camera, tracking, null, distance, showcase, cartoons);
                remains.BeginSession(true, 7);
                AddModel(remains, pose, 7, 1);
                Vector3 firstPosition = remains.Models[0].transform.position;
                Quaternion firstRotation = remains.Models[0].transform.rotation;
                camera.transform.SetPositionAndRotation(new Vector3(2f, 1f, 3f), Quaternion.Euler(10, 70, 0));
                tracking.ClearPeople();
                cartoons.ClearSelection();
                showcase.ResetForDetectionStop();
                root.AddComponent<PersonCombatController>().ResetRounds();
                Check(remains.Models.Count == 1 && remains.Models[0].transform.position == firstPosition &&
                    remains.Models[0].transform.rotation == firstRotation, "Camera motion, lost tracking and feature reset preserve world pose");
                AddModel(remains, new Pose(new Vector3(-2f, 0, 5f), Quaternion.identity), 7, 2);
                Check(remains.Models.Count == 2 && remains.Models[0].transform.position == firstPosition,
                    "A second target adds an independent model without moving or replacing the first");
                var firstMesh = remains.Models[0].GetComponent<MeshFilter>().sharedMesh;
                var secondMesh = remains.Models[1].GetComponent<MeshFilter>().sharedMesh;
                var shellMesh = remains.Models[0].transform.GetChild(0).GetComponent<MeshFilter>().sharedMesh;
                var shellMaterial = remains.Models[0].transform.GetChild(0).GetComponent<Renderer>().sharedMaterial;
                var shellTexture = shellMaterial.mainTexture;
                Check(firstMesh != secondMesh, "World models own independent meshes");
                remains.Clear();
                Check(remains.Models.Count == 0 && firstMesh == null && secondMesh == null, "Session exit releases all world models and meshes");
                Check(shellMesh == null && shellMaterial == null && shellTexture == null,
                    "Session exit also releases the independent shell mesh, material and texture");
                Debug.Log("[CombatRemainsValidation] Distance, world persistence, multiple targets and cleanup PASS");
            }
            finally
            {
                if (sticker != null) Object.DestroyImmediate(sticker);
                if (second != null) Object.DestroyImmediate(second);
                Object.DestroyImmediate(root);
            }
            Debug.Log("[CombatRemainsValidation] ALL PASS");
        }

        public static void ValidateRegressions()
        {
            CombatSnapshotValidation.Validate();
            CombatIntegrationValidation.Validate();
        }

        public static void ValidateLifecycle()
        {
            PersonSystemValidation.PersonShowcaseGeometryValidation();
            PersonSystemValidation.SegmentedShowcaseGeometryValidation();
            typeof(CombatIntegrationValidation).GetMethod("ValidateSessions", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, null);
        }

        static void ValidateComposition()
        {
            var photo = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var sticker = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Texture2D composed = null;
            try
            {
                photo.SetPixels(new[] { Color.red, Color.red, Color.red, Color.red }); photo.Apply();
                sticker.SetPixels(new[] { new Color(0, .5f, 0, .5f), Color.clear, Color.blue, Color.clear }); sticker.Apply();
                byte[] alpha = { 255, 255, 0, 0 };
                composed = PersonShowcaseController.ComposeDefeatTexture(photo, sticker, alpha);
                Color blend = composed.GetPixel(0, 0);
                Check(Mathf.Abs(blend.r - .5f) < .01f && Mathf.Abs(blend.g - .5f) < .01f && blend.a > .99f,
                    "Premultiplied sticker blends with the actual person's photo");
                Check(composed.GetPixel(1, 0).r > .99f && composed.GetPixel(1, 0).a > .99f,
                    "Uncovered photo stays visible");
                Check(composed.GetPixel(0, 1).b > .99f && alpha[2] == 255 && alpha[3] == 0,
                    "Sticker silhouette extends the mask while camera background stays transparent");
                Check(photo.GetPixel(0, 0) == Color.red, "Source photo remains an independent frozen capture");
            }
            finally
            {
                Object.DestroyImmediate(photo); Object.DestroyImmediate(sticker);
                if (composed != null) Object.DestroyImmediate(composed);
            }
        }

        static void AddModel(CombatRemainsController remains, Pose pose, int session, int token)
        {
            Type captureType = typeof(CombatRemainsController).GetNestedType("Capture", BindingFlags.NonPublic);
            object capture = Activator.CreateInstance(captureType, true);
            captureType.GetField("pose").SetValue(capture, pose);
            captureType.GetField("session").SetValue(capture, session);
            captureType.GetField("personId").SetValue(capture, token);
            captureType.GetField("token").SetValue(capture, token);
            var showcase = remains.GetComponent<PersonShowcaseController>();
            var layers = CombatRemainsShellValidation.BuildFixture(showcase);
            Check(layers.BodyMesh != null && layers.ShellMesh != null, "Existing Mouse Dried builder creates both world surfaces");
            typeof(CombatRemainsController).GetMethod("PlaceModel", Private).Invoke(remains, new[] { capture, layers });
        }

        static void Check(bool condition, string message)
        { if (!condition) throw new InvalidOperationException("[CombatRemainsValidation] FAIL: " + message); }
    }
}
