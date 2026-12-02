using System;
using System.Collections.Generic;
using EarthOL.Combat;
using EarthOL.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace EarthOL.ARCore
{
    /// <summary>战斗结算界面（uGUI 可编辑预制体）。展示战果统计、截图与「重新选择」。</summary>
    public sealed class SettlementUI : MonoBehaviour
    {
        public event Action RestartClicked;

        [SerializeField] Canvas m_Canvas;
        [SerializeField] Image m_Artwork;
        [SerializeField] Image m_YouWin;
        [SerializeField] RawImage m_Photo;
        [SerializeField] Text m_Status;
        [SerializeField] Text m_Stats;
        [SerializeField] Text m_Summary;
        [SerializeField] Button m_RestartButton;
        [SerializeField] RectTransform m_PreviewRoot;
        [SerializeField] RawImage m_PreviewImage;
        CombatRound m_CurrentRound;

        static readonly Color Cream = new Color(.984f, .961f, .910f, 1f);
        static readonly Color Accent = new Color(.906f, .216f, .369f, 1f);
        static readonly Color PhotoBg = new Color(.07f, .08f, .10f, 1f);

        public bool IsBuilt => m_Canvas != null;

        public void BuildUi()
        {
            m_Canvas = EarthOL.Account.AccountUIBuilder.CreateCanvas("SettlementCanvas", 400);
            m_Canvas.transform.SetParent(transform, false);
            var root = EarthOL.Account.AccountUIBuilder.CreateStretchedRoot(m_Canvas.transform, "Root");

            m_Artwork = EarthOL.Account.AccountUIBuilder.CreateArtworkBackground(root, "Artwork", "07-result");

            var winGo = new GameObject("YouWin", typeof(RectTransform));
            winGo.transform.SetParent(root, false);
            m_YouWin = winGo.AddComponent<Image>();
            var winSprite = EarthOL.Account.AccountUIBuilder.LoadUISprite("youwin");
            if (winSprite != null) { m_YouWin.sprite = winSprite; m_YouWin.preserveAspect = true; m_YouWin.color = Color.white; }
            else m_YouWin.color = new Color(1f, 1f, 1f, .1f);
            m_YouWin.raycastTarget = false;
            PlaceTop((RectTransform)m_YouWin.transform, -170f, 720f, 200f);

            var photoGo = new GameObject("Photo", typeof(RectTransform));
            photoGo.transform.SetParent(root, false);
            m_Photo = photoGo.AddComponent<RawImage>();
            m_Photo.color = PhotoBg;
            m_Photo.raycastTarget = true;
            var photoButton = photoGo.AddComponent<Button>();
            photoButton.targetGraphic = m_Photo;
            photoButton.transition = Selectable.Transition.None;
            photoButton.onClick.AddListener(OpenPreview);
            PlaceTop((RectTransform)m_Photo.transform, -480f, 760f, 560f);

            m_Status = EarthOL.Account.AccountUIBuilder.CreateText(root, "Status", "Person Sticker Screenshot", 28, Cream, TextAnchor.MiddleCenter);
            PlaceTop((RectTransform)m_Status.transform, -1090f, 900f, 60f);
            m_Stats = EarthOL.Account.AccountUIBuilder.CreateText(root, "Stats", "Attacks 0    Max Combo 0\nCrits 0    Effective Damage 0", 34, Cream, TextAnchor.MiddleCenter);
            PlaceTop((RectTransform)m_Stats.transform, -1180f, 900f, 150f);
            m_Summary = EarthOL.Account.AccountUIBuilder.CreateText(root, "Summary", "", 28, Cream, TextAnchor.MiddleCenter);
            PlaceTop((RectTransform)m_Summary.transform, -1350f, 900f, 80f);

            m_RestartButton = EarthOL.Account.AccountUIBuilder.CreateButton(root, "Restart", "Re-select", 36);
            if (m_RestartButton.targetGraphic is Image restartBg) restartBg.color = Accent;
            EarthOL.Account.AccountUIBuilder.PlaceTopCenter((RectTransform)m_RestartButton.transform, -1620f, 520f, 96f);

            // 全屏预览（默认隐藏，点击结算截图时弹出）
            var previewGo = new GameObject("Preview", typeof(RectTransform));
            previewGo.transform.SetParent(root, false);
            m_PreviewRoot = (RectTransform)previewGo.transform;
            m_PreviewRoot.anchorMin = Vector2.zero;
            m_PreviewRoot.anchorMax = Vector2.one;
            m_PreviewRoot.offsetMin = Vector2.zero;
            m_PreviewRoot.offsetMax = Vector2.zero;
            var previewBg = previewGo.AddComponent<Image>();
            previewBg.color = new Color(0f, 0f, 0f, .96f);
            previewBg.raycastTarget = true;
            var previewButton = previewGo.AddComponent<Button>();
            previewButton.targetGraphic = previewBg;
            previewButton.transition = Selectable.Transition.None;
            previewButton.onClick.AddListener(ClosePreview);
            var previewImgGo = new GameObject("Snapshot", typeof(RectTransform));
            previewImgGo.transform.SetParent(previewGo.transform, false);
            m_PreviewImage = previewImgGo.AddComponent<RawImage>();
            m_PreviewImage.color = Color.white;
            m_PreviewImage.raycastTarget = false;
            var previewImgRect = (RectTransform)m_PreviewImage.transform;
            previewImgRect.anchorMin = new Vector2(.5f, .5f);
            previewImgRect.anchorMax = new Vector2(.5f, .5f);
            previewImgRect.pivot = new Vector2(.5f, .5f);
            previewImgRect.sizeDelta = new Vector2(1080f, 1080f);
            m_PreviewRoot.gameObject.SetActive(false);

            m_Canvas.gameObject.SetActive(true);
        }

        static void PlaceTop(RectTransform rect, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(.5f, 1f);
            rect.anchorMax = new Vector2(.5f, 1f);
            rect.pivot = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        public void Bind()
        {
            if (m_Canvas == null) BuildUi();
            EarthOL.Account.AccountUIBuilder.EnsureEventSystem();
            if (m_RestartButton != null) m_RestartButton.onClick.AddListener(() => RestartClicked?.Invoke());
        }

        public void Show(CombatRound round)
        {
            if (m_Canvas == null) BuildUi();
            m_CurrentRound = round;
            m_Canvas.gameObject.SetActive(true);
            Populate(round);
        }

        public void Hide()
        {
            ClosePreview();
            if (m_Canvas != null) m_Canvas.gameObject.SetActive(false);
        }

        void OpenPreview()
        {
            var snapshot = m_CurrentRound?.Snapshot;
            if (m_PreviewRoot == null || snapshot == null || snapshot.Image == null) return;
            if (m_PreviewImage != null) m_PreviewImage.texture = snapshot.Image;
            m_PreviewRoot.gameObject.SetActive(true);
        }

        void ClosePreview()
        {
            if (m_PreviewRoot != null) m_PreviewRoot.gameObject.SetActive(false);
        }

        void Populate(CombatRound round)
        {
            if (round == null) return;

            if (m_Stats != null)
                m_Stats.text = LocalizationManager.T("Attacks ") + round.History.Count + LocalizationManager.T(" hits    Max Combo ") + round.BestCombo +
                    LocalizationManager.T("\nCrits ") + round.CriticalCount + LocalizationManager.T(" hits    Effective Damage ") + round.TotalDamage.ToString("0.#");

            var counts = new Dictionary<string, int>();
            foreach (var record in round.History)
            {
                string name = record.Definition.DisplayName + record.Definition.ItemName;
                counts[name] = counts.TryGetValue(name, out int c) ? c + 1 : 1;
            }
            string summary = "";
            foreach (var pair in counts) summary += pair.Key + " ×" + pair.Value + "   ";
            if (m_Summary != null) m_Summary.text = summary;

            var snapshot = round.Snapshot;
            if (m_Photo != null)
            {
                m_Photo.texture = snapshot?.Image;
                m_Photo.color = snapshot?.Image != null ? Color.white : PhotoBg;
            }
            if (m_Status != null)
                m_Status.text = snapshot?.Image == null
                    ? (snapshot?.State == CombatSnapshotState.Failed ? LocalizationManager.T("Screenshot failed this round") : LocalizationManager.T("No screenshot this round"))
                    : (string.IsNullOrEmpty(snapshot.SavedPath) ? LocalizationManager.T("Person Sticker Screenshot - Save Failed") : LocalizationManager.T("Person Sticker Screenshot - Saved"));
        }
    }
}
