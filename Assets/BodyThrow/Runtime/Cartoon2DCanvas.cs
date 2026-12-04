using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EarthOL.BodyThrow
{
    /// <summary>Per-person screen-space cartoon rigs driven independently of frozen AR anchors.</summary>
    [DisallowMultipleComponent]
    public sealed class Cartoon2DCanvas : MonoBehaviour
    {
        Camera m_Camera;
        PersonTrackingManager m_Tracking;
        Canvas m_Canvas;
        RectTransform m_CanvasRect;
        Sprite m_BodySprite, m_HeadSprite, m_TorsoSprite, m_PairedSprite;
        readonly List<Sprite> m_OwnedSprites = new List<Sprite>();
        readonly Dictionary<int, Cartoon2DRig> m_Rigs = new Dictionary<int, Cartoon2DRig>();
        readonly List<int> m_Remove = new List<int>();
        readonly Stack<Cartoon2DRig> m_Pool = new Stack<Cartoon2DRig>();
        readonly HashSet<int> m_Active = new HashSet<int>();
        readonly HashSet<int> m_Selected = new HashSet<int>();
        readonly HashSet<int> m_Displayed = new HashSet<int>();
        readonly List<CartoonGravestone> m_Gravestones = new List<CartoonGravestone>();
        Button m_ClearGravestonesButton;
        public event System.Action<int> PersonStickerDisplayed;
        public event System.Action Cleared;
        readonly Dictionary<int,JellySkeletonPalette> m_Palettes = new Dictionary<int,JellySkeletonPalette>();
        readonly Dictionary<int, Sprite> m_HeadArtworks = new Dictionary<int, Sprite>();
        readonly Dictionary<int, bool> m_HideSkeletons = new Dictionary<int, bool>();
        readonly Dictionary<int, string> m_SkinIds = new Dictionary<int, string>();
        readonly Dictionary<int, bool> m_Antennae = new Dictionary<int, bool>();
        public PersonStickerSkinCatalog SkinCatalog { get; private set; }
        public string SelectedSkinId { get; private set; } = PersonStickerSkinCatalog.DefaultSkinId;
        public bool SelectSkin(string skinId)
        {
            var skin = SkinCatalog != null ? SkinCatalog.Find(skinId) : null;
            if (skin == null || !skin.Available) return false;
            SelectedSkinId = skin.id;
            return true;
        }

        /// <summary>把皮肤立即应用到所有已贴图（已选择）的人物，并设为后续默认皮肤。</summary>
        public bool ApplySkinToSelected(string skinId)
        {
            var skin = SkinCatalog != null ? SkinCatalog.Find(skinId) : null;
            if (skin == null || !skin.Available) return false;
            SelectedSkinId = skin.id;
            foreach (var id in m_Selected)
            {
                m_SkinIds[id] = skin.id;
                m_HeadArtworks[id] = skin.headArtwork;
                m_Antennae[id] = skin.jellyAntennae;
                m_HideSkeletons[id] = skin.hideSkeleton;
                if (m_Rigs.TryGetValue(id, out var rig) && rig != null)
                {
                    rig.SetHeadArtwork(skin.headArtwork);
                    rig.SetHideSkeleton(skin.hideSkeleton);
                    rig.SetJellyAntennae(skin.jellyAntennae);
                }
            }
            return true;
        }
        public string SkinFor(int id) => m_SkinIds[id];
        public int RigCount => m_Rigs.Count;
        public int SelectedPersonCount => m_Selected.Count;
        /// <summary>是否在 OnGUI 里画每个人物的识别框与“人物 X”文字（战斗模式由战斗层自己绘制，应关闭）。</summary>
        public bool DrawPersonMarkers { get; set; } = true;
        public bool IsPersonActivated(int id) => m_Selected.Contains(id);
        public bool IsPersonStickerVisible(int id) => m_Canvas != null && m_Canvas.isActiveAndEnabled &&
            m_Rigs.TryGetValue(id,out var rig) && rig != null && rig.HasVisibleArtwork;

        /// <summary>Copies only this person's current artwork, including its jelly material and palette.</summary>
        public Texture2D CapturePersonSticker(int id, Rect viewportBounds, int width, int height,
            PersonStickerLayer layer = PersonStickerLayer.All)
        {
            if (!IsPersonStickerVisible(id) || m_Camera == null) return null;
            Canvas.ForceUpdateCanvases();
            Vector2 lower = m_Camera.ViewportToScreenPoint(viewportBounds.min);
            Vector2 upper = m_Camera.ViewportToScreenPoint(viewportBounds.max);
            return PersonStickerCapture.Capture(m_Rigs[id], Rect.MinMaxRect(lower.x, lower.y, upper.x, upper.y), width, height, layer);
        }
        public void ActivatePerson(int id, string skinId = null)
        {
            m_Displayed.Remove(id);
            var skin = SkinCatalog != null ? SkinCatalog.Find(skinId ?? SelectedSkinId) : null;
            m_SkinIds[id] = skin != null && skin.Available ? skin.id : PersonStickerSkinCatalog.DefaultSkinId;
            m_HeadArtworks[id] = skin != null && skin.Available ? skin.headArtwork : m_HeadSprite;
            m_HideSkeletons[id] = skin != null && skin.Available && skin.hideSkeleton;
            m_Antennae[id] = skin != null && skin.Available && skin.jellyAntennae;
            m_Selected.Add(id);
            var palette=JellySkeletonPalette.RandomPair();
            if(m_Palettes.TryGetValue(id,out var previous))
                while(palette.body==previous.body && palette.limbs==previous.limbs)palette=JellySkeletonPalette.RandomPair();
            m_Palettes[id]=palette;
            if(m_Rigs.TryGetValue(id,out var rig) && rig!=null)
            { rig.SetPalette(palette); rig.SetHeadArtwork(m_HeadArtworks[id]); rig.SetHideSkeleton(m_HideSkeletons[id]); rig.SetJellyAntennae(m_Antennae[id]); }
            Refresh();
        }
        public JellySkeletonPalette PaletteFor(int id) => m_Palettes[id];

        public void ShowGravestone(int id)
        {
            if (!m_Rigs.TryGetValue(id, out var rig) || rig == null) return;
            var gravestone = rig.CreateGravestone(m_CanvasRect);
            if (gravestone != null) m_Gravestones.Add(gravestone);
            if (m_ClearGravestonesButton != null) m_ClearGravestonesButton.transform.SetAsLastSibling();
        }

        public void SetGravestoneControlsVisible(bool visible)
        {
            if (m_ClearGravestonesButton != null) m_ClearGravestonesButton.gameObject.SetActive(visible);
        }

        public void ClearGravestones()
        {
            foreach (var gravestone in m_Gravestones)
                if (gravestone != null) DestroyOwned(gravestone.gameObject);
            m_Gravestones.Clear();
            Cleared?.Invoke();
        }

        void BuildClearGravestonesButton()
        {
            EarthOL.Account.AccountUIBuilder.EnsureEventSystem();
            var buttonObject = new GameObject("ClearGravestonesButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            var buttonRect = (RectTransform)buttonObject.transform;
            buttonRect.SetParent(m_CanvasRect, false);
            buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(1f, .5f);
            buttonRect.pivot = new Vector2(1f, .5f);
            buttonRect.anchoredPosition = new Vector2(-21f, 0f);
            buttonRect.sizeDelta = new Vector2(88f, 88f);
            var image = buttonObject.GetComponent<Image>();
            image.color = new Color(.60f, .23f, .27f, .96f);
            var button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(ClearGravestones);
            m_ClearGravestonesButton = button;
            var labelObject = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            var labelRect = (RectTransform)labelObject.transform;
            labelRect.SetParent(buttonRect, false);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            var label = labelObject.GetComponent<Text>();
            label.text = "Clear";
            label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            label.fontSize = 24;
            label.color = Color.white;
            label.alignment = TextAnchor.MiddleCenter;
            buttonObject.SetActive(false);
        }


        public void DeactivatePerson(int id)
        {
            m_Displayed.Remove(id);
            m_Selected.Remove(id);
            m_Palettes.Remove(id);
            m_HeadArtworks.Remove(id);
            m_HideSkeletons.Remove(id);
            m_SkinIds.Remove(id);
            m_Antennae.Remove(id);
            Refresh();
        }

        public void Configure(Camera camera, PersonTrackingManager tracking)
        {
            m_Camera = camera;
            m_Tracking = tracking;
            var canvasObject = new GameObject("Cartoon2DCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            m_Canvas = canvasObject.GetComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            m_Canvas.overrideSorting = true;
            m_Canvas.sortingOrder = 100;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            m_CanvasRect = (RectTransform)canvasObject.transform;
            BuildClearGravestonesButton();
            m_BodySprite = LoadArtwork("SingleBone");
            m_HeadSprite = LoadArtwork("Skull");
            m_TorsoSprite = LoadArtwork("RibcagePelvis");
            m_PairedSprite = LoadArtwork("PairedBone");
            SkinCatalog = Resources.Load<PersonStickerSkinCatalog>("PersonStickerSkins");
        }

        void LateUpdate() => Refresh();
        public void Refresh()
        {
            if (m_Camera == null || m_Tracking == null) return;
            var persons = m_Tracking.Persons;
            m_Active.Clear();
            float scale = m_Canvas != null ? m_Canvas.scaleFactor : 1f;
            foreach (var person in persons)
            {
                if (person == null || !m_Selected.Contains(person.personId) || !person.IsValid || person.trackingConfidence < 0.20f) continue;
                m_Active.Add(person.personId);
                if (!m_Rigs.TryGetValue(person.personId, out var rig) || rig == null)
                {
                    if (m_Pool.Count > 0)
                    {
                        rig = m_Pool.Pop();
                        rig.ReassignPerson(person.personId);
                    }
                    else
                    {
                        var go = new GameObject("Cartoon Person " + person.personId, typeof(RectTransform));
                        rig = go.AddComponent<Cartoon2DRig>();
                    }
                    rig.Configure(person.personId, m_CanvasRect, m_BodySprite, m_HeadArtworks[person.personId], m_TorsoSprite, m_PairedSprite);
                    rig.SetPalette(m_Palettes[person.personId]);
                    rig.SetHideSkeleton(m_HideSkeletons[person.personId]);
                    rig.SetJellyAntennae(m_Antennae[person.personId]);
                    m_Rigs[person.personId] = rig;
                }
                rig.UpdatePose(person, m_Camera, m_CanvasRect, scale);
                if (IsPersonStickerVisible(person.personId) && m_Displayed.Add(person.personId))
                    PersonStickerDisplayed?.Invoke(person.personId);
            }
            m_Remove.Clear();
            foreach (var item in m_Rigs) if (!m_Active.Contains(item.Key)) m_Remove.Add(item.Key);
            foreach (int id in m_Remove)
            {
                var rig = m_Rigs[id];
                m_Rigs.Remove(id);
                if (rig != null)
                {
                    rig.SetVisible(false);
                    rig.gameObject.SetActive(false);
                    rig.transform.SetParent(m_CanvasRect, false);
                    m_Pool.Push(rig);
                }
            }
        }

        void OnGUI()
        {
            if (m_Camera == null || m_Tracking == null || !DrawPersonMarkers) return;
            Color old = GUI.color;
            GUI.color = new Color(.25f, .9f, .6f, .8f);
            foreach (var person in m_Tracking.Persons)
            {
                if (person.trackingConfidence < .2f) continue;
                Vector3 lower = m_Camera.ViewportToScreenPoint(person.screenRect.min);
                Vector3 upper = m_Camera.ViewportToScreenPoint(person.screenRect.max);
                var rect = Rect.MinMaxRect(lower.x, Screen.height-upper.y, upper.x, Screen.height-lower.y);
                GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(rect.x, rect.yMax-2f, rect.width, 2f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(rect.xMax-2f, rect.y, 2f, rect.height), Texture2D.whiteTexture);
                GUI.Label(new Rect(rect.x, rect.y-25f, 220f,25f), "Person " + person.personId + (m_Selected.Contains(person.personId) ? " - Selected" : " - Tap"));
            }
            GUI.color = old;
        }

        public void ClearRigs()
        {
            foreach (var rig in m_Rigs.Values) if (rig != null) DestroyOwned(rig.gameObject);
            m_Rigs.Clear();
            while (m_Pool.Count > 0)
            {
                var rig = m_Pool.Pop();
                if (rig != null) DestroyOwned(rig.gameObject);
            }
        }

        public void ClearSelection()
        {
            m_Selected.Clear();
            m_Displayed.Clear();
            m_Palettes.Clear();
            m_HeadArtworks.Clear();
            m_SkinIds.Clear();
            m_Antennae.Clear();
            m_Active.Clear();
            ClearRigs();
        }

        Sprite LoadArtwork(string name)
        {
            var sprite=Resources.Load<Sprite>("CartoonJelly/"+name);
            if(sprite!=null)return sprite;
            // Allow first-run import as a plain Texture2D too; create only one shared sprite per asset.
            var texture=Resources.Load<Texture2D>("CartoonJelly/"+name);
            if(texture==null){Debug.LogError("[CartoonJelly] Missing artwork: "+name);return null;}
            sprite=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),Vector2.one*.5f,100f,0,SpriteMeshType.FullRect);
            m_OwnedSprites.Add(sprite);
            return sprite;
        }

        void OnDestroy()
        {
            ClearGravestones();
            ClearSelection();
            foreach(var sprite in m_OwnedSprites)if(sprite!=null)DestroyOwned(sprite);
            if (m_Canvas != null) DestroyOwned(m_Canvas.gameObject);
        }
        static void DestroyOwned(Object obj) { if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj); }
    }
}
